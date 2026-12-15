// A single additive draw. Opaque depth separates the near and far sides of
// the light around the explorer. UV.z selects shafts, bands, seal or dust.
Shader "Pyramid/AscensionBeam"
{
    Properties
    {
        _Ascent("Seconds, energy, motion, shaft height", Vector) = (0,0,1,5.6)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+4" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Solar ascent"
            Tags { "LightMode"="ForwardOnly" }
            Blend One One
            ColorMask RGB
            Cull Off
            ZTest LEqual
            ZWrite Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Ascent;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float weight : TEXCOORD1;
            };

            static const float3 Gold = float3(1.0, .565, .14);
            static const float3 Nile = float3(.063, .70, .87);

            Varyings Vertex(float3 pos : POSITION, float4 uv : TEXCOORD0)
            {
                Varyings o;
                float clock = _Ascent.x * _Ascent.z;
                o.weight = 1;
                if (uv.z > 3.5)
                {
                    // Small tangential quads with independent, staggered births.
                    float seed = uv.w;
                    float age = frac(pos.y + clock * (.43 + .31 * seed));
                    o.weight = smoothstep(0, .105, age) * (1 - smoothstep(.66, 1, age));
                    float2 tangent = normalize(float2(pos.z, -pos.x));
                    pos.xz += tangent * (.17 * sin(12 * seed + age * 4) + uv.x * (.012 + .024 * seed));
                    pos.y = .04 + age * _Ascent.w + uv.y * (.038 + .12 * seed * seed * _Ascent.z);
                }
                else if (uv.z > 1.5 && uv.z < 2.5)
                {
                    // Two collars of light peel off the floor engraving.
                    float rise = max(0, _Ascent.x - .20 * uv.w);
                    pos.y += _Ascent.z * rise * (.57 + .22 * rise) * (1 + uv.w * .26);
                }
                o.positionCS = TransformObjectToHClip(pos);
                o.uv = uv;
                return o;
            }

            float3 Shafts(float2 uv, float layer, float clock)
            {
                float t = uv.x * (2 * PI) + 2.67 * layer;
                float h = uv.y;
                float phase = t + .047 * clock * (1 - 2 * layer) + .014 * sin(t * 3 + h * 5 - clock * 2);
                float falloff = (1 - smoothstep(.60, 1, h)) * smoothstep(0, .035, h);
                float tide = .5 + .5 * sin(phase * 7 + h * 3.3 - clock * 2);
                float flutes = .5 + .5 * sin(13 * phase + 2.1 * sin(5 * phase));
                float edge = pow(saturate(flutes), 8);
                float gold = .5 + .5 * sin(phase * 17 + 1.5 * sin(phase * 4) - clock * .42);
                float thread = pow(saturate(gold), 96);
                float fine = pow(saturate(.5 + .5 * sin(phase * 59 + sin(phase * 7))), 12);
                float3 rays = Nile * (.14 + flutes * .77 + edge * 3.7 + fine * 2);
                rays += Gold * (thread * 11 + gold * gold * .38);
                return rays * falloff * (.19 + .81 * tide) * lerp(1, .61, layer);
            }

            // An ankh engraved between two dividers. Distances are relative
            // to the height of the band, so strokes filter smoothly at range.
            float Inscription(float2 p)
            {
                float stem = max(abs(p.x), abs(p.y + .15) - .163);
                float crossbar = max(abs(p.x) - .166, abs(p.y - .015));
                float loopDist = abs(length((p - float2(0, .163)) * float2(1.23, 1)) - .14);
                float divider = max(abs(abs(p.x) - .38), abs(p.y) - .145);
                float distanceToStroke = min(min(stem, crossbar), min(loopDist, divider));
                float aa = clamp(fwidth(p.y), .005, .06);
                return 1 - smoothstep(.021 - aa, .021 + aa, distanceToStroke);
            }

            float3 Collar(float2 uv, float layer, float clock)
            {
                float2 p = float2(frac(20 * uv.x + clock * (1.21 - layer * 2.06)) - .5, uv.y - .5);
                float bevel = abs(abs(p.y) - .409);
                float rims = 1 - smoothstep(.012, .037, bevel);
                float halo = 1 - smoothstep(.01, .09, bevel);
                return (Gold * (14 * Inscription(p) + 12 * rims + 4 * halo)
                    + Nile * 1.2 * (1 - smoothstep(.31, .49, abs(p.y)))) * (1 - .29 * layer);
            }

            float3 Seal(float2 uv, float clock)
            {
                float radius = uv.y;
                float t = uv.x * (2 * PI) + clock * .17;
                float petals = .5 + .5 * cos(t * 12);
                float d = min(abs(radius - .68), min(abs(radius - .92), abs(radius - .98)));
                float outline = 1 - smoothstep(.004, .015, d);
                float lotus = 1 - smoothstep(.003, .02, abs(radius - .33 - .30 * petals));
                float sun = (1 - smoothstep(.17, .54, abs(radius - .76))) * (1 - smoothstep(.94, 1, radius));
                float spokes = (1 - smoothstep(.09, .12, abs(radius - .8))) * pow(saturate(.5 + .5 * sin(t * 72)), 6);
                return Gold * (15 * outline + 10 * lotus) + Nile * (9 * spokes + 2.4 * sun);
            }

            float4 Fragment(Varyings i) : SV_Target
            {
                float clock = _Ascent.x * _Ascent.z;
                float3 radiance;
                [branch] if (i.uv.z > 3.5)
                {
                    float2 p = i.uv.xy;
                    float d = dot(p, p);
                    float glow = 4 * saturate(1 - d) + 33 * exp2(-d * 21);
                    radiance = lerp(Gold, Nile, step(.72, i.uv.w)) * glow;
                }
                else if (i.uv.z > 2.5) radiance = Seal(i.uv.xy, clock);
                else if (i.uv.z > 1.5) radiance = Collar(i.uv.xy, i.uv.w, clock);
                else radiance = Shafts(i.uv.xy, i.uv.w, clock);
                return float4(radiance * (_Ascent.y * i.weight * GetCurrentExposureMultiplier()), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
