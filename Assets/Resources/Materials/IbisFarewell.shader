Shader "Pyramid/IbisFarewell"
{
    Properties { _Return("Feet and time", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            Name "Sunlit feathers"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ColorMask RGB
            Cull Back
            ZWrite On
            ZTest LEqual
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Return;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                float3 toEye : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
            };

            Varyings Vertex(float3 pos : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(pos);
                o.positionCS = TransformWorldToHClip(world);
                o.p = GetAbsolutePositionWS(world) - _Return.xyz;
                o.toEye = GetPrimaryCameraPosition() - world;
                o.normalWS = TransformObjectToWorldNormal(normal);
                return o;
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float t = _Return.w;
                float3 p = i.p;
                float rim = 1 - saturate(dot(normalize(i.toEye), normalize(i.normalWS)));
                float curl = sin(20 * p.z + t * 5 + sin(20 * p.y - t * 11));
                float wave = .047 * curl + .038 * cos(22 * p.x + 7 * t + 1.6 * curl);
                float3 grain = frac(floor(p * 116) * float3(.1031,.11369,.13787));
                grain += dot(grain, grain.yzx + 19.19);
                float fleck = frac((grain.x + grain.y) * grain.z);
                float edge = p.y + wave + .13 * fleck + .18 - 2.04 * t;
                float opacity = smoothstep(-.08, .21, edge) * (1 - smoothstep(.77, 1, t));
                clip(opacity - .02);
                float sparkle = (1 - smoothstep(.05, .33, edge)) * (1 + 3.8 * step(.78, fleck));
                float sun = smoothstep(0, .24, t) * (.45 + rim * rim * 1.6);
                float3 colour = float3(1,.82,.53) * (.58 + rim * 1.6 + sun);
                colour += float3(1,.52,.08) * (4 * sun + 8 * sparkle);
                return float4(colour * GetCurrentExposureMultiplier(), opacity);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
