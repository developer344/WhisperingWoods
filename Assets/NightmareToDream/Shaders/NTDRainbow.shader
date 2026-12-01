// The unicorn's rainbow horn: soft pastel bands of every colour that spiral up the horn (like a twisted
// candy stick of light) and slowly flow towards the tip. Self-lit, with a little shading and a bright rim,
// so it reads as glowing in the sunny dream. Built for a mesh along +Y from 0 to 1 (AnimalMeshes.Horn).
// _Color multiplies it (Mat.Tint can still dim it); _EmissionColor adds a glow on top.
// Supports single-pass instanced stereo.
Shader "NTD/Rainbow"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _EmissionColor ("Extra glow", Color) = (0,0,0,1)
        _Bands ("Colour bands along the horn", Float) = 2.5
        _Twist ("Spiral turns", Float) = 3
        _Speed ("Flow speed", Float) = 0.25
        _Pastel ("Pastel (0 = vivid)", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue" = "Geometry" "RenderType" = "Opaque" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color, _EmissionColor;
            float _Bands, _Twist, _Speed, _Pastel;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 obj : TEXCOORD0;
                float3 n : TEXCOORD1;
                float3 v : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert (appdata i)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(i.vertex);
                o.obj = i.vertex.xyz;
                o.n = UnityObjectToWorldNormal(i.normal);
                o.v = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, i.vertex).xyz;
                return o;
            }

            float3 Hue(float h)
            {
                float3 c = saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
                return c;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float turn = atan2(i.obj.z, i.obj.x) / 6.2831853;
                // The spiral: the hue changes around the horn as well as along it, and flows over time.
                float h = i.obj.y * _Bands - turn * (_Twist / max(_Bands, 0.01)) - _Time.y * _Speed;
                float3 col = lerp(Hue(h), 1.0.xxx, _Pastel);
                float3 n = normalize(i.n), v = normalize(i.v);
                float shade = 0.75 + 0.25 * saturate(n.y * 0.5 + 0.5);
                float rim = pow(1.0 - saturate(abs(dot(n, v))), 2.0);
                // A soft shimmer that runs up the horn.
                float shimmer = 0.5 + 0.5 * sin(i.obj.y * 40.0 - _Time.y * 3.0);
                col = col * shade * (0.9 + 0.15 * shimmer) + rim * 0.35;
                return fixed4(col * _Color.rgb + _EmissionColor.rgb, 1);
            }
            ENDCG
        }
    }
}
