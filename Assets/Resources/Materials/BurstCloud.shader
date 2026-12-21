Shader "Pyramid/BurstCloud"
{
    Properties
    {
        _Eddies("Flow field", 3D) = "white" {}
        _Size("World dimensions", Vector) = (6,3,6,0)
        _Burst("Progress, elapsed, effect, phase", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-3" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Smoke and flame"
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
                float4 _Size, _Burst;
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


            // Incense rolls out in a low front. The leading edge lifts off
            // the stone, leaving a translucent green wake that thins in place.
            float4 Incense(float3 p)
            {
                float t = _Burst.x;
                float sec = _Burst.y;
                float2 v = p.xz;
                float r = length(v);
                float h = p.y;
                float front = .085 + .89 * (1 - exp2(-sec * 5.9));
                float4 roll = Eddies(p * float3(5.4, 3.6, 5.4) + float3(.55, -1.9, .28) * sec + _Burst.w);
                float4 curl = Eddies(p.zxy * float3(13, 13, 7) + .64 * roll.xyz +
                    float3(-v.yx * (3.1 * sec), -3.6 * sec));
                float4 fine = Eddies(p * float3(27, 15, 27) + curl.zxy + float3(.72, -4.5, .35) * sec);
                float cloud = 1.22 * roll.y + .76 * curl.x + .42 * fine.w;
                float radial = r + .17 * roll.z + .12 * curl.z;
                float crest = exp2(-37 * (radial - front + .11) * (radial - front + .11));
                float ceiling = .18 + .23 * crest + .24 * t + .39 * cloud + .40 * exp2(-r * r * 9 - sec * 3);
                float mask = (1 - smoothstep(front - .14, front + .06, radial)) * (1 - smoothstep(.84, 1, r))
                    * (1 - smoothstep(ceiling - .13, ceiling + .14, h)) * smoothstep(-.29,-.08,h);
                float density = mask * smoothstep(-.12, .45, cloud + .14 * crest) * (1 - smoothstep(.60, 1, t));
                float3 scatter = lerp(float3(.04, .49, .22), float3(1.75, 6.1, 1.65),
                    saturate(.08 + .94 * h + .98 * cloud + .14 * crest));
                return float4(scatter, density * 1.08);
            }

            // Burning liquid spreads in lobes, with curling, narrower flame
            // sheets above it. Hot cores cool into drifting soot at the top.
            float4 Burning(float3 p)
            {
                float t = _Burst.x;
                float sec = _Burst.y;
                float r = length(p.xz);
                float h = p.y;
                float front = .19 + .76 * (1 - exp2(-18 * t));
                float4 roll = Eddies(p * float3(5.4, 3.1, 5.4) + _Burst.w - float3(.7, 4.3, .3) * sec);
                float3 lift = p + float3(roll.x, roll.y, roll.z) * float3(.18, .06, .18) * (h + .55);
                float4 curl = Eddies(lift * float3(12, 5.5, 12) - float3(.33, 8.2, -.76) * sec);
                float4 lace = Eddies(lift * float3(29, 14, 29) + .65 * curl.yzw - float3(-.6, 15, .5) * sec);
                float edge = (1 - smoothstep(.78, 1, r)) * smoothstep(-.29, -.07, h) * (1 - smoothstep(.8, 1, h));
                float fuel = 1 - smoothstep(front - .23, front + .04, r + .18 * roll.w);
                float tongue = .82 * roll.z + .70 * curl.y + .39 * lace.w;
                float energy = .51 + tongue - h * (1.02 + r) - .39 * r - smoothstep(.22, .89, t) * 1.18;
                float flame = smoothstep(.005, .26, energy) * fuel * edge * (1 - smoothstep(.62, .88, t));
                float heat = saturate(energy * 1.31 + .08 - .25 * h);
                float3 colour = lerp(float3(1, .038, .003), float3(1, .40, .029), saturate(heat * 1.55));
                colour = lerp(colour, float3(1, .9, .48), smoothstep(.61, 1, heat));
                float smoke = saturate(.24 + .74 * roll.z + .38 * curl.y) * fuel * edge
                    * smoothstep(.05, .42, h) * (1 - smoothstep(.53 + .35 * t, 1, h)) * (1 - smoothstep(.4, 1, t));
                float ember = smoothstep(.4, .49, lace.y) * smoothstep(.28, .43, curl.x) * fuel * edge
                    * (1 - smoothstep(.42, .92, t));
                float density = flame * 5.8 + smoke * 2.6 + ember * 5;
                float3 emitted = colour * (9 + 39 * heat) * flame * 5.8 + float3(.3,.23,.21) * smoke * 2.6
                    + float3(48, 15, 1.2) * ember * 5;
                return float4(emitted / max(.001, density), density);
            }

            float4 Dust(float3 p)
            {
                float t = _Burst.x;
                float extent = .12 + .78 * (1 - exp2(-8 * t));
                p.y = (p.y - .35 - .11 * t) * 1.78;
                float4 roll = Eddies(p * 3.7 + _Burst.w - float3(0,1.3,0)*t);
                float4 grain = Eddies(p * 9 + roll.xyz + _Burst.w);
                float r = length(p + .18*roll.xyz) + .11*grain.x;
                float edge = 1 - smoothstep(extent*.36,extent,r);
                float density = edge * saturate(.58 + .72*roll.x + .46*grain.y)
                    * (1-smoothstep(.05,1,t));
                float3 light = lerp(float3(.48,.29,.15),float3(2.3,1.61,.91),
                                    saturate(.26 + roll.w + grain.z*.31 + p.y*.5));
                return float4(light, density * 4.8);
            }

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
                if (leave <= enter) discard;

                float len = length(ray * _Size.xyz) * (leave - enter);
                int steps = eye > 12 ? 12 : 22;
                float ds = len / steps;
                float3 delta = ray * ((leave - enter) / steps);
                float noise = frac(52.982 * frac(dot(floor(i.positionCS.xy), float2(.06711, .00584))));
                float3 p = origin + ray * enter + delta * (.22 + .56 * noise);
                float3 colour = 0;
                float transmission = 1;
                [loop] for (int n = 0; n < steps; n++, p += delta)
                {
                    float3 local = float3(p.x * 2, p.y * 1.3 + .35, p.z * 2);
                    float4 volume;
                    [branch] if (_Burst.z > 1.5) volume = Dust(local);
                    else volume = _Burst.z > .5 ? Incense(local) : Burning(local);
                    float alpha = 1 - exp2(-volume.w * ds * 1.443);
                    colour += transmission * alpha * volume.rgb;
                    transmission *= 1 - alpha;
                    if (transmission < .015) break;
                }
                return float4(colour * GetCurrentExposureMultiplier(), 1 - transmission);
            }
            ENDHLSL
        }
    }
}
