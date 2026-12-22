Shader "Classroom/Hall Mirror"
{
    Properties { _LeftTex ("Left", 2D) = "gray" {} _RightTex ("Right", 2D) = "gray" {} _On ("On", Float) = 0 _Tint ("Tint", Color) = (0.94,0.96,0.96,1) _Idle ("Idle", Color) = (0.55,0.58,0.6,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float4 sp : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _LeftTex, _RightTex; fixed4 _Tint, _Idle; float _On;
            v2f vert (appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.sp = ComputeNonStereoScreenPos(o.pos); return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.sp.xy / i.sp.w; uv.x = 1 - uv.x;
                fixed4 c = unity_StereoEyeIndex == 0 ? tex2D(_LeftTex, uv) : tex2D(_RightTex, uv);
                return lerp(_Idle, c * _Tint, _On);
            }
            ENDCG
        }
    }
}
