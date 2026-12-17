Shader "Pyramid/RoyalSpirit"
{
    Properties
    {
        _Motion("Time, opacity, hit, sister", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Daughters of the Nile"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Back
            // Resolve the near hand in front of the collar and keep the
            // far braids behind the face while the figure is translucent.
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Motion;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 toEye : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 local : TEXCOORD2;
                float4 paint : COLOR;
            };

            Varyings Vertex(float3 p : POSITION, float3 normal : NORMAL, float4 paint : COLOR, float2 weights : TEXCOORD0)
            {
                Varyings o;
                float t = _Motion.x;
                float hem = saturate(1 - p.y / .96);
                float reach = weights.x;
                float phase = t * 1.85 + sign(p.x) * 1.36;
                p.y += .028 * sin(t * 1.72) + .040 * reach * sin(phase);
                p.z += reach * (.035 * cos(phase) - _Motion.z * .088);
                p.x += reach * .025 * sin(phase * .73);
                p.z -= _Motion.z * .11 * smoothstep(.84, 1.82, p.y);
                // The suspended pleats trail behind a slowly turning body.
                float s, c;
                sincos(.085 * sin(t * 1.1) + .56 * hem * sin(t * 1.65 + p.y * 4), s, c);
                p.xz = float2(c * p.x + s * p.z, c * p.z - s * p.x);
                normal.xz = float2(c * normal.x + s * normal.z, c * normal.z - s * normal.x);
                p.x += .028 * sin(t * 1.26 + .9 * p.y) + .115 * hem * sin(t * 1.76 + p.y * 7.3);
                p.z += .065 * hem * sin(4.7 * p.x - t * 2.3 + p.y * 6.4);
                o.positionCS = TransformObjectToHClip(p);
                o.toEye = GetPrimaryCameraPosition() - TransformObjectToWorld(p);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.local = p;
                o.paint = paint;
                return o;
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float3 v = normalize(i.toEye);
                float3 n = normalize(i.normalWS);
                float3 p = i.local;
                float t = _Motion.x;
                float category = i.paint.a;
                float gold = step(.20, category) * (1 - step(.45, category));
                float eyes = step(.55, category) * (1 - step(.8, category));
                float vapour = step(.9, category);
                float3 hue = lerp(float3(.11, .96, .92), float3(.21, .77, 1), saturate(_Motion.w));
                float facing = saturate(dot(v, n));
                float rim = (1 - facing) * (1 - facing);
                float3 key = normalize(float3(-.49, .66, .55));
                float lit = saturate(.45 + dot(key, n) * .55);
                float sheen = pow(saturate(dot(n, normalize(v + key))), 26);
                float pulse = .92 + .08 * sin(t * 2 - p.y * 4.2);
                float3 dye = i.paint.rgb * i.paint.rgb;
                float3 colour = dye * (1.32 + 5.2 * lit) + hue * (.27 + .46 * lit);
                colour += hue * (4.3 * rim + .40 * sheen) * pulse;
                colour = lerp(colour, float3(1, .58, .14) * (.94 + 4.9 * lit + 7.2 * sheen)
                    + .83 * rim * hue, gold);
                colour = lerp(colour, float3(6.5, 10.0, 10.5) + hue * 6.8 * pulse, eyes);

                // Folds unravel into narrow irregular ribbons of cold light.
                float billow = sin(12 * p.z + t * 1.7 - 9 * p.y);
                float curl = sin(27 * p.x + 2.4 * billow + 5 * p.y - t * 2.1);
                float wisp = sin(53 * p.z + 19 * p.y - t * 2.9 + 2.6 * curl);
                float h = p.y + .10 * curl + .076 * wisp;
                float skirt = 1 - smoothstep(.26, .86, p.y);
                colour = lerp(colour, hue * (2.48 + 1.1 * curl + .46 * wisp + 1.4 * rim), max(vapour, skirt));
                float alpha = (.67 + .21 * rim + .10 * gold + .30 * eyes) * smoothstep(-.08, .65, h);
                alpha *= 1 - vapour * .35;
                alpha *= saturate(_Motion.y);
                clip(alpha - .008);
                colour = lerp(colour, float3(6.5, 8, 9), _Motion.z * .8);
                return float4(colour * GetCurrentExposureMultiplier(), alpha);
            }
            ENDHLSL
        }
    }
}
