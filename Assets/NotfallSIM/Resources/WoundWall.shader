// Wundwände eines echten Hautschnitts (SkinCut): Gewebeschichten nach der Tiefe unter der Haut.
// UV3.x = Gewebeart unter dem Fett aus dem Anatomiemodell (1 Muskel, 2 Septum/Faszie zwischen Muskeln, 3 Knochen, 4 Organ),
// UV3.yzw = Farbe der Struktur aus dem Modell (für Organe).
// UV0 = Modellposition (Rauschen ortsfest), UV1.x = Tiefe unter der Hautoberfläche, UV1.y = Dicke von Haut + Fett an dieser
// Stelle (beide in Modelleinheiten, aus dem Anatomiemodell). Schichten: Lederhaut 2,5 mm (hell, rosig), Unterhautfett
// (gelb, gelappt mit Septen), Faszie ~1 mm (weißlich, glänzend), Muskel (dunkelrot, quergestreift). Blutfilm überall, zum
// Wundgrund hin mehr (sammelt sich). Opak, beidseitig, URP, ohne Shader Graph.
Shader "NotfallSIM/WoundWall"
{
    Properties
    {
        _Blood ("Blutfilm", Range(0, 1)) = 0.35
        _Pool ("Blut im Wundgrund", Range(0, 1)) = 0.6
        _Wet ("Feuchtigkeit", Range(0, 1)) = 0.85
        _Dermis ("Dicke Lederhaut (Modelleinheiten)", Float) = 0.0025
        _Fascia ("Dicke Faszie (Modelleinheiten)", Float) = 0.001
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "WoundWall"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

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
                half _Blood;
                half _Pool;
                half _Wet;
                float _Dermis;
                float _Fascia;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 uv3 : TEXCOORD3; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1;
                float3 model : TEXCOORD2; float2 layer : TEXCOORD3; float4 tissue : TEXCOORD4;
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.model = i.uv0;
                o.layer = i.uv1;
                o.tissue = i.uv3;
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
            // Zellrauschen (Abstand zur nächsten Zellgrenze) für Fettläppchen
            float cells(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                float d1 = 8, d2 = 8;
                for (int z = -1; z <= 1; z++) for (int y = -1; y <= 1; y++) for (int k = -1; k <= 1; k++)
                {
                    float3 g = float3(k, y, z);
                    float3 o = float3(hash3(i + g), hash3(i + g + 17.3), hash3(i + g + 41.7));
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                return d2 - d1;
            }

            half3 Shade(Light l, float3 nrm, float3 v, half3 baseCol, half wet)
            {
                half ndl = saturate(dot(nrm, l.direction));
                half atten = l.distanceAttenuation * l.shadowAttenuation;
                float3 h = normalize(l.direction + v);
                half spec = pow(saturate(dot(nrm, h)), lerp(16, 220, wet)) * wet * 1.4;
                return (baseCol * ndl + spec) * l.color * atten;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float depth = max(0, i.layer.x);
                float sub = max(i.layer.y, _Dermis + 0.0005);
                float n1 = fbm(i.model * 900);
                // Schichtgrenzen leicht unregelmäßig
                float dz = depth + (n1 - 0.5) * 0.0012;

                half3 dermis = lerp(half3(0.86, 0.63, 0.58), half3(0.93, 0.80, 0.74), saturate(dz / _Dermis));
                float lob = cells(i.model * 260);                      // Fettläppchen ~4 mm
                half3 fat = lerp(half3(0.80, 0.55, 0.18), half3(0.97, 0.84, 0.40), smoothstep(0.02, 0.18, lob));
                fat = lerp(fat, half3(0.85, 0.45, 0.38), (1 - smoothstep(0.0, 0.05, lob)) * 0.5);   // Septen mit kleinen Gefäßen
                half3 fascia = half3(0.90, 0.88, 0.84);
                float stria = 0.5 + 0.5 * sin(i.model.y * 2600 + n1 * 6);  // Querstreifung (Faserbündel)
                half3 muscle = lerp(half3(0.36, 0.04, 0.04), half3(0.56, 0.10, 0.09), stria * 0.6 + n1 * 0.4);

                // unter dem Fett: Gewebe aus dem Modell (interpoliert zwischen Zeilen → weiche Übergänge)
                float kind = i.tissue.x;
                half wM = saturate(1 - abs(kind - 1)), wS = saturate(1 - abs(kind - 2)), wB = saturate(1 - abs(kind - 3)), wO = saturate(1 - abs(kind - 4));
                half3 bone = lerp(half3(0.80, 0.74, 0.60), half3(0.93, 0.89, 0.78), fbm(i.model * 1500));   // Kortikalis mit Periost
                half3 organ = lerp(half3(0.45, 0.12, 0.10), (half3)i.tissue.yzw, 0.6) * (0.85 + 0.3 * n1);
                half wSum = wM + wS + wB + wO;
                half3 deep = wSum > 0.01 ? (muscle * wM + fascia * wS + bone * wB + organ * wO) / wSum : muscle;

                half3 col = dermis;
                col = lerp(col, fat, smoothstep(_Dermis - 0.0004, _Dermis + 0.0004, dz));
                col = lerp(col, fascia, smoothstep(sub - 0.0004, sub, dz));
                col = lerp(col, deep, smoothstep(sub + _Fascia - 0.0003, sub + _Fascia + 0.0003, dz));

                // Blut: dünner Film überall, im Grund mehr; frisch hellrot, in Mulden dunkel
                float film = _Blood * (0.55 + 0.45 * fbm(i.model * 400 + 3.1));
                float pool = _Pool * smoothstep(0.35, 1.0, depth / max(sub + 0.004, 0.006));
                half3 blood = lerp(half3(0.55, 0.03, 0.03), half3(0.28, 0.01, 0.01), pool);
                col = lerp(col, blood, saturate(film * 0.6 + pool));

                float3 nrm = normalize(i.normalWS) * (front ? 1 : -1);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                half wet = _Wet * (1 - 0.5 * wB);   // Knochen matter
                half3 c = col * SampleSH(nrm);
                float nvw = saturate(dot(nrm, v));
                c += GlossyEnvironmentReflection(reflect(-v, nrm), 0.12, 1) * (0.02 + 0.98 * pow(1 - nvw, 5)) * wet;
                c += Shade(GetMainLight(TransformWorldToShadowCoord(i.positionWS)), nrm, v, col, wet);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = nrm;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light al = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    c += Shade(al, nrm, v, col, wet);
                LIGHT_LOOP_END
                #endif
                return half4(c, 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex v
            #pragma fragment f
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 v(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half f() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
