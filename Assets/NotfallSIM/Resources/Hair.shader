// Kurzes Haar aus Schalen über der Kopfhaut (URP): je Schale stehen nur die Haare, die so weit reichen. UV0 = Ruhelage der
// Haarwurzel, UV1 = (Höhe 0..1, Dichte, Haarlänge m, Schalennummer). Netz aus HairBuilder.cs. Blut verklebt das Haar (_Blood).
Shader "NotfallSIM/Hair"
{
    Properties
    {
        _HairColor ("Haar", Color) = (0.17, 0.12, 0.085, 1)
        _Strands ("Haarbüschel je Meter", Float) = 1150
        _Wet ("Nass (Schweiß)", Range(0, 1)) = 0
        _BloodA ("Blutverklebt: Ort, Radius", Vector) = (0, 0, 0, 0)
        _BloodB ("Blutverklebt: Ort, Radius", Vector) = (0, 0, 0, 0)
        _BloodDry ("Blut angetrocknet", Range(0, 1)) = 0.4
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _HairColor; float4 _BloodA, _BloodB; float _Strands; half _Wet, _BloodDry;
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
            #include "NsHair.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float3 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 tanWS : TEXCOORD2; float3 uv0 : TEXCOORD3; float4 uv1 : TEXCOORD4; };
            Varyings vert (Attributes i)
            {
                Varyings o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.tanWS = TransformObjectToWorldDir(i.tangentOS.xyz, false); o.uv0 = i.uv0; o.uv1 = i.uv1;
                return o;
            }
            // Zwei verschobene Glanzstreifen quer zum Haar (Kajiya-Kay/Marschner: heller an der Oberfläche, farbig durch das Haar)
            float3 HairLight(Light l, float3 t, float3 n, float3 v, float3 col, float sh, float _Wet)
            {
                float3 h = normalize(l.direction + v); float s1 = dot(normalize(t + n * 0.10), h), s2 = dot(normalize(t - n * 0.16), h);
                float tl = dot(t, l.direction), dif = lerp(sqrt(saturate(1 - tl * tl)), saturate(dot(n, l.direction) * 0.75 + 0.25), 0.7);
                float sp = pow(saturate(1 - s1 * s1), lerp(45, 90, _Wet) * 0.5) * lerp(0.10, 0.30, _Wet), sp2 = pow(saturate(1 - s2 * s2), 9);
                return (col * dif * 0.9 + (sp + sp2 * col * 0.7) * saturate(dot(n, l.direction) * 2 + 0.3)) * l.color * l.distanceAttenuation * l.shadowAttenuation * sh;
            }
            half4 frag (Varyings i) : SV_Target
            {
                float id = nsHairClip(i.uv0, i.uv1); float3 n = normalize(i.normalWS), v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 t = normalize(i.tanWS + (nsHash(int3(floor(i.uv0 * _Strands * 0.33))) - 0.5) * 0.35 * (1 - 0.8 * nsHairFar(i.uv0)));
                float3 col = _HairColor.rgb * (0.55 + 0.9 * id); float deep = lerp(0.22, 1, smoothstep(0.0, 0.85, i.uv1.x));          // zwischen den Haaren dunkel
                // Blut verklebt das Haar zu glänzenden Strähnen
                float wet = _Wet, bl = -1; if (_BloodA.w > 0) bl = 1 - distance(i.uv0, _BloodA.xyz) / _BloodA.w; if (_BloodB.w > 0) bl = max(bl, 1 - distance(i.uv0, _BloodB.xyz) / _BloodB.w);
                bl = smoothstep(0.0, 0.28, bl + (nsFbm(i.uv0 * 110) - 0.5) * 0.7);
                if (bl > 0.001) { float3 R, T2; nsBlood(0.10 + 0.25 * nsNoise(i.uv0 * 300), 0.6, _BloodDry, R, T2); col = lerp(col, R * (0.8 + 0.5 * id) + col * T2, bl); wet = max(wet, bl * (1 - 0.7 * _BloodDry)); }
                float2 uv = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float ao = GetScreenSpaceAmbientOcclusion(uv).indirectAmbientOcclusion;
                #else
                    float ao = 1;
                #endif
                float3 c = col * SampleSH(n) * deep * ao;
                c += HairLight(GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1)), t, n, v, col, deep, wet);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0; inputData.positionWS = i.positionWS; inputData.normalWS = n; inputData.normalizedScreenSpaceUV = uv;
                uint nsCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(nsCount)
                    c += HairLight(GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1)), t, n, v, col, deep, wet);
                LIGHT_LOOP_END
                #endif
                return half4(c, 1);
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
            #include "NsLib0.hlsl"
            #include "NsHair.hlsl"
            void NsClip(float3 uv0, float4 uv1) { nsHairClip(uv0, uv1); }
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
            #include "NsLib0.hlsl"
            #include "NsHair.hlsl"
            void NsClip(float3 uv0, float4 uv1) { nsHairClip(uv0, uv1); }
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
            #include "NsLib0.hlsl"
            #include "NsHair.hlsl"
            void NsClip(float3 uv0, float4 uv1) { nsHairClip(uv0, uv1); }
            #include "NsPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
