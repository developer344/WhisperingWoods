// Whispering Woods surface shader (built-in render pipeline).
//
// Textures are projected from three sides (triplanar) in object space, scaled by the
// object's size, so stretched or generated meshes need no UVs and textures keep
// their real-world size and never swim when an object moves.
//
// _MainTex is a detail albedo: mid grey (0.5) leaves _Color unchanged, so the
// nightmare/dream colours set by Themeable stay as tuned. Its alpha scales smoothness.
// Mesh vertex colours act as baked ambient occlusion.
//
// Two extra layers keep surfaces from looking like a repeating tile:
//   macro  - a very blurred, much larger copy of the texture varies brightness over metres
//   detail - a 4x smaller copy adds fine grain when you are within a few metres (VR close-ups)
Shader "NTD/Surface"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Detail albedo (0.5 = neutral, A = smoothness)", 2D) = "grey" {}
        [Normal] _BumpMap ("Normal map", 2D) = "bump" {}
        _BumpScale ("Normal strength", Range(0, 2)) = 1
        _Tiling ("Metres per texture repeat", Float) = 1
        _Glossiness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        _Sharpness ("Projection blend sharpness", Range(1, 16)) = 6
        _Occlusion ("Vertex colour occlusion", Range(0, 1)) = 1
        _Scroll ("Scroll (x, z metres per second)", Vector) = (0, 0, 0, 0)
        _Macro ("Large-scale variation (breaks up tiling)", Range(0, 1)) = 0.45
        _Detail ("Close-up detail", Range(0, 1)) = 0.35
        _DetailDistance ("Close-up detail fades out by (metres)", Float) = 4
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        LOD 300

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_instancing

        sampler2D _MainTex;
        sampler2D _BumpMap;
        half _BumpScale, _Glossiness, _Metallic, _Sharpness, _Occlusion, _Macro, _Detail;
        float _Tiling, _DetailDistance;
        float4 _Scroll;

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(fixed4, _Color)
            UNITY_DEFINE_INSTANCED_PROP(half4, _EmissionColor)
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float4 color : COLOR;
            INTERNAL_DATA
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3x3 o2w = (float3x3)unity_ObjectToWorld;
            float3 scale = float3(length(o2w._m00_m10_m20), length(o2w._m01_m11_m21), length(o2w._m02_m12_m22));

            // Position and normal in "scaled object space" (object axes, world metres).
            float3 p = mul(unity_WorldToObject, float4(IN.worldPos, 1)).xyz * scale;
            p.xz -= _Scroll.xy * _Time.y;
            p /= _Tiling;
            float3 geoN = WorldNormalVector(IN, float3(0, 0, 1));
            float3 n = normalize(mul(geoN, o2w) / scale);

            half3 w = pow(abs(n), _Sharpness);
            w /= (w.x + w.y + w.z);

            float2 uvX = p.zy, uvY = p.zx, uvZ = p.xy;

            fixed4 albedo = tex2D(_MainTex, uvX) * w.x + tex2D(_MainTex, uvY) * w.y + tex2D(_MainTex, uvZ) * w.z;

            // Macro and detail layers sample only the main projection (three extra reads in total).
            half wMax = max(w.x, max(w.y, w.z));
            float2 uvD = w.x >= wMax ? uvX : (w.y >= wMax ? uvY : uvZ);
            half macro = tex2Dbias(_MainTex, float4(uvD * 0.137 + 0.31, 0, 6)).g;          // blurred: soft blotches
            half macro2 = tex2Dbias(_MainTex, float4(uvD.yx * 0.051 + 0.67, 0, 7)).g;
            albedo.rgb *= lerp(1, (macro + macro2) * 1.0, _Macro);
            float camDist = distance(_WorldSpaceCameraPos, IN.worldPos);
            half near = saturate(1 - camDist / max(_DetailDistance, 0.01)) * smoothstep(0.45, 0.75, wMax);
            half4 fine = tex2D(_MainTex, uvD * 4.17 + 0.23);
            albedo.rgb *= lerp(1, fine.rgb * 2, _Detail * near);

            // Whiteout-blended triplanar normal mapping.
            half3 tnX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
            half3 tnY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
            half3 tnZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);
            tnX = half3(tnX.xy + n.zy, abs(tnX.z) * n.x);
            tnY = half3(tnY.xy + n.zx, abs(tnY.z) * n.y);
            tnZ = half3(tnZ.xy + n.xy, abs(tnZ.z) * n.z);
            float3 nObj = normalize(tnX.zyx * w.x + tnY.yzx * w.y + tnZ.xyz * w.z);

            // Scaled object space -> world -> tangent space.
            float3 nWorld = normalize(mul(o2w, nObj / scale));
            float3 t2w0 = WorldNormalVector(IN, float3(1, 0, 0));
            float3 t2w1 = WorldNormalVector(IN, float3(0, 1, 0));
            float3 t2w2 = WorldNormalVector(IN, float3(0, 0, 1));
            o.Normal = normalize(mul(float3x3(t2w0, t2w1, t2w2), nWorld));

            half ao = lerp(1, IN.color.r, _Occlusion);
            fixed4 tint = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
            // Occlusion darkens ambient light fully and direct light half-way (reads as depth at night).
            o.Albedo = tint.rgb * albedo.rgb * unity_ColorSpaceDouble.rgb * lerp(1, ao, 0.5);
            o.Occlusion = ao;
            o.Smoothness = _Glossiness * albedo.a;
            o.Metallic = _Metallic;
            o.Emission = UNITY_ACCESS_INSTANCED_PROP(Props, _EmissionColor).rgb;
            o.Alpha = 1;
        }
        ENDCG
    }

    FallBack "Diffuse"
}
