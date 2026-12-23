// Blut als Flüssigkeit (URP): Schichtdicke in Millimetern statt Farbe. Dünne Filme lassen den Untergrund rot durchscheinen,
// Rinnsale und Lachen wölben sich am Rand (Benetzung) und spiegeln den Raum; beim Trocknen wird Blut braun und stumpf.
// Optik: nsBlood (Kubelka–Munk mit gemessenem Hämoglobin). Zwei Werkstoffe je Netz (BloodLook.cs), Reihenfolge über die Queue:
//   _Phase 0: Untergrund × Durchlass (Blend DstColor Zero)   _Phase 1: + Rückstreuung und Glanz (Blend One One)
// _Mode: 0 Schmierfilm auf der Haut  UV1 = (Abfall 1..0, –, –, –)
//        1 Rinnsal                   UV1 = (quer 0..1, längs 0..1, –, –), _Size = (Breite, Länge) in m, _Reveal = Front
//        2 Lache                     UV1 = (1 − r/R, –, –, –), _Size.x = Radius in m
//        3 Tropfspuren               UV1 = (x, y in Fleckradien, Dicke mm, Zufall), UV2 = (Radius m, Zacken, –)
//        4 Blutspiegel in der Wunde  UV1 = (Dicke m, Abstand zum Rand m, –, –)
Shader "NotfallSIM/Blood"
{
    Properties
    {
        _Mode ("Art", Float) = 0
        _Phase ("Durchlass / Rückstreuung", Float) = 0
        [HideInInspector] _SrcBlend ("Quelle", Float) = 2
        [HideInInspector] _DstBlend ("Ziel", Float) = 0
        _So2 ("Sättigung", Range(0, 1)) = 0.8
        _Amount ("Ausdehnung", Range(0, 1)) = 1
        _Film ("Filmdicke (mm)", Float) = 0.05
        _Size ("Maße (m)", Vector) = (0.004, 0.2, 0, 0)
        _Reveal ("Front des Rinnsals", Range(0, 1.2)) = 1.2
        _Dry ("Eingetrocknet", Range(0, 1)) = 0
        _Clot ("Geronnen", Range(0, 1)) = 0
        _Flow ("Fließrichtung (Ruhelage)", Vector) = (0, 0, -1, 0)
        _Seed ("Zufall", Float) = 0
        _Fill ("Füllung", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Blood"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include_with_pragmas "NsPragmas.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Size, _Flow;
                float _Mode, _Phase, _SrcBlend, _DstBlend, _So2, _Amount, _Film, _Reveal, _Dry, _Clot, _Seed, _Fill;
            CBUFFER_END
            #include "NsLib.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 rest : TEXCOORD0; float4 u : TEXCOORD1; float4 w : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 rest : TEXCOORD2; float4 u : TEXCOORD3; float4 w : TEXCOORD4; };
            Varyings vert (Attributes i)
            {
                Varyings o; VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS; o.positionWS = p.positionWS; o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.rest = i.rest; o.u = i.u; o.w = i.w;
                return o;
            }

            // Randprofil einer benetzenden Flüssigkeit: x = Abstand vom Rand in Wölbungslängen → 0..1
            float Men(float x) { x = saturate(x); return sqrt(max(0, x * (2 - x))); }

            half4 frag (Varyings i) : SV_Target
            {
                float3 p = i.rest + _Seed * 0.137, ng = normalize(i.normalWS); NsFrame f = nsFrame(i.positionWS, ng, i.rest);
                float mm = 0, cov = 0, bulge = 0;             // Dicke (mm), Deckung (Kantenglättung), Höhe für die Wölbung (m)
                float rough = 0.07, flat = 0; float mode = _Mode;
                if (mode < 0.5)
                {
                    // Schmierfilm: Bahnen in Fließrichtung, zum Rand ausfransend; einzelne kleine Tropfen; Haut scheint durch
                    float3 d = normalize(_Flow.xyz + 1e-5), q = p - d * dot(p, d) * 0.90; float edge = saturate(i.u.x * 5);
                    float n1 = nsFbm(q * 150), n2 = nsNoise(p * 420 + 7), n3 = nsNoise(p * 1500 + 3), fine = nsLod(f, 0.0009);
                    float v = i.u.x * 1.15 + ((n1 - 0.5) * 1.15 + (n2 - 0.5) * 0.30 + (n3 - 0.5) * 0.16 * fine) * edge, thr = 1.05 - 0.55 * _Amount;
                    float aa = max(fwidth(v), 0.004), e = saturate((v - thr) / 0.45); cov = smoothstep(thr - aa, thr + aa, v);
                    float thick = nsFbm(q * 210 + 3); thick = smoothstep(0.30, 0.80, thick);
                    mm = _Film * (0.10 + 0.55 * e * (0.35 + 0.65 * thick) + 1.1 * thick * smoothstep(0.35, 1.0, e) + 0.30 * exp(-Sq((v - thr) / 0.035)) * (0.3 + _Dry));
                    mm *= lerp(1, 0.55 + 0.9 * n3, 0.6 * fine * saturate(1 - mm / 0.06));                              // dünner Film sitzt in den Hautfurchen
                    bulge = mm * 0.0005; rough = lerp(0.46, 0.17, saturate(mm / 0.13)); flat = 0.25;
                    if (cov < 0.5)
                    {
                        float3 cg, tc; float3 c = nsCells(p * 165, cg, tc); float rr = 0.05 + 0.22 * Sq(frac(c.z * 7.7)), e2 = rr * (0.92 + 0.16 * nsNoise(p * 2600)) - c.x, on = step(0.74, c.z) * step(0.10, i.u.x);
                        aa = max(fwidth(e2), 0.01); float cd = on * smoothstep(0, aa * 1.5, e2);
                        if (cd > cov) { float pr = Men(e2 / rr); cov = cd; mm = 0.32 * pr * (0.5 + rr * 2); bulge = mm * 0.0008; rough = 0.09; flat = 0; }
                    }
                }
                else if (mode < 1.5)
                {
                    // Rinnsal: Wölbung aus dem Netz; vorn ein Tropfen, dahinter bleibt beim Trocknen ein dünner Faden
                    float x = 2 * i.u.x - 1, hw = max(_Size.x, 1e-4) * 0.5, L = max(_Size.y, 1e-3), s = i.u.y * L, front = (_Reveal - i.u.y) * L;
                    float head = exp(-Sq((front - 0.003) / 0.004)), wdt = 0.90 + 0.10 * nsNoise(p * 700) - 0.10 * nsNoise(p * 260 + 4) + 0.06 * head; wdt *= Men(front / 0.004) * lerp(0.35, 1, Men(s / 0.007));
                    float e = wdt - abs(x), aa = max(fwidth(x), 0.01); cov = smoothstep(0, aa * 1.5, e) * step(0, front);
                    float pr = saturate(1 - Sq(x / max(wdt, 0.05))), h = min(hw * 0.42, 0.0007) * (0.75 + 0.5 * nsNoise(float3(s * 60, _Seed, 9)) + 0.5 * head);
                    mm = h * pr * 1000 * lerp(1, 0.35, _Dry) + 0.03; bulge = h * 0.25 * nsNoise(float3(s * 180, x * 1.5, _Seed)) * lerp(1, 0.25, _Dry);
                }
                else if (mode < 2.5)
                {
                    // Lache: unregelmäßiger Umriss (wächst mit), am Rand gewölbt, innen spiegelglatt; einzelne Spritzer daneben
                    float R = max(_Size.x, 1e-3); float2 q = i.rest.xz * 20; float r = 1 - i.u.x;                       // q = Einheitsscheibe
                    float a = 0.55 * nsNoise(float3(q * 1.7, _Seed)) + 0.27 * nsNoise(float3(q * 4.1, _Seed + 3)) + 0.18 * nsNoise(float3(q * 9.5, _Seed + 5));
                    float d = (lerp(0.52, 0.94, a) - r) * R, aa = max(fwidth(d), 1e-5); cov = smoothstep(0, aa * 1.5, d);
                    float pr = Men(d / 0.0050); mm = _Film * pr; bulge = _Film * 0.001 * pr;
                    if (cov < 0.001)
                    {
                        float3 cg, tc, sp = float3(i.positionWS.xz * 75, _Seed); float3 c = nsCells(sp, cg, tc); float rr = 0.05 + 0.16 * frac(c.z * 7.7);
                        float e = rr - length(tc.xy), on = step(0.80, c.z) * step(d, -0.002) * step(r, 0.96); aa = max(fwidth(e), 0.01); cov = on * smoothstep(0, aa, e); pr = Men(e / rr); mm = 0.55 * pr; bulge = 0.0004 * pr;
                    }
                    // Gerinnung: Gallerte mit Fältchen, am Rand tritt Serum aus
                    float cl = _Clot * saturate(d / 0.006); bulge += cl * 0.00022 * nsNoise(i.positionWS * 330) + cl * 0.0005 * nsNoise(i.positionWS * 95);
                    mm *= lerp(1, 0.25, _Clot * exp(-max(d, 0) / 0.004)); rough = lerp(0.05, 0.16, cl);
                }
                else if (mode < 3.5)
                {
                    // Tropfspur: Umriss mit Zacken (Aufprall), Rand satter; frisch gewölbt
                    float R = max(i.w.x, 1e-4), N = i.w.y, sd = i.u.w * 57; float2 q = i.u.xy; float r = length(q), a = atan2(q.y, q.x);
                    float sp = pow(abs(cos(a * N * 0.5 + 2.5 * nsNoise(float3(cos(a) * 2, sin(a) * 2, sd)))), 14) * step(5, N);
                    float rim = 1 + 0.10 * (nsNoise(float3(q / max(r, 1e-3) * 2.2, sd)) - 0.5) + sp * 0.34 * nsNoise(float3(cos(a) * 9, sin(a) * 9, sd));
                    float e = rim - r, aa = max(fwidth(r), 0.01); cov = smoothstep(0, aa * 1.5, e); float pr = Men(e * R / max(0.35 * R, 0.0006));
                    mm = i.u.z * lerp(pr, 0.45 + 1.3 * exp(-Sq((e - 0.10) / 0.09)), saturate(_Dry * 1.3)); bulge = i.u.z * 0.001 * pr * (1 - 0.8 * _Dry);
                }
                else
                {
                    // Blutspiegel in der Wunde: eben, am Rand hochgezogen
                    float e = i.u.y, lv = i.u.x - (1 - _Fill) * i.w.x, aa = max(fwidth(e), 1e-5); cov = smoothstep(0, aa, e) * smoothstep(0, 0.0004, lv); mm = max(lv, 0) * 1000;
                    bulge = 0.0007 * exp(-max(e, 0) / 0.0013) + 0.00012 * nsNoise(p * 160); rough = 0.045 + 0.10 * _Clot;
                }
                clip(cov - 0.002);
                // Trocknen: Risse und matte Oberfläche
                float crk = 0; if (_Dry > 0.6 && mm > 0.2) { float3 cg, tc; float3 c = nsCells(p * 520, cg, tc); crk = smoothstep(0.10, 0.02, c.y - c.x) * saturate(_Dry * 2.5 - 1.5) * saturate((mm - 0.2) / 0.2) * nsLod(f, 0.0019); }
                mm *= 1 - 0.7 * crk; rough = lerp(rough, 0.52, saturate(_Dry * 1.2));
                float3 R, T2; nsBlood(mm, _So2, _Dry, R, T2);
                if (_Phase < 0.5) return half4(lerp(1, T2 * 0.95, cov), 1);
                float3 n = normalize(lerp(ng - nsGradH(f, bulge), ng, flat * 0.5));
                NsSurface s = nsSurface(R, n); s.rough = rough; s.f0 = lerp(0.025, 0.012, _Dry); s.nd = normalize(lerp(n, ng, 0.6)); s.sss = float3(0.05, 0.005, 0.005);
                s.occ = 1 - 0.55 * _Dry; s.albedo *= lerp(1, float3(1.9, 1.2, 0.9), _Dry);          // eingetrocknet: rissige, porige Kruste verdeckt den Glanz, bleibt dunkelbraunrot
                return half4(nsShade(s, i.positionWS, i.positionCS) * cov, 1);
            }
            ENDHLSL
        }
    }
}
