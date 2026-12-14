// Local-space radiance and transmittance through a moving plume. The back
// of the box is only a rasterization bound. Opaque depth clips the integral
// at the bowl, lamp, hand or wall, including when a camera enters the volume.
Shader "Pyramid/Firelight"
{
    Properties
    {
        [NoScaleOffset] _Eddies("Flow noise", 3D) = "white" {}
        _Flow("Phase, turbulence, speed, radiance", Vector) = (0,1,1,36)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Fire"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One OneMinusSrcAlpha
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
                float4 _Flow;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; };

            Varyings Vertex(float3 vertex : POSITION)
            {
                Varyings o;
                o.positionCS = _Flow.w <= 0 ? float4(2, 2, 2, 1) : TransformObjectToHClip(vertex);
                o.local = vertex;
                return o;
            }

            float4 FlowNoise(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_Eddies, sampler_Eddies, p * (1.0/32.0), 0) - .5;
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float3 origin = TransformWorldToObject(GetPrimaryCameraPosition());
                float3 d = i.local - origin;
                float distanceOS = max(length(d), .0001);
                float3 inv = rcp(d + float3(1e-7, 1e-7, 1e-7));
                float3 t0 = (-.5 - origin) * inv;
                float3 t1 = ( .5 - origin) * inv;
                float3 entry = min(t0, t1);
                float enter = max(0, max(entry.x, max(entry.y, entry.z)));
                float eyeDepth = max(.001, -TransformWorldToView(TransformObjectToWorld(i.local)).z);
                float opaque = LinearEyeDepth(LoadCameraDepth(uint2(i.positionCS.xy)), _ZBufferParams);
                float leave = min(1, opaque / eyeDepth);
                if (leave <= enter || eyeDepth > 48) discard;

                // Different spatial frequencies travel upward at slightly
                // different speeds. Large rolls bend and split the hot core.
                int steps = eyeDepth > 10 ? 9 : (eyeDepth > 3 || _Flow.y < .4 ? 16 : 22);
                float ds = (leave - enter) / steps;
                float3 delta = ds * d;
                float3 p = origin + d * (enter + .5 * ds);
                float time = _Time.y * _Flow.z;
                float chaos = _Flow.y;
                float lamp = saturate(1.25 - chaos * 1.6);
                float3 phase = _Flow.x * float3(.97, 1.7, 2.1);
                float3 energy = 0;
                float opacity = 0;
                [loop] for (int k = 0; k < steps; ++k, p += delta)
                {
                    float h = saturate(p.y + .5);
                    float3 q = float3(p.x, h, p.z);
                    float4 bend = FlowNoise(q * float3(3.2, 4.6, 3.2) + phase - float3(.33, 3.76, -.26) * time);
                    float2 lateral = p.xz + bend.xy * ((.042 + .51 * h) * chaos + .067 * h);
                    float3 advect = float3(lateral.x, h, lateral.y) * float3(10.4, 5.3, 10.4);
                    float4 n = FlowNoise(advect + phase - float3(.15, 5.1, -.22) * time);
                    float4 detail = FlowNoise(advect * 2.67 + bend.zww * 2.9 + phase - float3(.27, 11.8, .48) * time);
                    float cloud = (n.x + .56 * detail.y + .62 * bend.z) * chaos;
                    float edge = 1 - smoothstep(.407,.499, length(p.xz));
                    float height = h - bend.w * .105;
                    float width = lerp(.323, .225, lamp) * (1 - height * 1.18);
                    width *= lerp(1, smoothstep(-.1,.22,h), lamp * .83);
                    // Pockets of oil burn separately across a broad bowl.
                    // Fold the plume around three hot spots. Lamp wicks
                    // retain a single quiet core at the centre.
                    float2 a = lateral + (.075 + .123*h) * n.yz * chaos;
                    float2 b = float2(abs(a.x), a.y);
                    float side = length(b - float2(.17 - .095*h, .075));
                    float front = length(a + float2(.02, .147 - .063*h));
                    float fingers = min(side, front) + .135 + .056 * h;
                    float r = lerp(min(fingers, length(a) + .038), length(a), lamp);
                    float heat = (width - r) * 7.5 + cloud * (1.55 + h * .61);
                    float body = smoothstep(-.01, .42, heat) * edge * smoothstep(0,.043,h) * (1 - smoothstep(.69,1,h));
                    float t = saturate(heat * .68 + .055 - .28 * h);
                    float3 colour = lerp(float3(.36,.017,.001), float3(1,.21,.011), smoothstep(.0,.5,t));
                    colour = lerp(colour, float3(1.45,.87,.265), smoothstep(.4,1,t));
                    float root = lamp * (1 - smoothstep(.08,.24,h));
                    colour = lerp(colour, float3(.094,.27,.89), root);
                    float ember = smoothstep(.433,.497,detail.w) * smoothstep(.3,.45,n.y) * smoothstep(.4,.62,h);
                    ember *= edge * (1 - lamp) * (1 - smoothstep(.78,1,h));
                    // Smooth exponential extinction keeps the apparent density
                    // stable when the far LOD uses fewer integration steps.
                    float absorb = 1 - exp2(-body * ds * distanceOS * 8.7);
                    energy += (1 - opacity) * (absorb * colour + ember * float3(1,.26,.035));
                    opacity += (1 - opacity) * absorb;
                }
                float fade = 1 - smoothstep(26,48,eyeDepth);
                return float4(energy * _Flow.w * GetCurrentExposureMultiplier(), opacity * .92) * fade;
            }
            ENDHLSL
        }
    }
    Fallback Off
}
