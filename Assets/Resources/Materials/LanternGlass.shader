// Thin, clear blown glass. Composite once, after the volume flame, without
// touching camera depth or sampling the screen behind the lantern.
Shader "Pyramid/LanternGlass"
{
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent+2" "RenderType"="Transparent" }
        Pass
        {
            Name "Lantern glass"
            Tags { "LightMode"="ForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 toEye : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(float3 vertex : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(vertex);
                o.toEye = GetPrimaryCameraPosition() - TransformObjectToWorld(vertex);
                o.normalWS = TransformObjectToWorldNormal(normal);
                return o;
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float3 n = normalize(i.normalWS);
                float3 v = normalize(i.toEye);
                float grazing = 1 - saturate(dot(n, v));
                float rim = grazing * grazing * grazing;
                // A soft sky reflection rolls over the curved shoulders. Keep
                // the centre clear and limit the highlight even in deep shade.
                float3 r = reflect(-v, n);
                float sky = pow(saturate(dot(r, float3(-.61, .54, .58))), 19);
                float3 tint = lerp(float3(.095, .143, .128), float3(.42, .54, .59), saturate(sky + rim));
                return float4(tint * min(GetCurrentExposureMultiplier(), 1.0), .024 + .31*rim + .135*sky);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
