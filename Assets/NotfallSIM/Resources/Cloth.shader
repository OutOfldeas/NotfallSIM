// Stoff (URP): Unterhose, Mullbinde, Laken, Gurt. Leinwandbindung aus der Ruhelage (UV0, Meter), weicher Streuglanz der Fasern,
// Falten, Blut zieht ein: _Soak = Ort (Ruhelage) und Radius, am Rand läuft der Fleck in den Fäden aus.
Shader "NotfallSIM/Cloth"
{
    Properties
    {
        _BaseColor ("Farbe", Color) = (0.2, 0.22, 0.28, 1)
        _Threads ("Fäden je Meter", Float) = 1800
        _Relief ("Webrelief", Range(0, 1)) = 0.6
        _Folds ("Falten", Range(0, 1)) = 0.5
        _Fuzz ("Faserglanz", Range(0, 1)) = 0.35
        _Soak ("Blutfleck: Ort, Radius", Vector) = (0, 0, 0, 0)
        _SoakDry ("Blutfleck getrocknet", Range(0, 1)) = 0
        _Hem ("Am Saum abschneiden (UV1.y)", Float) = 0
        _Hide ("Nicht zeichnen", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor; float4 _Soak; float _Hem, _Hide; float _Threads; half _Relief, _Folds, _Fuzz, _SoakDry;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "NsPragmas.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NsLib.hlsl"
            void NsClip(float3 uv0, float4 uv1) { clip(_Hide > 0.5 ? -1 : _Hem > 0.5 ? uv1.y : 1); }
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 rest : TEXCOORD2; float4 uv1 : TEXCOORD3; };
            Varyings vert (Attributes i)
            {
                Varyings o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.rest = i.uv0; o.uv1 = i.uv1;
                return o;
            }
            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                NsClip(i.rest, i.uv1);
                float3 p = i.rest, ng = normalize(i.normalWS) * (front ? 1 : -1); NsFrame f = nsFrame(i.positionWS, ng, p);
                // Fadenrichtungen: Kette entlang y, Schuss rundum — im Ruheraum, je nach Flächenlage x oder z
                float3 rn = normalize(cross(f.dRy, f.dRx) + 1e-9); float3 u = abs(rn.x) > abs(rn.z) ? float3(0, 0, 1) : float3(1, 0, 0), w = abs(rn.y) > 0.8 ? float3(0, 0, 1) : float3(0, 1, 0); if (abs(rn.y) > 0.8) u = float3(1, 0, 0);
                float a = dot(p, u) * _Threads, b = dot(p, w) * _Threads, l = saturate(1.8 - 4.5 * f.px * _Threads);      // Fäden ausblenden, bevor sie unter 2,5 Pixel fallen (sonst Moiré)
               
                float par = frac((floor(a) + floor(b)) * 0.5) * 2, ha = sin(frac(a) * PI), hb = sin(frac(b) * PI);      // Leinwand: abwechselnd oben und unten
                float3 g = 0; g += (par > 0.5 ? u * cos(frac(a) * PI) : w * cos(frac(b) * PI)) * 0.9 * _Relief * l;
                float gap = lerp(0.12, saturate(1 - max(ha, hb)) * 0.7, l);                                              // Lücken zwischen den Fäden
                // Falten: gezogener Stoff, quer zur Spannung; nach unten gröber
                float4 f1 = nsNoiseD(p * float3(34, 90, 34) + 1.5 * nsNoise(p * 16)), f2 = nsNoiseD(p * float3(95, 210, 95));
                g += (f1.yzw * float3(34, 90, 34) * 0.0030 + f2.yzw * float3(95, 210, 95) * 0.0006) * _Folds;
                float3 n = normalize(ng - nsGrad(f, g));
                float3 alb = _BaseColor.rgb * (0.92 + 0.16 * nsNoise(p * 120)) * (1 - gap);
                float hem = i.uv1.x; alb *= 1 - 0.25 * hem;                                                           // Bund und Saum doppelt gelegt
                // Blut im Stoff: Kapillaren ziehen es entlang der Fäden, der Rand ist satter (Verdunstungsrand)
                float so = 0, wetc = 0;
                if (_Soak.w > 0.001)
                {
                    float d = distance(p, _Soak.xyz) / _Soak.w + (nsFbm(p * 90) - 0.5) * 0.55 + (nsNoise(float3(a, b * 0.12, 1)) + nsNoise(float3(a * 0.12, b, 2)) - 1) * 0.10 * l;
                    so = smoothstep(1.0, 0.90, d); float mm = so * (0.10 + 0.10 * smoothstep(0.65, 0.95, d) + 0.22 * smoothstep(0.7, 0.1, d));
                    alb = nsBloodOver(alb, mm, 0.75, _SoakDry); wetc = so * (1 - _SoakDry) * smoothstep(1.0, 0.5, d);
                }
                NsSurface s = nsSurface(alb, n); s.rough = lerp(0.88, 0.45, wetc); s.f0 = 0.04; s.nd = normalize(lerp(ng, n, 0.8)); s.sss = 0.03; s.occ = 1 - gap * 0.8;
                s.coat = wetc * 0.55; s.coatRough = 0.22; s.nc = n;
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS)); float rim = pow(1 - saturate(dot(n, v)), 3) * _Fuzz * (1 - so);
                s.albedo += rim * (0.10 + 0.5 * _BaseColor.rgb);
                return half4(nsShade(s, i.positionWS, i.positionCS), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex nsPassVert
            #pragma fragment nsPassFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define NS_SHADOW 1
            #define NS_CLIP 1
            void NsClip(float3 uv0, float4 uv1) { clip(_Hide > 0.5 ? -1 : _Hem > 0.5 ? uv1.y : 1); }
            #include "NsPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex nsPassVert
            #pragma fragment nsPassFrag
            #define NS_DEPTH 1
            #define NS_CLIP 1
            void NsClip(float3 uv0, float4 uv1) { clip(_Hide > 0.5 ? -1 : _Hem > 0.5 ? uv1.y : 1); }
            #include "NsPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex nsPassVert
            #pragma fragment nsPassFrag
            #define NS_DEPTHNORMALS 1
            #define NS_CLIP 1
            void NsClip(float3 uv0, float4 uv1) { clip(_Hide > 0.5 ? -1 : _Hem > 0.5 ? uv1.y : 1); }
            #include "NsPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
