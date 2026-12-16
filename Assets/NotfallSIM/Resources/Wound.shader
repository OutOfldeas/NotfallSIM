// Verletzungszeichen auf der Haut und Blutlachen: Farbe aus der Vertexfarbe, Ausdehnung über _Amount mit
// unregelmäßigem Rand (Rauschen je Pixel), feuchter Glanz über _Wet. Transparent über der Haut, URP, ohne Shader Graph.
// UV0 = Modellposition (für das Rauschen, bleibt beim Wachsen ortsfest), UV1.x = Abfall 1 (Mitte) … 0 (Rand).
// Tiefe: der Abfall dient als Höhenfeld (Wundgrund in der Mitte), daraus Normale (Oberflächengradient, Mikkelsen 2010),
// Verschattung im Wundgrund und ein leicht erhabener Wundrand. Trocknung: _Dry 0 frisch … 1 eingetrocknet (dunkler, matt).
Shader "NotfallSIM/Wound"
{
    Properties
    {
        _Amount ("Ausprägung", Range(0, 1)) = 1
        _Wet ("Feuchtigkeit", Range(0, 1)) = 0
        _NoiseScale ("Rauschmaßstab", Float) = 60
        _Edge ("Randunschärfe", Range(0.01, 0.5)) = 0.18
        _Irregular ("Unregelmäßigkeit des Rands", Range(0, 1)) = 0.35
        _Depth ("Wundtiefe", Range(0, 1)) = 0
        _Strip ("Rinnsal (UV1 = quer, längs)", Range(0, 1)) = 0
        _Reveal ("Front des Rinnsals (längs)", Range(0, 1.2)) = 1.2
        _Dry ("Eingetrocknet", Range(0, 1)) = 0
        _Age ("Farbalter (Prellung)", Range(0, 1)) = 0
        _AgeColor ("Farbe gealtert", Color) = (0.30, 0.14, 0.36, 1)
        _DryColor ("Trockenes Blut", Color) = (0.24, 0.05, 0.04, 1)
        _Layers ("Gewebeschichten im Wundgrund", Range(0, 1)) = 0
        _Bridges ("Gewebebrücken (stumpfe Gewalt)", Range(0, 1)) = 0
        _Margin ("Quetsch-/Schürfsaum", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Wound"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Amount;
                half _Wet;
                float _NoiseScale;
                half _Edge;
                half _Irregular;
                half _Depth;
                half _Strip;
                half _Reveal;
                half _Dry;
                half4 _DryColor;
                half _Age;
                half4 _AgeColor;
                half _Layers;
                half _Bridges;
                half _Margin;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR;
                float3 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1;
                half4 color : COLOR; float3 model : TEXCOORD2; float2 uv1 : TEXCOORD3;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.color = i.color;
                o.model = i.uv0;
                o.uv1 = i.uv1;
                return o;
            }

            float hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float vnoise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash3(i), hash3(i + float3(1,0,0)), f.x), lerp(hash3(i + float3(0,1,0)), hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash3(i + float3(0,0,1)), hash3(i + float3(1,0,1)), f.x), lerp(hash3(i + float3(0,1,1)), hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float fbm(float3 x) { return 0.5 * vnoise(x) + 0.3 * vnoise(x * 2.1) + 0.2 * vnoise(x * 4.3); }

            half3 ShadeWound(Light l, float3 nrm, float3 v, half3 baseCol, half wet)
            {
                half ndl = saturate(dot(nrm, l.direction));
                half atten = l.distanceAttenuation * l.shadowAttenuation;
                float3 h = normalize(l.direction + v);
                half spec = pow(saturate(dot(nrm, h)), lerp(16, 200, wet)) * wet * 1.5;
                return (baseCol * ndl + spec) * l.color * atten;
            }

            half4 frag (Varyings i) : SV_Target
            {
                // Sichtbar, wo der Abfall (verrauscht) über der Schwelle liegt: wächst mit _Amount von der Mitte nach außen
                float n = fbm(i.model * _NoiseScale);
                // Fleck: UV1.x = Abfall. Rinnsal: UV1.x quer (0..1) → Profil, UV1.y längs; sichtbar bis zur Front _Reveal
                float falloff = _Strip > 0.5 ? 1 - abs(2 * i.uv1.x - 1) : i.uv1.x;
                float f = falloff + (n - 0.5) * _Irregular;
                float thr = 1 - _Amount;
                float a = smoothstep(thr, thr + _Edge, f) * i.color.a * step(0.001, _Amount);
                if (_Strip > 0.5) a *= 1 - smoothstep(_Reveal - 0.04, _Reveal, i.uv1.y + (n - 0.5) * 0.03);
                half3 baseCol = i.color.rgb * (0.85 + 0.3 * fbm(i.model * _NoiseScale * 2.7));

                float3 nrm = normalize(i.normalWS);
                // Wundtiefe: Höhe h = −Tiefe im Wundgrund, Rand leicht erhaben; Normale aus dem Oberflächengradienten
                float bed = smoothstep(0.35, 0.8, f);
                float rim = smoothstep(0.15, 0.35, f) * (1 - bed);
                float hgt = (_Depth * (-0.004 * bed + 0.0008 * rim));
                float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
                float3 r1 = cross(dpdy, nrm), r2 = cross(nrm, dpdx);
                float det = dot(dpdx, r1);
                float3 grad = (abs(det) > 1e-12) ? (ddx(hgt) * r1 + ddy(hgt) * r2) / det : 0;
                nrm = normalize(nrm - grad);
                // Verschattung im Wundgrund, Rand leicht gerötet/erhaben
                baseCol *= lerp(1, 0.45, bed * _Depth);
                baseCol = lerp(baseCol, baseCol * half3(1.25, 0.9, 0.9), rim * _Depth);

                // Wundgrund mit Gewebeschichten: Lederhaut-Rand (weißlich-rosa), Unterhautfett (gelb, gelappt, glänzend),
                // Muskel (dunkelrot, Fasern), Blut sammelt sich in Mulden. Stumpfe Gewalt: Gewebebrücken quer durch den
                // Wundspalt (Nerven, Gefäße, Bindegewebe bleiben stehen) und ein gequetschter, geschürfter Saum um die Wunde.
                if (_Layers > 0.001)
                {
                    float t = saturate((f - 0.32) / 0.68);                    // 0 Wundrand … 1 tiefster Punkt
                    float inside = smoothstep(0.30, 0.36, f);
                    float3 m = i.model * _NoiseScale;
                    half3 dermis = half3(0.86, 0.70, 0.64);
                    float lob = vnoise(m * 1.7);                               // Fettläppchen
                    half3 fat = lerp(half3(0.93, 0.78, 0.36), half3(0.80, 0.58, 0.22), smoothstep(0.35, 0.8, lob));
                    float fiber = 0.5 + 0.5 * sin(dot(i.model, float3(0.0, 1.0, 0.3)) * _NoiseScale * 6 + 3 * vnoise(m * 0.6));
                    half3 muscle = lerp(half3(0.42, 0.05, 0.06), half3(0.58, 0.12, 0.10), fiber);
                    half3 tissue = lerp(dermis, fat, smoothstep(0.06, 0.16, t));
                    tissue = lerp(tissue, muscle, smoothstep(0.42, 0.6, t));
                    // Blut in den Mulden des Wundgrunds (frisch glänzend), deckt einen Teil
                    float pool = smoothstep(0.45, 0.7, vnoise(m * 0.8) + 0.35 * t);
                    tissue = lerp(tissue, half3(0.30, 0.02, 0.03), pool * 0.85);
                    // Gewebebrücken: helle Stränge im Wundspalt
                    float ridge = 1 - abs(2 * vnoise(m * float3(0.6, 2.2, 0.6)) - 1);
                    float bridge = smoothstep(0.86, 0.95, ridge) * smoothstep(0.15, 0.35, t) * (1 - smoothstep(0.85, 1.0, t)) * _Bridges;
                    tissue = lerp(tissue, half3(0.82, 0.62, 0.58), bridge);
                    baseCol = lerp(baseCol, tissue, inside * _Layers);
                    // nass glänzend im Wundgrund
                    bed = max(bed, inside * 0.6);
                }
                if (_Margin > 0.001)
                {
                    // Saum außerhalb des Wundrands: blau-rot unterblutet, geschürft (rau, fleckig)
                    float ring = smoothstep(0.05, 0.22, f) * (1 - smoothstep(0.28, 0.36, f));
                    float grit = smoothstep(0.4, 0.75, vnoise(i.model * _NoiseScale * 3.1));
                    half3 bruise = lerp(half3(0.45, 0.16, 0.26), half3(0.60, 0.22, 0.20), grit);
                    baseCol = lerp(baseCol, bruise, ring * _Margin * 0.85);
                }

                // Prellung: frisch rot, mit der Zeit blau-violett (Desoxygenierung des ausgetretenen Bluts), zur Mitte zuerst
                baseCol = lerp(baseCol, _AgeColor.rgb * (0.8 + 0.4 * n), _Age * saturate(0.4 + falloff));

                // Trocknung: dunkler, bräunlich, matt
                baseCol = lerp(baseCol, _DryColor.rgb, _Dry * 0.8);
                half wet = _Wet * (1 - _Dry) * lerp(1, 1.2, bed);

                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 col = baseCol * SampleSH(nrm);
                // nasse Wunde und frisches Blut spiegeln die Umgebung (Reflexionsprobe), getrocknetes kaum
                float nvw = saturate(dot(nrm, v));
                half3 envw = GlossyEnvironmentReflection(reflect(-v, nrm), lerp(0.6, 0.08, wet), 1);
                col += envw * (0.02 + 0.98 * pow(1 - nvw, 5)) * saturate(wet * 1.4);
                col += ShadeWound(GetMainLight(TransformWorldToShadowCoord(i.positionWS)), nrm, v, baseCol, wet);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = nrm;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    col += ShadeWound(al, nrm, v, baseCol, wet);
                LIGHT_LOOP_END
                #endif
                return half4(col, a);
            }
            ENDHLSL
        }
    }
}
