Shader "Pyramid/GrottoWater"
{
    Properties
    {
        _Eddies("Flow field", 3D) = "white" {}
        _Relief("Painted stone", 2D) = "white" {}
        _Pool("Dimensions, air height", Vector) = (8,3.6,6,5.4)
        _BowlLight("Left and right torch strength", Vector) = (0,0,0,0)
        _Light("Light position, crystal", Vector) = (0,3.4,-1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Clear water"
            Tags { "LightMode"="ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            ZTest Always
            Cull Front
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE3D(_Eddies);
            SAMPLER(sampler_Eddies);
            TEXTURE2D(_Relief);
            SAMPLER(sampler_Relief);
            CBUFFER_START(UnityPerMaterial)
                float4 _Pool, _Light, _BowlLight;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; };
            Varyings Vertex(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                o.local = vertex;
                return o;
            }

            float3 Flow(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_Eddies, sampler_Eddies, p / 32, 0).xyz - .5;
            }

            // Sample the moving lenses at the submerged stone, keeping the
            // light attached to the architecture when the viewer moves.
            float Caustics(float3 p, float t)
            {
                float2 uv = p.xz + p.y * float2(.68, .51);
                float3 drift = Flow(float3(uv * 2.6, t * .48));
                float3 focus = Flow(float3(uv * 5.8 + drift.xy * 2, t * .75) + 8);
                float ridge = min(abs(focus.x + .6 * drift.z), abs(focus.y - .5 * drift.x));
                return (1 - smoothstep(.008, .057, ridge)) * (.56 + focus.z);
            }

            float3 Reflection(float2 p, float3 v, float t, out float amount)
            {
                // Two crossing capillary fields and a slower swell break a
                // reflection into glints without displacing the swim surface.
                float3 swell = Flow(float3(p * float2(2.2, 3.5) + float2(.36, -.44) * t, t * .42));
                float3 ripples = Flow(float3(p * float2(9.7, 14.2) + 1.5 * swell.xy - float2(.6, -.76) * t, t * .84));
                float2 slope = swell.xy * .24 + ripples.xy * .105;
                slope += .016 * sin(float2(dot(p, float2(5, 8)), dot(p, float2(-6, 13))) - float2(1.8, 2.4) * t);
                float3 n = normalize(float3(slope.x, 1, slope.y));
                float3 r = reflect(-v, n);
                float grazing = 1 - saturate(abs(dot(n, v)));
                amount = .105 + .80 * pow(grazing, 3.3);
                // Looking up through water, total internal reflection begins
                // outside the cone that transmits the air chamber overhead.
                if (v.y < 0) amount = .045 + .59 * smoothstep(.25, .42, grazing);

                // Project the bounced ray into this enclosure. A distant
                // sample of the carved walls is softer than the stone itself.
                float2 edge = (_Pool.xz * .5 - sign(r.xz) * p) / max(abs(r.xz), .0001);
                float wall = min(edge.x, edge.y);
                float height = v.y < 0 ? _Pool.y : _Pool.w;
                float ceiling = height / max(abs(r.y), .001);
                float3 hit = float3(p.x, 0, p.y) + r * min(wall, ceiling);
                float2 uv = float2((edge.x < edge.y ? hit.z : hit.x) * .25, hit.y * .13 + .44);
                float3 stone = SAMPLE_TEXTURE2D_LOD(_Relief, sampler_Relief, uv, 2.5).rgb;
                float3 room = lerp(float3(.09, .22, .26), stone * float3(11.6, 10.8, 8.4),
                    smoothstep(-.4, .4, ceiling - wall));
                if (v.y < 0) room = float3(.09, .48, .57) * (.86 + swell.z);

                float3 lightDir = normalize(_Light.xyz - float3(p.x, 0, p.y));
                float alignment = saturate(dot(r, lightDir));
                float3 light = lerp(float3(.56, .82, 1), float3(.37, .96, 1), _Light.w);
                float broad = pow(alignment, 18);
                float glint = pow(alignment, 280);
                // The reflected wall lamps sit above the far pool edge. A
                // narrow core and broad lobe break into streaks on the ripples.
                float3 toBowl = float3(2.36, 1.82, _Pool.z * .5 - .72) - float3(p.x, 0, p.y);
                float right = saturate(dot(r, normalize(toBowl)));
                toBowl.x -= 4.72;
                float left = saturate(dot(r, normalize(toBowl)));
                float fire = _BowlLight.x * (pow(left, 56) * 1.85 + pow(left, 860) * 51)
                           + _BowlLight.y * (pow(right, 56) * 1.85 + pow(right, 860) * 51);
                float3 shine = light * (broad * 1.35 + glint * 10.6) + float3(1, .44, .11) * fire;
                return room * amount + shine * step(0, v.y);
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                // A single depth lookup bounds the optical path through the
                // box. Occluded pools never shade the room in front of them.
                float3 origin = TransformWorldToObject(GetPrimaryCameraPosition());
                float3 ray = i.local - origin;
                float3 inv = rcp(ray + 1e-7);
                float3 nearSide = min((-.5 - origin) * inv, (.5 - origin) * inv);
                float enter = max(0, max(nearSide.x, max(nearSide.y, nearSide.z)));
                float eye = max(.001, -TransformWorldToView(TransformObjectToWorld(i.local)).z);
                float opaque = LinearEyeDepth(LoadCameraDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                float stop = opaque / eye;
                float leave = min(1, stop);
                if (leave <= enter) discard;

                float t = _Time.y;
                float3 direction = ray * _Pool.xyz;
                float metres = length(direction);
                float thickness = metres * (leave - enter);
                float3 end = (origin + ray * leave - float3(0, .5, 0)) * _Pool.xyz;
                float transmission = exp2(-.19 * thickness);
                float3 colour = float3(.08, 1.72, 2.12) * (1 - transmission);
                bool tunnel = _Pool.w <= 0;
                // Shade submerged opaque geometry, never the empty boundary
                // between a pool and the swimming tunnel.
                if ((stop - 1) * metres < .026)
                {
                    float spill = tunnel && _Pool.z > 5 ? .76 * smoothstep(.6, 4.8, abs(end.z)) : 1;
                    colour += float3(.35, 1.38, 1.42) * Caustics(end, t) * spill *
                        transmission * smoothstep(.012, .23, thickness);
                }
                if (!tunnel)
                {
                    float3 v = -direction / max(.001, metres);
                    float3 surface = (origin + ray * (v.y > 0 ? enter : leave)) * _Pool.xyz;
                    if (surface.y > .5 * _Pool.y - .001)
                    {
                        float amount;
                        float3 reflected = Reflection(surface.xz, v, t, amount);
                        colour = colour * (1 - amount) + reflected * (v.y < 0 ? transmission : 1);
                        transmission *= 1 - amount;
                    }
                }
                return float4(colour * GetCurrentExposureMultiplier(), 1 - transmission);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
