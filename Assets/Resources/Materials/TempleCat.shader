Shader "Pyramid/TempleCat"
{
    Properties
    {
        [NoScaleOffset] _Poses("Cat motion", 2D) = "black" {}
        _Frames("Idle, stride, gait, flight", Vector) = (0,0,0,0)
        _Look("Time, opacity, coat, glance", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Companions of Bastet"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            TEXTURE2D(_Poses);
            CBUFFER_START(UnityPerMaterial)
                float4 _Frames, _Look;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 toEye : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 local : TEXCOORD2;
                float4 dye : COLOR;
            };

            // Three rows of XYZ, then three rows of normals per sampled pose.
            float3 Pose(int2 uv, float phase, int start, int count)
            {
                float frame = frac(phase) * count;
                int a = (int)floor(frame);
                int b = a + 1 < count ? a + 1 : 0;
                return lerp(LOAD_TEXTURE2D(_Poses, uv + int2(0, 6 * (start + a))).xyz,
                            LOAD_TEXTURE2D(_Poses, uv + int2(0, 6 * (start + b))).xyz, frac(frame));
            }

            float3 Motion(int2 uv)
            {
                float3 idle = Pose(uv, _Frames.x, 0, 24);
                float3 walk = Pose(uv, _Frames.y, 24, 24);
                float3 run = Pose(uv, _Frames.y, 48, 14);
                return lerp(idle, lerp(walk, run, _Frames.w), _Frames.z);
            }

            Varyings Vertex(float3 vertex : POSITION, float2 texel : TEXCOORD0, float4 dye : COLOR)
            {
                Varyings o;
                int2 slot = (int2)round(texel);
                float3 p = Motion(slot);
                float3 n = Motion(slot + int2(0, 3));
                // Use bind-space weights so idle motion never slides the skin
                // across the neck. The ears, eyes and muzzle turn as one.
                float neck = smoothstep(.055, .177, vertex.z) * smoothstep(.155, .286, vertex.y);
                float sn, cs;
                sincos(_Look.w * neck, sn, cs);
                float2x2 yaw = float2x2(cs,sn,-sn,cs);
                float2 hinge = float2(0,.118);
                p.xz = mul(yaw,p.xz - hinge) + hinge;
                n.xz = mul(yaw,n.xz);
                o.positionCS = TransformObjectToHClip(p);
                o.toEye = GetPrimaryCameraPosition() - TransformObjectToWorld(p);
                o.normalWS = TransformObjectToWorldNormal(normalize(n));
                o.local = p;
                o.dye = dye;
                return o;
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.toEye);
                float3 p = i.local;
                float t = _Look.x;
                float glint = pow(1 - saturate(dot(n, v)), 2);
                float facing = saturate(.38 + .62 * dot(n, normalize(float3(-.38,.86,.29))));
                float eyes = step(.5, i.dye.a);
                float coat = _Look.z < .5 ? i.dye.r : _Look.z < 1.5 ? i.dye.g : i.dye.b;
                float3 mist = _Look.z < .5 ? float3(.25,.85,1) :
                              _Look.z < 1.5 ? float3(.48,.64,1) : float3(.27,1,.76);
                float pulse = .94 + .06 * cos(t * 2 + p.z * 13);
                float markings = smoothstep(.22, .86, coat);
                float3 glow = mist * ((1.65 + 6.35 * markings) * (.46 + .83 * facing) + glint * 10.8) * pulse;
                glow += float3(1.85,1.67,1.48) * facing * markings;
                // The metallic eye shine catches the light through the last
                // curl of the body, then dies away a fraction of a second later.
                float wave = .046 * sin(p.z * 29 + t * 2) + .015 * cos(p.x * 42 - t * 4);
                float wisp = smoothstep(-.06, .19, p.y + wave);
                float alpha = (.45 + .21 * markings + .18 * glint) * (.38 + .62 * wisp);
                alpha *= smoothstep(.07, .94, _Look.y - .18 + p.y * .61 + wave);
                float blink = smoothstep(.012,.05, abs(frac(t * .22) - .5));
                float3 shine = _Look.z < 1.5 ? float3(76,55,6) : float3(22,84,54);
                glow = lerp(glow, shine * pulse, eyes * blink);
                alpha = lerp(alpha, smoothstep(.01,.32,_Look.y), eyes);
                clip(alpha - .005);
                return float4(glow * GetCurrentExposureMultiplier(), alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
