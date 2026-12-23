// Schatten-, Tiefen- und Tiefen/Normalen-Pass für alle NotfallSIM-Shader. Vor dem Einbinden einen von NS_SHADOW, NS_DEPTH, NS_DEPTHNORMALS
// definieren; mit NS_CLIP zusätzlich „void NsClip(float3 uv0, float4 uv1)“ (verwirft durchsichtige Pixel, z. B. Haar).
#ifndef NOTFALLSIM_PASSES_INCLUDED
#define NOTFALLSIM_PASSES_INCLUDED
#if defined(NS_SHADOW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float3 _LightDirection, _LightPosition;
#endif
struct NsPassIn { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; };
struct NsPassOut { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 uv0 : TEXCOORD1; float4 uv1 : TEXCOORD2; };
NsPassOut nsPassVert(NsPassIn i)
{
    NsPassOut o; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.uv0 = i.uv0; o.uv1 = i.uv1;
    #if defined(NS_SHADOW)
        float3 p = TransformObjectToWorld(i.positionOS.xyz);
        #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
            float3 l = normalize(_LightPosition - p);
        #else
            float3 l = _LightDirection;
        #endif
        o.positionCS = TransformWorldToHClip(ApplyShadowBias(p, o.normalWS, l));
        #if UNITY_REVERSED_Z
            o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
        #else
            o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
        #endif
    #else
        o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
    #endif
    return o;
}
half4 nsPassFrag(NsPassOut i, bool front : SV_IsFrontFace) : SV_Target
{
    #if defined(NS_CLIP)
        NsClip(i.uv0, i.uv1);
    #endif
    #if defined(NS_DEPTHNORMALS)
        return half4(normalize(i.normalWS) * (front ? 1 : -1), 0);
    #else
        return 0;
    #endif
}
#endif
