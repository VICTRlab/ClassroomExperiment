using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using UnityEngine.XR;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace ClassroomVR
{
    /// The participant's viewpoint. Headset: head tracking, teleport and snap turns. Computer: drag and WASD/arrows.
    /// Phone: drag on the right half to look, on the left half to walk.
    public class PlayerRig : MonoBehaviour
    {
        public Transform head, leftHand, rightHand;
        public LineRenderer pointer, arc;
        public Transform reticle;
        public MeshRenderer fade;
        public LayerMask floorMask, solidMask;
        public float eyeHeight = 1.6f, seatedEyeHeight = 1.18f, walkSpeed = 1.6f, radius = 0.22f;

        public bool UsingHeadset { get; private set; }
        public bool CanMove { get; set; }
        public Canvas Menu { get; set; }          // canvas the hand pointer can press
        public event Action SelectPressed;
        public int Teleports { get; private set; }

        InputAction select, move; readonly InputAction[] sticks = new InputAction[2];
        readonly bool[] stickReady = { true, true }; int aiming = -1; bool targetValid; Vector3 target;
        float yaw, pitch, fadeLevel, fadeGoal; bool seated; int selectFrame = -1; Transform activeHand; Button hovered;
        readonly Vector3[] points = new Vector3[36]; readonly List<Button> buttons = new List<Button>(); readonly List<XRInputSubsystem> xr = new List<XRInputSubsystem>();
        MaterialPropertyBlock block; bool floorSet; int lookFinger = -1, walkFinger = -1; bool mouseLook; Vector2 touchWalk;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        void Awake()
        {
            block = new MaterialPropertyBlock();
            select = new InputAction("Select", InputActionType.Button);
            foreach (var h in new[] { "LeftHand", "RightHand" }) { select.AddBinding($"<XRController>{{{h}}}/triggerPressed"); select.AddBinding($"<XRController>{{{h}}}/primaryButton"); }
            select.AddBinding("<Keyboard>/space"); select.AddBinding("<Keyboard>/enter");
            select.performed += OnSelect;
            sticks[0] = new InputAction("L", InputActionType.Value, "<XRController>{LeftHand}/thumbstick"); sticks[1] = new InputAction("R", InputActionType.Value, "<XRController>{RightHand}/thumbstick");
            move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            foreach (var k in new[] { new[] { "w", "s", "a", "d" }, new[] { "upArrow", "downArrow", "leftArrow", "rightArrow" } })
                move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/" + k[0]).With("Down", "<Keyboard>/" + k[1]).With("Left", "<Keyboard>/" + k[2]).With("Right", "<Keyboard>/" + k[3]);
            activeHand = rightHand; HideArc(); yaw = transform.eulerAngles.y;
        }

        void OnEnable() { select.Enable(); move.Enable(); foreach (var s in sticks) s.Enable(); EnhancedTouchSupport.Enable(); }
        void OnDisable() { select.Disable(); move.Disable(); foreach (var s in sticks) s.Disable(); EnhancedTouchSupport.Disable(); }
        void OnDestroy() { select.performed -= OnSelect; }

        void OnSelect(InputAction.CallbackContext c)
        {
            if (c.control.device is UnityEngine.InputSystem.XR.XRController d) activeHand = d == UnityEngine.InputSystem.XR.XRController.leftHand ? leftHand : rightHand;
            selectFrame = Time.frameCount;
            if (UsingHeadset && Menu && Menu.isActiveAndEnabled) { UpdatePointer(); if (hovered) hovered.onClick.Invoke(); return; }
            SelectPressed?.Invoke();
        }

        void Update()
        {
            DetectHeadset();
            if (UsingHeadset) { for (int i = 0; i < 2; i++) HandleStick(i, sticks[i].ReadValue<Vector2>()); UpdatePointer(); }
            else FlatControls();
            if (fadeLevel != fadeGoal || fade.enabled)
            {
                fadeLevel = Mathf.MoveTowards(fadeLevel, fadeGoal, Time.deltaTime * (fadeGoal > 0 ? 0.5f : 3f));
                fade.enabled = fadeLevel > 0.005f; block.SetColor(ColorId, new Color(0, 0, 0, fadeLevel)); fade.SetPropertyBlock(block);
            }
        }

        void DetectHeadset()
        {
            if (floorSet) return;
            SubsystemManager.GetSubsystems(xr);
            foreach (var s in xr) if (s.running) { if (!UsingHeadset) foreach (var d in GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) d.enabled = true; UsingHeadset = true; if (s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor)) floorSet = true; }
            pointer.gameObject.SetActive(UsingHeadset); leftHand.gameObject.SetActive(UsingHeadset); rightHand.gameObject.SetActive(UsingHeadset);
        }

        // ---------- placing the participant ----------
        /// Puts the participant's head above a floor point, facing a direction.
        public void PlaceAt(Vector3 floorPoint, Vector3 facing, bool sit)
        {
            seated = sit; facing.y = 0; float want = Quaternion.LookRotation(facing).eulerAngles.y;
            if (UsingHeadset)
            {
                transform.Rotate(0, Mathf.DeltaAngle(head.eulerAngles.y, want), 0, Space.World);
                Vector3 off = head.position - transform.position; float y = floorPoint.y;
                if (sit) y += seatedEyeHeight - off.y; // works whether the participant is really sitting or standing
                transform.position = new Vector3(floorPoint.x - off.x, y, floorPoint.z - off.z);
            }
            else { transform.SetPositionAndRotation(floorPoint, Quaternion.identity); yaw = want; pitch = 0; ApplyFlat(); }
            fadeLevel = 1f; fadeGoal = 0f;
        }

        public void FadeOut() => fadeGoal = 1f;
        public void FadeIn() => fadeGoal = 0f;

        /// True when a person can stand here: on the floor and clear of furniture and walls.
        public bool CanStand(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * (radius + 0.15f), p + Vector3.up * 1.5f, radius, solidMask, QueryTriggerInteraction.Ignore);

        // ---------- headset ----------
        void HandleStick(int hand, Vector2 v)
        {
            if (aiming == hand)
            {
                if (v.magnitude < 0.3f || !CanMove)
                {
                    if (targetValid && CanMove) { Vector3 o = head.position - transform.position; o.y = 0; transform.position = target - o; fadeLevel = 1; Teleports++; }
                    aiming = -1; HideArc(); stickReady[hand] = false;
                }
                else Aim(hand == 0 ? leftHand : rightHand);
                return;
            }
            if (v.magnitude < 0.3f) { stickReady[hand] = true; return; }
            if (!stickReady[hand] || v.magnitude < 0.7f || !CanMove) return;
            if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) { stickReady[hand] = false; transform.RotateAround(new Vector3(head.position.x, transform.position.y, head.position.z), Vector3.up, Mathf.Sign(v.x) * 45); }
            else if (v.y > 0 && aiming < 0) aiming = hand;
        }

        void Aim(Transform hand)
        {
            Vector3 p = hand.position, v = hand.forward * 7f; const float dt = 0.045f; int n = 1; points[0] = p; targetValid = false;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 next = p + v * dt; v += Vector3.down * 9.8f * dt; n = i + 1;
                if (Physics.Linecast(p, next, out var hit, solidMask | floorMask, QueryTriggerInteraction.Ignore))
                {
                    points[i] = hit.point;
                    if ((floorMask & (1 << hit.collider.gameObject.layer)) != 0 && hit.normal.y > 0.9f && CanStand(hit.point)) { target = hit.point; targetValid = true; }
                    break;
                }
                points[i] = p = next;
            }
            arc.enabled = true; arc.positionCount = n; arc.SetPositions(points);
            arc.startColor = arc.endColor = targetValid ? new Color(0.35f, 0.8f, 1f) : new Color(1f, 0.45f, 0.35f);
            reticle.gameObject.SetActive(targetValid); if (targetValid) reticle.position = target + Vector3.up * 0.01f;
        }
        void HideArc() { arc.enabled = false; reticle.gameObject.SetActive(false); targetValid = false; }

        void UpdatePointer()
        {
            bool on = Menu && Menu.isActiveAndEnabled; pointer.enabled = on; Button now = null;
            if (on)
            {
                Vector3 o = activeHand.position, f = activeHand.forward; float len = 1.5f; var plane = new Plane(Menu.transform.forward, Menu.transform.position);
                if (plane.Raycast(new Ray(o, f), out float d) && d < 10)
                {
                    len = d; Vector3 hit = o + f * d; Menu.GetComponentsInChildren(false, buttons);
                    foreach (var b in buttons) { var rt = (RectTransform)b.transform; if (b.interactable && rt.rect.Contains(rt.InverseTransformPoint(hit))) now = b; }
                }
                pointer.SetPosition(0, o); pointer.SetPosition(1, o + f * len);
            }
            if (now == hovered) return;
            if (EventSystem.current)
            {
                var e = new PointerEventData(EventSystem.current);
                if (hovered) hovered.OnPointerExit(e); if (now) now.OnPointerEnter(e);
            }
            hovered = now;
        }

        // ---------- computer and phone ----------
        void FlatControls()
        {
            Vector2 look = Vector2.zero, walk = move.ReadValue<Vector2>(); float perPixel = 75f / Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
            if (Touch.activeTouches.Count > 0 || lookFinger >= 0 || walkFinger >= 0)
            {
                bool lookAlive = false, walkAlive = false;
                foreach (var t in Touch.activeTouches)
                {
                    int id = t.finger.index;
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Began && !OverUi(t.screenPosition))
                    { if (CanMove && t.screenPosition.x < Screen.width * 0.5f && walkFinger < 0) walkFinger = id; else if (lookFinger < 0) lookFinger = id; }
                    if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled) continue;
                    if (id == lookFinger) { look = t.delta; lookAlive = true; }
                    if (id == walkFinger) { touchWalk = Vector2.ClampMagnitude((t.screenPosition - t.startScreenPosition) * perPixel / 6f, 1); walkAlive = true; }
                }
                if (!lookAlive) lookFinger = -1; if (!walkAlive) { walkFinger = -1; touchWalk = Vector2.zero; }
                walk += touchWalk;
            }
            else if (Mouse.current != null)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame) mouseLook = !OverUi(Mouse.current.position.ReadValue());
                if (!Mouse.current.leftButton.isPressed) mouseLook = false; else if (mouseLook) look = Mouse.current.delta.ReadValue();
            }
            if (Menu && Menu.isActiveAndEnabled) return;
            yaw -= look.x * perPixel; pitch = Mathf.Clamp(pitch + look.y * perPixel, -75, 75);
            if (CanMove && walk.sqrMagnitude > 0.01f)
            {
                Vector3 step = Quaternion.Euler(0, yaw, 0) * new Vector3(walk.x, 0, walk.y); step = Vector3.ClampMagnitude(step, 1) * walkSpeed * Mathf.Min(Time.deltaTime, 0.05f);
                TryStep(new Vector3(step.x, 0, 0)); TryStep(new Vector3(0, 0, step.z)); // one axis at a time, so walls slide
            }
            ApplyFlat();
        }

        void TryStep(Vector3 s)
        {
            Vector3 p = transform.position + s;
            if (Physics.Raycast(p + Vector3.up, Vector3.down, out var hit, 1.6f, floorMask, QueryTriggerInteraction.Ignore) && CanStand(hit.point)) transform.position = hit.point;
        }

        void ApplyFlat() => head.SetPositionAndRotation(transform.position + Vector3.up * (seated ? seatedEyeHeight : eyeHeight), Quaternion.Euler(pitch, yaw, 0));

        readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        bool OverUi(Vector2 p)
        {
            if (!EventSystem.current) return false;
            uiHits.Clear(); EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = p }, uiHits); return uiHits.Count > 0;
        }

        /// For automated tests: look straight at a point.
        public void LookAt(Vector3 p) { var e = Quaternion.LookRotation(p - head.position).eulerAngles; yaw = e.y; pitch = Mathf.DeltaAngle(0, e.x); ApplyFlat(); }
    }
}
