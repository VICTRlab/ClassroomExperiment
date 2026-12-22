# Virtual Classroom 2

The lab's classroom experiment rebuilt for Meta Quest 3, phones and computers. One Unity 6 project makes both versions. The original Unity 2018 project in the folder above is unchanged.

**The participant** looks in the hallway mirror, walks to the seat under the arrow, sits down and watches a lesson on the projector while classmates cough, stretch, get phone calls or use a laptop.

## Run it on Quest 3

1. Put the headset in developer mode, then install `VirtualClassroom_Quest3_v2.0.0.apk` with Meta Quest Developer Hub, or:
   `adb install -r VirtualClassroom_Quest3_v2.0.0.apk`
2. Open **Virtual Classroom** under *Library > Unknown Sources*. The menu opens first.
3. Choose the settings with a controller: point, then pull the trigger (or press A/X). Press **Start** and hand over the headset.
4. The participant teleports by pushing a thumbstick forward, aiming and letting go. Pushing it sideways turns 45°. The trigger sits down at the seat and starts the lesson.
5. After the closing message the app saves and quits by itself.

## Run it in a browser

Copy the `Web` folder to any web host that uses https, or try it locally:

`python3 -m http.server 8792 --bind 127.0.0.1 --directory Builds/Web`, then open http://127.0.0.1:8792

- **Computer:** drag to look, W A S D or arrow keys to walk, space or the yellow button to act.
- **Phone:** drag on the right to look, on the left to walk.
- **Copy link to these settings** in the menu makes an address that opens with the same settings, except the participant number. You can add `participant=12` and `autostart=true` by hand.
- Data stay in the page until **Download the data** is pressed at the end. Nothing is sent anywhere, so closing the page loses them.

## Settings

| Setting | Choices |
|---|---|
| Participant | 1 to 9999. Goes up by one after each session |
| Lesson video, lesson length | Included videos or your own; whole video or a time limit |
| Start | Hallway mirror, or at the desk |
| Mirror avatar | None, man, woman |
| Classmates | Shown or hidden |
| Distractions | None, from a cue file, or random |
| Types | Cough, stretch, phone, laptop, each on or off |
| Shortest and longest gap, random seed | For random distractions. The same seed and settings give the same distractions |
| Lesson volume, distraction volume | 0 to 100% |
| Tracking rate | 10, 30 or 60 per second, or every frame |

### Your own videos and cue files (Quest)

Open the app once, then copy `.mp4` (H.264) files and cue files to the headset. They appear in the menu.

`adb push lesson.mp4 /sdcard/Android/data/com.victrlab.classroom/files/videos/`
`adb push cues.txt /sdcard/Android/data/com.victrlab.classroom/files/cues/`

Cue files keep the original format, one per line: time, student (0 to 3), type.

```
00:00:03 0 laptop
00:00:10.1 1 stretch
```

Laptop cues always go to student 0, the only one with a laptop. The included `bird-events.txt` has four cues in the first 20 seconds, so write a longer cue file, or use random distractions, for a longer lesson.

## Data

Recorded with [UXF 3.0.0](https://github.com/immersivecognition/unity-experiment-framework). On the headset:

`/sdcard/Android/data/com.victrlab.classroom/files/virtual_classroom/P001/S001/`

**Copy the data off before uninstalling the app: uninstalling deletes it.**

| File | Contents |
|---|---|
| `trial_results.csv` | One row: outcome, video, distractions played, seconds and number of looks per target |
| `other/events_T001.csv` | Every event with session time, video time, student and marker code |
| `trackers/participant_lesson_T001.csv` | Head position and rotation, angle to the screen, share of the screen and laptop in view, what is being looked at |
| `session_info/settings.json` | Every setting used |

Marker codes are the lab's BIOPAC codes: `05` lesson starting, `01` cough, `02` stretch, `03` phone, `04` laptop, `00` distraction over, `RR` reset. **The Quest cannot send them to the BIOPAC**; they are only written to the file with their times.

- Looking is where the head points, not eye tracking.
- Distraction times follow the video clock.
- "Share in view" uses a fixed 90° x 90° view on every device. The original used the headset's own view, so do not mix the two.
- Student 0 in cue files is `student1` in the data, and so on.

## Change it

Open this folder with Unity 6000.3.31f1. The scene is generated: edit `Assets/Classroom/Editor`, not the scene.

| Menu | What it does |
|---|---|
| Classroom > Rebuild scene, then Bake light | Makes `Assets/Classroom/Scenes/Classroom.unity` again from the original scene |
| Classroom > Build for Quest 3 | `Builds/VirtualClassroom_Quest3_v2.0.0.apk` |
| Classroom > Build for browsers | `Builds/Web`. Needs Unity's Web module |

The included browser version was built with Unity 6000.7.1f1 from a copy of this folder, because that editor had the Web module. If you do the same, first use *Window > TextMeshPro > Import TMP Essential Resources* in the copy, or the menu text looks smeared.

UXF 3.0.0 saves trackers on a background thread, which web pages do not have. `LessonSession.End` saves them directly in the browser version; keep that if you add trackers.

Tests: *Window > General > Test Runner > PlayMode*.
