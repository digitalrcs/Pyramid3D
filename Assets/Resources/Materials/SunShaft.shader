Shader "Pyramid/SunShaft"
{
    Properties
    {
        [NoScaleOffset] _Eddies("Flow noise", 3D) = "white" {}
        _Focus("Focus", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Shaft"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One One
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
            CBUFFER_START(UnityPerMaterial)
                float _Focus;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; };

            Varyings Vertex(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                o.local = vertex;
                return o;
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float3 origin = TransformWorldToObject(GetPrimaryCameraPosition());
                float3 d = i.local - origin;
                float3 inv = rcp(d + float3(1e-7, 1e-7, 1e-7));
                float3 t0 = (-.5 - origin) * inv;
                float3 t1 = ( .5 - origin) * inv;
                float3 entry = min(t0, t1);
                float enter = max(0, max(entry.x, max(entry.y, entry.z)));
                float eyeDepth = max(.001, -TransformWorldToView(TransformObjectToWorld(i.local)).z);
                float opaque = LinearEyeDepth(LoadCameraDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                float leave = min(1, opaque / eyeDepth);
                if (leave <= enter || eyeDepth > 48) discard;

                // Integrate a cone of suspended dust in metres. Opaque depth
                // clips the shaft at the ceiling, the mirror and the player.
                float ds = (leave - enter) / 14;
                float3 p = origin + d * (enter + ds * .5);
                float metres = length(TransformObjectToWorld(i.local) - GetPrimaryCameraPosition()) * ds;
                float t = _Time.y;
                float light = 0;
                [unroll] for (int k = 0; k < 14; ++k, p += d * ds)
                {
                    float h = saturate(p.z + .5);
                    float2 q = p.xy / (.075 + .42 * h);
                    float r2 = dot(q, q);
                    float mask = saturate(1 - r2);
                    float3 coord = float3(q * .68, h * .44) + float3(.008, -.012, .006) * t;
                    float4 grain = SAMPLE_TEXTURE3D_LOD(_Eddies, sampler_Eddies, coord, 0);
                    float threads = .32 + .82 * grain.y * grain.y + .51 * grain.w;
                    float motes = 6 * smoothstep(.78,.99,grain.z);
                    float energy = (threads + motes) * (.82 + .18 * sin(q.x * 15 + q.y * 8));
                    light += mask * mask * energy * metres / (.38 + h * 1.2);
                }
                light = min(light, 4) * _Focus * (1 - smoothstep(24, 42, eyeDepth));
                return float4(float3(10.8, 7.4, 3.08) * light * GetCurrentExposureMultiplier(), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
