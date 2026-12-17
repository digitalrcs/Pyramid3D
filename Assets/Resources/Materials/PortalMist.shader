Shader "Pyramid/PortalMist"
{
    Properties
    {
        _Eddies("Thermal eddies", 3D) = "white" {}
        _Size("Volume size", Vector) = (3.75,4.65,2.9,0)
        _Flow("Time, glow, passage, samples", Vector) = (0,0,0,14)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Swirling blue mist"
            Tags { "LightMode"="ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            Cull Front
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE3D(_Eddies);
            SAMPLER(sampler_Eddies);
            CBUFFER_START(UnityPerMaterial)
                float4 _Size, _Flow;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; };
            Varyings Vertex(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                o.local = vertex;
                return o;
            }

            float4 Eddies(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_Eddies, sampler_Eddies, p / 32.0, 0) - .5;
            }

            // Local +Z faces the stairs. Eddies gather at the jambs and
            // spiral into the opening, stretching into filaments in the throat.
            float4 Mist(float3 p, float time)
            {
                float2 v = p.xy * float2(.70, .53);
                // Turbulence in the room moves through the faster rotating
                // current. Its extra axis of motion breaks up concentric bands.
                float3 air = p * float3(1.75, 1.6, .72) + time * float3(.14, -.27, .19);
                float4 gust = Eddies(air);
                float2 bent = v + .16 * gust.xy;
                float r = length(bent);
                float s, c;
                sincos(3.35 * r + .63 * time + .28 * p.z + .17 * gust.z, s, c);
                float2 twist = float2(c * bent.x - s * bent.y, s * bent.x + c * bent.y);
                float3 path = float3(twist, .53 * p.z + .29 * time);
                float4 roll = Eddies(path * float3(1.55, 1.55, 1.38));
                float4 curl = Eddies((path + .36 * roll.xyz) * float3(5.6, 5.6, 2.6));
                // Fine lace rides over the surface of each roll instead of
                // following exactly the same spiral all the way through it.
                float3 folds = air + .42 * gust.zwx + .21 * roll.xyz;
                float4 wisp = Eddies(folds * float3(4.2, 4.8, 1.33) + .81 * curl.zyx);
                float4 lace = Eddies(folds.yzx * float3(12.8, 2.26, 11.7) + 1.13 * wisp.zxy);
                float knots = roll.z + .68 * curl.x + .49 * gust.w + .54 * wisp.y + .31 * lace.y;
                float crest = smoothstep(-.30, .44, knots);

                // The dense rear bank obscures the back wall. A few lighter
                // tendrils curl out over the lowest stones on the landing.
                float edge = max(abs(v.x), abs(v.y));
                float spill = 1 - smoothstep(-1.85, -1.25, p.y + .28 * gust.z + .15 * curl.w);
                float reach = .21 + .48 * crest + .52 * spill + .26 * gust.x + .2 * _Flow.z;
                float edgeNoise = .21 * gust.w + .16 * wisp.x + .12 * lace.z;
                float cover = 1 - smoothstep(.76, 1.19, edge + edgeNoise);
                float depth = 1 - smoothstep(-.85, .13, p.z);
                float bank = (1 - smoothstep(.89, 1.22, edge)) * depth * 2.7;
                float front = 1 - smoothstep(reach - .35, reach + .12, p.z);
                float skirt = smoothstep(.26, .96, p.z) * (spill + .62 * smoothstep(.54, 1, edge));
                float strand = smoothstep(.04, .52, wisp.z + .57 * lace.x + .38 * curl.x);
                float veil = cover * (.1 + 3.45 * crest * crest) * front + skirt * strand * 2.1;
                float bounds = (1 - smoothstep(1.09, 1.22, edge)) * (1 - smoothstep(1.12, 1.44, abs(p.z)));
                float density = bounds * (veil + bank);

                // Blue scattered light originates inside the cloud. Its
                // shifting source lights the folds, leaving the edges dark.
                float heart = exp2(-3.8 * dot(bent + .25 * roll.xy, bent + .25 * roll.xy) - 1.6 * p.z * p.z);
                float halo = exp2(-2.25 * r * r);
                float scatter = saturate(.42 + .96 * wisp.y + .69 * lace.y + .76 * gust.w);
                float3 lit = float3(.023, .16, .58)
                    + float3(.12, 1.26, 3.42) * (.14 + halo) * (.23 + crest)
                    + float3(1.35, 3.8, 4.8) * heart * (.24 + .69 * crest + .84 * scatter)
                    + float3(1.28, 2.89, 3.66) * crest * crest * halo * scatter
                    + float3(.65, 1.76, 2.75) * skirt * strand;
                return float4(lit * (_Flow.y + .23 * _Flow.z), density * _Flow.y);
            }

            // Integrate along the view ray up to opaque stone or a character.
            // Back faces supply the exit point, including from inside the mist.
            float4 Fragment(Varyings i) : SV_TARGET
            {
                float3 origin = TransformWorldToObject(GetPrimaryCameraPosition());
                float3 ray = i.local - origin;
                float3 inv = rcp(ray + 1e-7);
                float3 nearSide = min((-.5 - origin) * inv, (.5 - origin) * inv);
                float enter = max(0, max(nearSide.x, max(nearSide.y, nearSide.z)));
                float eye = max(.001, -TransformWorldToView(TransformObjectToWorld(i.local)).z);
                float opaque = LinearEyeDepth(LoadCameraDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                float leave = min(1, opaque / eye);
                if (leave <= enter || _Flow.y <= 0) discard;

                float3 path = ray * _Size.xyz * (leave - enter);
                int steps = (int)max(1, min(_Flow.w, 6 + ceil(length(path) * 6)));
                float ds = length(path) / steps;
                float3 delta = path / steps;
                float jitter = frac(52.982 * frac(dot(floor(i.positionCS.xy), float2(.06711, .00584))));
                float3 p = (origin + ray * enter) * _Size.xyz + delta * (.25 + .5 * jitter);
                float time = _Flow.x + _Flow.z * .85;
                float3 colour = 0;
                float transmission = 1;
                [loop] for (int n = 0; n < steps; n++, p += delta)
                {
                    float4 cloud = Mist(p, time);
                    float opacity = 1 - exp2(-cloud.w * ds * 1.443);
                    colour += transmission * opacity * cloud.rgb;
                    transmission *= 1 - opacity;
                    if (transmission < .015) break;
                }
                return float4(colour * GetCurrentExposureMultiplier(), 1 - transmission);
            }
            ENDHLSL
        }
    }
}
