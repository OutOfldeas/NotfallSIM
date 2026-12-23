// Schlüsselwörter der URP-Beleuchtung für alle NotfallSIM-Shader (eingebunden mit #include_with_pragmas).
// Ohne _ADDITIONAL_LIGHT_SHADOWS wirft die OP-Leuchte keine Schatten in Wunden, ohne _SCREEN_SPACE_OCCLUSION schwebt der Körper,
// ohne die drei _REFLECTION_PROBE-Schlüsselwörter spiegelt in Forward+ nicht der Raum, sondern eine leere Probe.
#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
#pragma multi_compile _ _ADDITIONAL_LIGHTS
#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
#pragma multi_compile_fragment _ _SHADOWS_SOFT
#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
#pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
#pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
#pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
#pragma multi_compile _ _CLUSTER_LIGHT_LOOP
