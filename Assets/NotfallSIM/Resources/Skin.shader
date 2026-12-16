// Haut des Patienten (URP, ohne Shader Graph). Werte aus skin.json, gesetzt von AnatomyPatient.
// - Licht unter der Haut: Wrap-Lighting je Farbkanal (Rot streut am weitesten), Green 2004 (GPU Gems Kap. 16)
// - Glanz: zwei GGX-Keulen, F0 0,028 (Weyrich 2006); Schweiß macht die Oberfläche glatter
// - Feinstruktur: Poren als Normalenstörung aus Rauschen auf der Ruhelage (UV0 = Modellposition, schwimmt nicht)
// - Durchblutung: Blässe, Zyanose (betont an Gesicht und Händen), Marmorierung von den Knien aus
Shader "NotfallSIM/Skin"
{
    Properties
    {
        _BaseColor ("Hautton", Color) = (0.86, 0.67, 0.55, 1)
        _PaleColor ("Blass", Color) = (0.87, 0.80, 0.75, 1)
        _CyanColor ("Zyanotisch", Color) = (0.56, 0.60, 0.76, 1)
        _MottleColor ("Marmoriert", Color) = (0.52, 0.30, 0.42, 1)
        _Pallor ("Blässe", Range(0, 1)) = 0
        _Cyanosis ("Zyanose", Range(0, 1)) = 0
        _Mottling ("Marmorierung", Range(0, 1)) = 0
        _Sweat ("Schweiß", Range(0, 1)) = 0
        _Wrap ("Wrap je Kanal", Vector) = (0.55, 0.25, 0.15, 0)
        _F0 ("F0", Float) = 0.028
        _Rough ("Rauheit (2 Keulen)", Vector) = (0.35, 0.6, 0, 0)
        _PoreScale ("Porenmaßstab", Float) = 900
        _PoreStrength ("Porenstärke", Range(0, 1)) = 0.35
        _KneeR ("Knie rechts", Vector) = (0.074, -0.415, 0, 0)
        _KneeL ("Knie links", Vector) = (-0.075, -0.414, 0, 0)
        _Head ("Gesicht", Vector) = (0, 0.70, 0.08, 0)
        _HandR ("Hand rechts", Vector) = (0.27, -0.08, 0.05, 0)
        _HandL ("Hand links", Vector) = (-0.27, -0.08, 0.05, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _PaleColor, _CyanColor, _MottleColor;
            half _Pallor, _Cyanosis, _Mottling, _Sweat;
            float4 _Wrap, _Rough;
            float _F0, _PoreScale, _PoreStrength;
            float4 _KneeR, _KneeL, _Head, _HandR, _HandL;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // TEXCOORD2: Normale in der Ruhelage (für die Hautschäden: nur Haut, die zur Form schaut)
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 rest : TEXCOORD0; float3 restN : TEXCOORD2; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1;
                float3 rest : TEXCOORD2; float fog : TEXCOORD3; float3 restN : TEXCOORD4;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.rest = i.rest;
                o.restN = i.restN;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float vnoise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash3(i), hash3(i + float3(1,0,0)), f.x), lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x), lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            float fbm3(float3 x) { return 0.5 * vnoise(x) + 0.3 * vnoise(x * 2.07) + 0.2 * vnoise(x * 4.31); }

            // ---- Hautschäden (SkinDamage.cs): Formen in der Ruhelage, je 5 float4:
            // (P0, Art) (P1, halbe Breite) (Normale, Fenster) (Gleitrichtung, Stärke) (Zeit, Tiefe, Zufall, –)
            // Außerhalb des Material-CBUFFER: Felder können keine Materialeigenschaften sein (Shader ist dann nicht SRP-Batcher-fähig).
            float4 _Damage[320];
            float _DamageCount;    // Anzahl Formen
            float _DamageTime;     // Zeitachse der Wiedergabe (s); Formen erscheinen ab ihrer Zeit. Schockraum: groß
            float _DamageAgeMin;   // Minuten seit dem Unfall (Hämatomfarbe, Eintrocknen)

            struct Damage { float er, hb, ab, abDepth, dots, shreds, wet, height, tense; };

            void EvalDamage(float3 rest, float3 restN, inout Damage dm)
            {
                int count = (int)_DamageCount;
                [loop] for (int i = 0; i < count; i++)
                {
                    float4 A = _Damage[5 * i], B = _Damage[5 * i + 1], C = _Damage[5 * i + 2], D = _Damage[5 * i + 3], E = _Damage[5 * i + 4];
                    float since = _DamageTime - E.x;
                    if (since < 0) continue;
                    float3 n = C.xyz;
                    float3 r = rest - A.xyz;
                    int kind = (int)(A.w + 0.5);
                    if (kind == 4)          // Schwellung (Fraktur, Galea, Bauch): kugelförmiger Bereich, umfasst die ganze Gliedmaße
                    {
                        float us = length(r) / max(B.w, 1e-5);
                        if (us > 1.4) continue;
                        float inten4 = D.w, seed4 = E.z;
                        float ms = 1 - smoothstep(0.3, 1.05, us + (fbm3(rest * 18 + seed4) - 0.5) * 0.35);
                        // gespannte Haut: Poren und Falten verstreichen, Oberfläche glänzt, leicht blass-rosig
                        dm.tense = max(dm.tense, ms * inten4);
                        // Frakturhämatom: wird erst nach Stunden durch die Haut sichtbar, fleckig, sinkt nach unten (Schwerkraft)
                        float ageS = _DamageAgeMin + since / 60;
                        float appear = smoothstep(25, 240, ageS);
                        float below = saturate(0.6 - (rest.y - A.y) / max(B.w, 1e-5));
                        float blot = smoothstep(0.35, 0.8, fbm3(rest * 22 + seed4 + 11));
                        dm.hb = max(dm.hb, E.y * inten4 * appear * ms * blot * (0.35 + 0.65 * below) * 0.75);
                        continue;
                    }
                    float hn = dot(r, n);
                    if (abs(hn) > C.w) continue;
                    // Gegenseite (z. B. Innenseite des Oberarms neben einer Prellmarke am Brustkorb) bleibt frei
                    float facing = dot(restN, n);
                    if (dot(restN, restN) > 0.25 && facing < 0) continue;
                    float3 rp = r - hn * n;
                    float3 sg = B.xyz - A.xyz; sg -= dot(sg, n) * n;
                    float l2 = dot(sg, sg);
                    float tu = l2 > 1e-10 ? dot(rp, sg) / l2 : 0;
                    float u, along = 1;
                    if (kind == 0 || l2 <= 1e-10) u = length(rp - saturate(tu) * sg) / max(B.w, 1e-5);   // Prellung: runde Enden
                    else
                    {
                        // Ketten (Gurt, Schürfspur, Striemen): Abstand zur Geraden, Enden quer abgeschnitten — runde Enden zeichneten an
                        // jeder Nahtstelle einen Bogen. Das Rauschen am Ende hängt nur vom Ort ab, Nachbarstücke schließen also lückenlos.
                        u = length(rp - tu * sg) / max(B.w, 1e-5);
                        float rag = kind == 3 ? 0 : (vnoise(rest * 55) - 0.5) * 0.25;
                        along = smoothstep(-0.04, 0.0, tu + rag) * (1 - smoothstep(1.0, 1.04, tu + rag));
                    }
                    if (u > 1.7 || along <= 0) continue;
                    float fade = (1 - smoothstep(0.55 * C.w, C.w, abs(hn))) * along;
                    float inten = D.w * fade, seed = E.z;
                    // Hämatom braucht Minuten (Blut tritt ins Gewebe aus); in der Wiedergabe nur Rötung
                    float grow = 1 - exp(-(_DamageAgeMin + since / 60) / 8);
                    if (kind == 0)          // Prellung
                    {
                        float e = u + (fbm3(rest * 45 + seed) - 0.5) * 0.55;
                        float m = (1 - smoothstep(0.3, 1.0, e)) * (0.7 + 0.6 * vnoise(rest * 95 + seed));
                        dm.er = max(dm.er, m * inten);
                        dm.hb = max(dm.hb, m * inten * grow);
                        dm.height += 0.003 * m * inten * grow;            // Schwellung
                    }
                    else if (kind == 2)     // Doppelstriemen: zwei Streifen, Mitte blass
                    {
                        float wob = (vnoise(rest * 160 + seed) - 0.5) * 0.12;
                        float z = (u - 0.82 + wob) / 0.11;
                        float m = exp(-z * z);
                        m *= 0.75 + 0.5 * vnoise(rest * 260 + seed);
                        dm.er = max(dm.er, m * inten);
                        dm.hb = max(dm.hb, m * inten * (0.55 + 0.45 * grow));
                        dm.height += 0.0012 * smoothstep(1.0, 0.4, u) * inten * grow;
                    }
                    else if (kind == 3)     // Gurtmarke: scharf begrenztes Band, Ränder kräftiger und geschürft
                    {
                        float e = u + (vnoise(rest * 130 + seed) - 0.5) * 0.07;
                        float m = 1 - smoothstep(0.88, 1.0, e);
                        float edge = smoothstep(0.62, 0.93, e) * m;
                        float b = m * (0.6 + 0.4 * edge) * (0.8 + 0.4 * vnoise(rest * 70 + seed));
                        dm.er = max(dm.er, saturate(b * inten * 1.3));
                        dm.hb = max(dm.hb, b * inten * grow * 0.9);
                        float burn = edge * E.y * step(0.45, vnoise(rest * 380 + seed));
                        dm.ab = max(dm.ab, burn * inten);
                        dm.abDepth = max(dm.abDepth, 0.2 * burn);
                    }
                    else                    // Schürfung: Streifen in Gleitrichtung, punktförmige Blutungen, Hautfetzen
                    {
                        float3 sd = normalize(D.xyz + 1e-6);
                        float3 ac = cross(n, sd);
                        float e = u + (fbm3(rest * 38 + seed) - 0.5) * 0.65;
                        float m = 1 - smoothstep(0.45, 1.0, e);
                        float streak = vnoise(float3(dot(rest, ac) * 650, dot(rest, sd) * 14, seed));
                        float s2 = smoothstep(0.3, 0.8, streak);
                        float cov = m * lerp(0.45, 1, s2);
                        float depth = E.y * (0.55 + 0.45 * s2) * smoothstep(1.0, 0.2, e);
                        float dots = step(0.86, hash3(floor(rest * 650) + seed)) * m * saturate(depth * 1.6);
                        float shred = smoothstep(0.65, 0.92, e) * (1 - smoothstep(0.92, 1.12, e)) * step(0.55, vnoise(rest * 320 + seed));
                        dm.ab = max(dm.ab, cov * inten);
                        dm.abDepth = max(dm.abDepth, depth * inten);
                        dm.dots = max(dm.dots, dots * inten);
                        dm.shreds = max(dm.shreds, shred * inten);
                        dm.er = max(dm.er, saturate(1.4 - e) * 0.6 * inten);  // Randrötung
                        float dry = saturate((_DamageAgeMin + since / 60) / 120);
                        dm.wet = max(dm.wet, cov * inten * (1 - dry) * (0.4 + 0.6 * depth));
                        dm.height -= (0.0005 * depth + 0.00025 * s2) * cov * inten;  // Oberhaut fehlt, Rillen
                    }
                }
            }

            // eigener Name: D_GGX gibt es schon in der Core-Bibliothek (BSDF.hlsl) — doppelt definiert = Shaderfehler (pink)
            float SkinGGX(float nh, float a) { float a2 = a * a; float d = nh * nh * (a2 - 1) + 1; return a2 / (PI * d * d + 1e-6); }

            half3 ShadeSkin(Light l, float3 n, float3 v, half3 albedo, float rough1, float rough2)
            {
                float nl = dot(n, l.direction);
                // Streuung: je Kanal „umgewickeltes“ Licht, Rot dringt am tiefsten ein
                float3 wrap = saturate((nl + _Wrap.xyz) / (1 + _Wrap.xyz));
                half atten = l.distanceAttenuation * l.shadowAttenuation;
                // Schattenkante leicht rötlich (Streuung in den Schatten hinein)
                half3 shadowTint = lerp(half3(1, 0.35, 0.25), half3(1, 1, 1), l.shadowAttenuation);
                half3 diffuse = albedo * wrap * l.color * l.distanceAttenuation * lerp(l.shadowAttenuation, 1, 0.15 * shadowTint);
                float3 h = normalize(l.direction + v);
                float nh = saturate(dot(n, h)), lh = saturate(dot(l.direction, h)), nlp = saturate(nl);
                float F = _F0 + (1 - _F0) * pow(1 - lh, 5);
                float D = 0.85 * SkinGGX(nh, rough1 * rough1) + 0.15 * SkinGGX(nh, rough2 * rough2);
                float vis = 0.25 / max(lh * lh * (rough1 + 0.5), 0.05);
                half3 spec = (F * D * vis * nlp) * l.color * atten;
                return diffuse + spec;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                // Poren: Gradient eines feinen Rauschens auf der Ruhelage
                float3 q = i.rest * _PoreScale;
                float e = 0.35;
                float n0 = vnoise(q);
                float3 g = float3(vnoise(q + float3(e, 0, 0)) - n0, vnoise(q + float3(0, e, 0)) - n0, vnoise(q + float3(0, 0, e)) - n0) / e;
                float3 gw = TransformObjectToWorldDir(g, false);
                n = normalize(n - _PoreStrength * 0.15 * (gw - dot(gw, n) * n));

                // Durchblutung
                half3 albedo = _BaseColor.rgb * (0.94 + 0.12 * vnoise(i.rest * 40));             // leichte Fleckigkeit
                albedo = lerp(albedo, _PaleColor.rgb, _Pallor * 0.85);
                float face = exp(-dot(i.rest - _Head.xyz, i.rest - _Head.xyz) / 0.004);
                float hands = exp(-dot(i.rest - _HandR.xyz, i.rest - _HandR.xyz) / 0.006) + exp(-dot(i.rest - _HandL.xyz, i.rest - _HandL.xyz) / 0.006);
                float cyan = _Cyanosis * saturate(0.45 + 0.55 * saturate(face + hands));
                albedo = lerp(albedo, _CyanColor.rgb, cyan * 0.75);
                // Marmorierung: netzförmig, von den Knien aus mit der Schwere größer
                float dk = min(distance(i.rest.xy, _KneeR.xy), distance(i.rest.xy, _KneeL.xy));
                float reach = saturate(1 - dk / (0.06 + 0.45 * _Mottling));
                float3 wp = i.rest * 28 + 2.5 * float3(vnoise(i.rest * 9), vnoise(i.rest * 9 + 3.1), vnoise(i.rest * 9 + 6.7)); // verzerrtes Netz
                float ridge = 1 - abs(2 * vnoise(wp) - 1);
                float spots = smoothstep(0.35, 0.75, vnoise(i.rest * 6));                                               // fleckig, nicht flächig
                float mottle = smoothstep(0.62, 0.95, ridge) * (0.35 + 0.65 * spots) * reach * _Mottling;
                albedo = lerp(albedo, _MottleColor.rgb, mottle * 0.6);

                float rough1 = lerp(_Rough.x, 0.18, _Sweat) * (0.9 + 0.2 * n0);
                float rough2 = _Rough.y;

                // Hautschäden
                Damage dm = (Damage)0;
                if (_DamageCount > 0) EvalDamage(i.rest, normalize(i.restN + 1e-6), dm);
                // Rötung (Hyperämie) sofort, Hämatom frisch dunkelrot-violett, nach Stunden blauviolett (Desoxygenierung)
                albedo = lerp(albedo, albedo * half3(0.97, 0.52, 0.5), saturate(dm.er) * 0.7);
                float ageB = 1 - exp(-_DamageAgeMin / 65);
                half3 hbTint = lerp(half3(0.62, 0.24, 0.3), half3(0.42, 0.3, 0.55), ageB);
                albedo = lerp(albedo, albedo * hbTint * 1.25, saturate(dm.hb) * 0.85);
                // Schürfung: Lederhaut rosa bis tiefrot, Blutpunkte, Kruste nach Stunden, weißliche Oberhautfetzen
                half3 raw = lerp(half3(0.82, 0.47, 0.42), half3(0.56, 0.1, 0.08), saturate(dm.abDepth));
                raw = lerp(raw, half3(0.32, 0.03, 0.03), saturate(dm.dots));
                float crust = saturate((_DamageAgeMin - 60) / 240);
                raw = lerp(raw, half3(0.4, 0.15, 0.1), crust * 0.75);
                raw = lerp(raw, half3(0.9, 0.84, 0.76), saturate(dm.shreds) * 0.85);
                albedo = lerp(albedo, raw, saturate(dm.ab));
                rough1 = lerp(rough1, 0.75, saturate(dm.ab) * 0.6);
                rough1 = lerp(rough1, 0.1, saturate(dm.wet));
                // gespannte, geschwollene Haut: glatter Glanz, Poren verstrichen, etwas blass-rosig
                float tense = saturate(dm.tense);
                rough1 = lerp(rough1, 0.3, tense * 0.6);   // in Unity mit 0,2/0,75 zu nass-glitzernd
                albedo = lerp(albedo, albedo * half3(1.03, 0.9, 0.88), tense * 0.35);
                n = normalize(lerp(n, normalize(i.normalWS), tense * 0.85));
                // Höhe (Schwellung, fehlende Oberhaut, Rillen) als Normale über den Oberflächengradienten
                {
                    float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
                    float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
                    float det = dot(dpdx, r1);
                    float hgt = dm.height;
                    float3 grad = abs(det) > 1e-12 ? (ddx(hgt) * r1 + ddy(hgt) * r2) / det : 0;
                    n = normalize(n - grad);
                }

                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                half3 col = albedo * SampleSH(n);
                // Umgebungsspiegelung (Reflexionsprobe): Fresnel mit der Haut-F0; feuchte Stellen (Schweiß, Schürfung) glänzen stärker
                float nv = saturate(dot(n, v));
                float fr = _F0 + (1 - _F0) * pow(1 - nv, 5);
                half3 env = GlossyEnvironmentReflection(reflect(-v, n), rough1, 1);
                col += env * fr * 0.9;
                col += ShadeSkin(GetMainLight(shadowCoord), n, v, albedo, rough1, rough2);
                #if defined(_ADDITIONAL_LIGHTS)
                // Zusatzlichter (OP-Leuchte usw.); LIGHT_LOOP_BEGIN deckt Forward und Forward+/Cluster ab
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    col += ShadeSkin(al, n, v, albedo, rough1, rough2);
                LIGHT_LOOP_END
                #endif
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert (Attributes i) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(i.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(i.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }
            half4 frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; };
            float4 vert (Attributes i) : SV_POSITION { return TransformObjectToHClip(i.positionOS.xyz); }
            half frag () : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert (Attributes i) { Varyings o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(i.normalOS); return o; }
            half4 frag (Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
