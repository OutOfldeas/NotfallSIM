// Augapfel (URP): Hornhaut mit Brechung (n = 1,336), Iris als Scheibe dahinter, Pupille in Millimetern, Lederhaut mit Gefäßen,
// Tränenfilm. Netz und Werte aus PatientEyes.cs; Objektachsen: z = Blickrichtung, y = oben, Radius 1 = Lederhaut.
Shader "NotfallSIM/Eye"
{
    Properties
    {
        _IrisColor ("Iris", Color) = (0.36, 0.25, 0.15, 1)
        _Pupil ("Pupille (mm Durchmesser)", Range(1, 9)) = 3
        _Iris ("Irisradius / Augapfelradius", Float) = 0.38
        _Lids ("Lidrand oben, unten (Grad)", Vector) = (12, -17, 0, 0)
        _Red ("Bindehaut gerötet", Range(0, 1)) = 0.15
        _Pallor ("Blässe", Range(0, 1)) = 0
        _Dry ("Tränenfilm trocken", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _IrisColor; float4 _Lids; float _Pupil, _Iris; half _Red, _Pallor, _Dry;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "NsPragmas.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NsLib.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 dir : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 pos : TEXCOORD2; float3 nrm : TEXCOORD3; };
            Varyings vert (Attributes i)
            {
                Varyings o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.pos = i.dir; o.nrm = i.normalOS;
                return o;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float3 p = i.pos, n = normalize(i.normalWS), nl = normalize(i.nrm);
                float3 vw = normalize(GetWorldSpaceViewDir(i.positionWS)), v = normalize(TransformWorldToObjectDir(vw));
                float rho = length(p.xy), limb = smoothstep(_Iris * 1.10, _Iris * 0.93, rho) * step(0, p.z);
                // Blick durch die Hornhaut auf die Irisebene (Brechung, sonst liegt die Iris wie aufgemalt)
                float3 t = refract(-v, nl, 1 / 1.336); float zi = sqrt(1 - _Iris * _Iris) - 0.02; float2 q = (p.xy + t.xy * ((p.z - zi) / max(-t.z, 0.2))) / _Iris;
                float r = length(q), a = atan2(q.y, q.x), rp = _Pupil * 0.5 / 5.85;
                float fib = nsNoise(float3(a * 22, r * 3.0, 1)) * 0.6 + nsNoise(float3(a * 47, r * 5.0, 9)) * 0.4, coll = exp(-Sq((r - rp - 0.20) / 0.07));
                float3 iris = _IrisColor.rgb * (0.45 + 1.0 * fib) * (1 + 0.5 * coll) * lerp(0.35, 1, smoothstep(1.02, 0.80, r));
                iris = lerp(iris, 0.003, smoothstep(rp + 0.035, rp - 0.01, r));
                // Lederhaut: elfenbein, Gefäße von den Winkeln her, zum Rand rosa
                float side = saturate(abs(p.x) * 1.5 - 0.25), ridge = 1 - abs(2 * nsNoise(float3(p.x * 9 + 2 * nsNoise(p * 7), p.y * 34, p.z * 5)) - 1), ridge2 = 1 - abs(2 * nsNoise(float3(p.x * 21, p.y * 70 + 4 * nsNoise(p * 11), 3)) - 1);
                float ves = (smoothstep(0.90, 1.0, ridge) + 0.5 * smoothstep(0.90, 1.0, ridge2)) * (0.15 + side) * (0.35 + 1.4 * _Red) * (1 - 0.7 * _Pallor);
                float3 scl = nsHb(float3(0.70, 0.665, 0.62), 0.0012 + 0.010 * _Red * side + 0.030 * saturate(ves) + 0.018 * smoothstep(0.62, 0.95, abs(p.x)) * (1 - 0.7 * _Pallor), 0.85);
                float3 alb = lerp(scl, iris, limb); alb = lerp(alb, alb * float3(0.45, 0.48, 0.55), exp(-Sq((rho - _Iris * 1.0) / 0.032)) * 0.75 * step(0, p.z));
                // Verschattung durch die Lider (Lidspalte ist eine Mulde), oben stärker (Wimpern)
                float el = degrees(asin(clamp(p.y / max(length(p), 1e-4), -1, 1)));
                float occ = saturate(0.10 + 0.90 * smoothstep(-1, 11, _Lids.x - el)) * saturate(0.35 + 0.65 * smoothstep(-1, 6, el - _Lids.y)) * lerp(1, 0.45, smoothstep(0.55, 0.9, abs(p.x)));
                NsSurface s = nsSurface(alb, n);
                s.sss = float3(0.05, 0.02, 0.015); s.f0 = 0.025; s.rough = 0.35; s.occ = occ; s.coat = 1 - 0.8 * _Dry; s.coatRough = lerp(0.045, 0.3, _Dry);
                float3 wob = nsNoiseD(p * 26).yzw * 0.0016 * (1 - limb); s.nc = normalize(n + TransformObjectToWorldDir(wob, false) * 14); s.nd = n;
                return half4(nsShade(s, i.positionWS, i.positionCS) * lerp(0.55, 1, occ), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma vertex nsPassVert
            #pragma fragment nsPassFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define NS_SHADOW 1
            #include "NsPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex nsPassVert
            #pragma fragment nsPassFrag
            #define NS_DEPTH 1
            #include "NsPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex nsPassVert
            #pragma fragment nsPassFrag
            #define NS_DEPTHNORMALS 1
            #include "NsPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
