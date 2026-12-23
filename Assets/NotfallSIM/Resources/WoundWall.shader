// Offenes Gewebe (URP): Wundwände echter Hautschnitte (SkinCut), Amputationsstumpf (StumpBuilder) und Bruchflächen.
// UV0 = Modellposition (Muster ortsfest), UV1 = (Tiefe unter der Haut, Dicke Haut + Fett, Tiefe des Wundgrunds) in Modelleinheiten,
// UV3 = (Gewebeart, x, y, z): Art unter dem Fett aus dem Anatomiemodell — 1 Muskel, 2 Septum/Faszie, 3 Knochen, 4 Organ, 5 Mark;
//       xyz = Faserrichtung · 0,5 + 0,5 (Muskel, Fett, Septum) bzw. Farbe der Struktur (Organ).
// Aufbau: Oberhaut (dünn), Lederhaut 2,5 mm (blass, Blutpunkte), Unterhautfett (gelbe Läppchen mit Septen und Gefäßen), Faszie 1 mm
// (weißlich, sehnig), Muskel (Faserbündel mit hellem Perimysium, quer als Felder, längs als Stränge), Knochen (Rinde, Knochenhaut).
// Darauf ein Blutfilm in Millimetern (nsBlood): läuft in den Mulden zusammen, steht im Wundgrund. Nass, opak, beidseitig.
Shader "NotfallSIM/WoundWall"
{
    Properties
    {
        _Blood ("Blutfilm (mm)", Range(0, 0.4)) = 0.035
        _Pool ("Blut im Wundgrund (Anteil der Tiefe)", Range(0, 1)) = 0.22
        _Wet ("Feuchtigkeit", Range(0, 1)) = 0.9
        _Dry ("Eingetrocknet", Range(0, 1)) = 0
        _Pallor ("Blässe", Range(0, 1)) = 0
        _Dermis ("Dicke Lederhaut (Modelleinheiten)", Float) = 0.0022
        _Fascia ("Dicke Faszie (Modelleinheiten)", Float) = 0.0009
        _UseSection ("Gewebeart aus der Querschnittskarte", Float) = 0
        [NoScaleOffset] _Section ("Querschnitt (Art, Grenzabstand, Struktur)", 2D) = "black" {}
        _SecO ("Karte: Ecke, Bereich des Grenzabstands", Vector) = (0, 0, 0, 0.008)
        _SecU ("Karte: Achse U / Breite", Vector) = (1, 0, 0, 0)
        _SecV ("Karte: Achse V / Breite", Vector) = (0, 0, 1, 0)
        _SecN ("Karte: Normale", Vector) = (0, -1, 0, 0)
        _Clots ("Geronnenes Blut auf der Fläche", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Blood, _Pool, _Wet, _Dry, _Pallor, _Dermis, _Fascia, _UseSection, _Clots;
            float4 _SecO, _SecU, _SecV, _SecN;
        CBUFFER_END
        TEXTURE2D(_Section); SAMPLER(sampler_Section);
        ENDHLSL
        Pass
        {
            Name "WoundWall"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "NsPragmas.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "NsLib.hlsl"
            #include "NsTissue.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 uv0 : TEXCOORD0; float3 uv1 : TEXCOORD1; float4 uv3 : TEXCOORD3; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 model : TEXCOORD2; float3 layer : TEXCOORD3; float4 tissue : TEXCOORD4; };
            Varyings vert (Attributes i)
            {
                Varyings o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.model = i.uv0; o.layer = i.uv1; o.tissue = i.uv3;
                return o;
            }
            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 p = i.model, ng = normalize(i.normalWS) * (front ? 1 : -1); NsFrame f = nsFrame(i.positionWS, ng, p);
                float depth = max(0, i.layer.x), sub = max(i.layer.y, _Dermis + 0.0006), total = max(i.layer.z, depth);
                // Schichtgrenzen wellig: Fettläppchen drücken gegen Lederhaut und Faszie
                float w1 = nsNoise(p * 190) - 0.5, w2 = nsNoise(p * 520 + 3) - 0.5, dz = depth + w1 * 0.0014 + w2 * 0.0006;
                float kind = i.tissue.x, clot = 0; NsTissue t = nsDermis(p, f, saturate(depth / _Dermis));
                [branch] if (_UseSection > 0.5)
                {
                    // Stumpf: Art aus der Karte des Querschnitts; Grenzen etwas verwackelt, damit keine Bildpunkte zu sehen sind
                    float3 q0 = p - _SecO.xyz + (float3(nsNoise(p * 900), nsNoise(p * 900 + 5), nsNoise(p * 900 + 9)) - 0.5) * 0.0011 + (float3(nsNoise(p * 260), nsNoise(p * 260 + 5), nsNoise(p * 260 + 9)) - 0.5) * 0.0016;
                    float4 sec = SAMPLE_TEXTURE2D_LOD(_Section, sampler_Section, float2(dot(q0, _SecU.xyz), dot(q0, _SecV.xyz)), 0); int k = (int)(sec.r * 255.0 / 40.0 + 0.5); float edge = sec.g * _SecO.w, part = sec.b;
                    float3 fib = normalize(_SecN.xyz + (float3(frac(part * 7.3), frac(part * 13.7), frac(part * 29.1)) - 0.5) * 0.7);
                    NsTissue d;
                    if (k == 0) d = nsFat(p, f);
                    else if (k == 1) { d = nsMuscle(p, f, fib); d.albedo *= lerp(0.72, 1.25, frac(part * 17.0)); nsMix(d, nsFascia(p, f, fib), smoothstep(0.0009, 0.0003, edge)); }
                    else if (k == 3) d = nsBone(p, f, 1);
                    else if (k == 4) { d = nsBone(p, f, 1); clot = 1; }
                    else if (k == 5) { d = nsFascia(p * 0.45, f, fib); d.albedo *= float3(1.0, 0.94, 0.78); }
                    else d = nsFascia(p, f, fib);
                    nsMix(t, d, smoothstep(_Dermis - 0.00025, _Dermis + 0.00025, dz));
                    // Gerinnsel sammeln sich in den Mulden und an den Gefäßen
                    clot = max(clot, _Clots * smoothstep(0.58, 0.72, nsFbm(p * 62 + 3)) * smoothstep(0.004, 0.010, depth));
                }
                else
                {
                NsTissue fat = nsFat(p, f);
                nsMix(t, fat, smoothstep(_Dermis - 0.00025, _Dermis + 0.00025, dz));
                nsMix(t, nsFascia(p, f, i.tissue.yzw * 2 - 1), smoothstep(sub - 0.0003, sub, dz));
                NsTissue deep = nsMuscle(p, f, i.tissue.yzw * 2 - 1);
                nsMix(deep, nsFascia(p, f, i.tissue.yzw * 2 - 1), saturate(1 - abs(kind - 2)));
                nsMix(deep, nsBone(p, f, 0), smoothstep(2.4, 2.6, kind) * step(kind, 3.5));
                nsMix(deep, nsOrgan(p, f, i.tissue.yzw), smoothstep(3.4, 3.6, kind) * step(kind, 4.5));
                nsMix(deep, nsBone(p, f, 1), step(4.5, kind));
                nsMix(t, deep, smoothstep(sub + _Fascia - 0.0002, sub + _Fascia + 0.0002, dz));
                }
                t.albedo = lerp(t.albedo, t.albedo * float3(1.02, 1.12, 1.12) + 0.02, _Pallor * 0.6);

                // Blut: dünner Film, dicker in den Mulden des Gewebes; Tropfbahnen von durchtrennten Hautgefäßen; im Grund steht es
                float3 q = float3(dot(p, float3(1, 0.13, 0.21)), dot(p, float3(0.17, 1, 0.11)), dot(p, float3(0.23, 0.07, 1)));
                float runs = smoothstep(0.62, 0.92, nsNoise(q * 340 + 9)) * smoothstep(0.0, 0.0025, depth);
                float mm = _Blood * (0.25 + 1.5 * Sq(nsNoise(p * 330 + 1.7)) + 1.3 * saturate(-t.h * 2.2) + 1.8 * runs);
                float bottom = saturate((depth - total * (1 - _Pool)) / max(total * _Pool, 1e-4)); mm += _Pool > 0.01 ? 1.6 * bottom * bottom * step(0.004, total) : 0;
                mm = mm * t.hold + clot * (0.35 + 0.9 * nsNoise(p * 210)); float3 cg = clot * nsNoiseD(p * 330).yzw * 0.22;
                float3 alb = nsBloodOver(t.albedo, mm, 0.86, _Dry);

                float smooth01 = saturate(mm / 0.35);                                    // Blut füllt die Feinstruktur auf
                float3 n = normalize(ng - nsGrad(f, t.g * (1 - 0.75 * smooth01) + cg));
                NsSurface s = nsSurface(alb, n); s.nd = normalize(lerp(n, ng, 0.35)); s.rough = lerp(t.rough, 0.6, _Dry * 0.6); s.f0 = 0.035;
                s.sss = float3(0.10, 0.035, 0.02) * t.sss;
                s.coat = _Wet * t.wet * (1 - 0.8 * _Dry); s.coatRough = lerp(0.17, 0.07, smooth01); s.nc = normalize(lerp(n, ng, 0.25 + 0.5 * smooth01));
                s.occ = lerp(1, 0.38, saturate(depth / max(total, 0.004)) * saturate(total / 0.012)) * (0.7 + 0.3 * saturate(1 + t.h * 1.6));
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
            #include "NsPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
