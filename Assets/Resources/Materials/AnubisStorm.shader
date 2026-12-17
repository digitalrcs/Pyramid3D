Shader "Pyramid/AnubisStorm"
{
    Properties
    {
        _Eddies("Thermal eddies", 3D) = "white" {}
        _Size("Volume size", Vector) = (3.75,4.65,2.9,0)
        _Flow("Age, density, core, samples", Vector) = (0,0,0,14)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Smoke of the guardian"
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

            // The cloud starts as a floor-hugging inrush, closes over the
            // silhouette, then sheds torn, counter-rotating ribbons of smoke.
            float4 Mist(float3 samplePos, float t)
            {
                float3 p = samplePos * _Size.w;
                float y = p.y + .51;
                float pull = smoothstep(.0, .47, t);
                float part = smoothstep(.53, 1.18, t);
                float3 wind = Eddies(p * 5.2 + float3(.45, -2.6, .31)*t).xyz;
                float2 plane = p.xz + wind.xz*.089;
                float r = length(plane);
                float s, c;
                sincos(5.8*y + 4.1*r - 9.2*t + .64*wind.y, s, c);
                float2 ring = float2(c*plane.x-s*plane.y, s*plane.x+c*plane.y);
                float3 roll = float3(ring.x, y - t*.67, ring.y);
                float4 eddy = Eddies(roll * float3(4.6,3.3,4.6) + wind*.41);
                float4 fray = Eddies(roll * 12.3 + .72*eddy.xyz + wind.zxy);
                float4 dust = Eddies(p * 36.0 + 1.6*fray.xyz + float3(1.1,-6.0,1.0)*t);
                float billow = eddy.g + .68*fray.r + .46*wind.x + .31*dust.b;
                float low = 1 - smoothstep(-.03,.29,y+.055*fray.g);
                float top = .21 + .92*smoothstep(.01,.44,t) + .08*part;
                float height = smoothstep(-.015,.045,y) * (1-smoothstep(top-.21,top+.05,y-.19*billow));
                float width = .39 + .12*(1-pull) + .18*low + .077*wind.z + .065*fray.g;
                float body = 1-smoothstep(width-.14,width+.095,r);
                float spiral = .5 + .5*sin(14.2*ring.x + 8*ring.y + 3.4*billow + 1.9*dust.y);
                float banks = smoothstep(-.29,.44,billow + spiral*.33);
                float flank = smoothstep(.025 + .32*part,.23+.28*part,r+.107*billow);
                float solid = _Flow.z * (1-smoothstep(.20,.43,r));
                float density = height * _Flow.y * (3.8*solid + body *
                    (.12+1.96*banks+1.13*low) * lerp(1,flank,part));
                // Red light scatters along the smoky folds. Pockets of black
                // smoke absorb the torchlight without flattening the whole room.
                float fire = saturate(.24 + .90*spiral + .88*eddy.w + .50*fray.y + .23*dust.w);
                float seams = pow(fire,4) * (.10 + .93*smoothstep(-.29,.21,fray.g));
                float3 light = float3(.007,.002,.004) + float3(.19,.004,.009)*fire*fire
                             + float3(2.9,.023,.015)*seams*(.46 + .65*_Flow.z)
                             + float3(2.3,.18,.032)*seams*seams*saturate(dust.x+.21);
                return float4(light, density);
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
                int steps = (int)max(1, min(_Flow.w, 9 + ceil(length(path) * 5)));
                float ds = length(path) * _Size.w * 5.2 / steps;
                float3 delta = path / steps;
                float jitter = frac(52.982 * frac(dot(floor(i.positionCS.xy), float2(.06711, .00584))));
                float3 p = (origin + ray * enter) * _Size.xyz + delta * (.25 + .5 * jitter);
                float time = _Flow.x;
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
