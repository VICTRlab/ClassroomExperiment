Shader "Classroom/Hair"
{
    // Hair cards with soft edges from multisampling instead of blending: no sorting and no overdraw of see-through layers.
    Properties { _Color ("Tint", Color) = (1,1,1,1) _MainTex ("Color and opacity", 2D) = "white" {} _Cutoff ("Cutoff", Range(0,1)) = 0.4 }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off AlphaToMask On
        CGPROGRAM
        #pragma surface surf Lambert addshadow keepalpha noforwardadd nolightmap nodynlightmap nodirlightmap nometa
        #pragma target 3.0
        sampler2D _MainTex; fixed4 _Color; fixed _Cutoff;
        struct Input { float2 uv_MainTex; };
        void surf (Input i, inout SurfaceOutput o)
        {
            fixed4 c = tex2D(_MainTex, i.uv_MainTex); o.Albedo = c.rgb * _Color.rgb;
            o.Alpha = saturate((c.a - _Cutoff) / max(fwidth(c.a), 0.001) + 0.5); clip(o.Alpha - 0.05);
        }
        ENDCG
    }
}
