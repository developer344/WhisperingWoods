// The little glowing spirit that acts out gestures: a soft self-lit look (_Color shaded a little from above,
// plus _EmissionColor, the same properties Mat.Tint sets), and its depth squeezed into a sliver right in front
// of the eyes, so walls, trees and bushes never cut into it while its own limbs still sort correctly.
// Supports single-pass instanced stereo.
Shader "NTD/GlowOnTop"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _EmissionColor ("Emission", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+10" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _EmissionColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed3 col : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                // Squeeze depth into the 1% nearest the eye (keeps the order within the figure).
                float d = o.pos.z / o.pos.w;
                #if defined(UNITY_REVERSED_Z)
                    d = 1.0 - (1.0 - d) * 0.01;
                #else
                    d = UNITY_NEAR_CLIP_VALUE + (d - UNITY_NEAR_CLIP_VALUE) * 0.01;
                #endif
                o.pos.z = d * o.pos.w;
                float3 n = UnityObjectToWorldNormal(v.normal);
                float shade = 0.55 + 0.45 * saturate(n.y * 0.5 + 0.5);
                o.col = _Color.rgb * 0.35 * shade + _EmissionColor.rgb;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return fixed4(i.col, 1);
            }
            ENDCG
        }
    }
}
