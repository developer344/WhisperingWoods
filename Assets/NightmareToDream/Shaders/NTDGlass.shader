// Clear glass (the glowfly jar, the hourglass): almost invisible where you look straight through it,
// brighter and more opaque towards the edges (fresnel), with a soft highlight, so it reads as glass and
// what is inside stays easy to see. Back faces are drawn first, then front faces, so the far wall of a
// jar shows through the near one. _Color tints the glass (Mat.Tint / Themeable set it; its alpha is
// ignored), _Clear is how see-through the middle is. Supports single-pass instanced stereo.
Shader "NTD/Glass"
{
    Properties
    {
        _Color ("Tint", Color) = (0.85,0.95,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        _Clear ("Opacity straight on", Range(0,1)) = 0.06
        _Edge ("Opacity at the edges", Range(0,1)) = 0.55
        _Shine ("Highlight", Range(0,2)) = 0.9
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off

        CGINCLUDE
        #include "UnityCG.cginc"

        fixed4 _Color;
        fixed4 _EmissionColor;
        half _Clear, _Edge, _Shine;

        struct appdata
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct v2f
        {
            float4 pos : SV_POSITION;
            float3 n : TEXCOORD0;
            float3 v : TEXCOORD1;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        v2f vert (appdata i)
        {
            v2f o;
            UNITY_SETUP_INSTANCE_ID(i);
            UNITY_INITIALIZE_OUTPUT(v2f, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.pos = UnityObjectToClipPos(i.vertex);
            float3 wp = mul(unity_ObjectToWorld, i.vertex).xyz;
            o.n = UnityObjectToWorldNormal(i.normal);
            o.v = _WorldSpaceCameraPos - wp;
            return o;
        }

        fixed4 shade (v2f i, half backFace)
        {
            float3 n = normalize(i.n) * (backFace > 0.5 ? -1 : 1);
            float3 v = normalize(i.v);
            half facing = saturate(abs(dot(n, v)));
            half fres = pow(1 - facing, 3);
            // A soft window-like highlight from above and to one side, so curved glass catches light.
            float3 l = normalize(float3(-0.4, 0.8, 0.3));
            half spec = pow(saturate(dot(n, normalize(l + v))), 60) * _Shine;
            half a = lerp(_Clear, _Edge, fres) + spec * 0.8;
            fixed3 c = _Color.rgb * (0.35 + 0.65 * fres) + spec + _EmissionColor.rgb;
            return fixed4(c, saturate(a) * (backFace > 0.5 ? 0.6 : 1));
        }
        ENDCG

        // The far side of the glass first...
        Pass
        {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return shade(i, 1);
            }
            ENDCG
        }
        // ...then the near side.
        Pass
        {
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return shade(i, 0);
            }
            ENDCG
        }
    }
}
