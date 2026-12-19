Shader "Pyramid/CisternMist"
{
    Properties
    {
        _Eddies("Flow field", 3D) = "white" {}
        _Coverage("Floor plan", 2D) = "black" {}
        _Outflow("Recent ceiling outflow", 2D) = "white" {}
        _Map("Map origin and inverse size", Vector) = (0,0,1,1)
        _Basin("Water centre, radius, height", Vector) = (0,0,0,0)
        _Outlet("Ceiling outlet, height, falling", Vector) = (0,0,0,0)
        _Size("Box size", Vector) = (12,1,12,0)
        _Centre("Box centre", Vector) = (0,.5,0,0)
        _VentsA("Near springs", Vector) = (0,0,0,0)
        _VentsB("Far springs", Vector) = (0,0,0,0)
        _Explorer("Feet, lantern, movement", Vector) = (0,0,0,0)
        _Current("Wake, clock, samples", Vector) = (0,0,0,20)
        _Flow("Bank, impact, flow history offset and scale", Vector) = (1,1,0,0)
        _Natron("Perimeter mask and lowest floor", Vector) = (0,0,0,0)
        _Mist("Density, skylight, lamp, springs", Vector) = (1.16, 3.38, 4.1, 3.65)
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-8" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Low mist"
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
            TEXTURE2D(_Coverage);
            SAMPLER(sampler_Coverage);
            TEXTURE2D(_Outflow);
            SAMPLER(sampler_Outflow);
            CBUFFER_START(UnityPerMaterial)
                float4 _Map, _Size, _Centre, _VentsA, _VentsB, _Basin;
                float4 _Outlet, _Explorer, _Current;
                float4 _Mist, _Flow, _Natron;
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

            float Dist2(float2 a) { return dot(a, a); }
            float2 NearestVent(float2 p, float4 pair)
            {
                float2 a = p - pair.xy, b = p - pair.zw;
                return Dist2(a) < Dist2(b) ? a : b;
            }

            // Follow the cold air from the grille to the floor. The flow
            // accelerates, entrains warmer air, then fans out on impact.
            float4 Falling(float3 p, float time)
            {
                float2 xz = p.xz - _Outlet.xy;
                float drop = max(0, _Outlet.z - p.y);
                float spread = 1 - exp2(-.65 * drop);
                float skirt = 1 - smoothstep(.15, 1.28, p.y);
                float radius = .31 + .27 * spread + .75 * skirt * skirt;
                float r = length(xz);
                float travel = 1.6 * (sqrt(.56 + drop) - .748) + skirt * r * .72;
                float3 flow = float3(xz, travel - time);
                float4 roll = Eddies(flow * float3(1.6, 1.6, 2.8) + float3(.14, -.18, 0) * time);
                float4 curl = Eddies((flow + .22 * roll.xyz) * float3(4.1, 4.1, 6.5));
                float4 lace = Eddies((flow.yzx + .12 * curl.zxy) * float3(9.4, 13.6, 9.4));
                float2 drift = spread * float2(.16 * sin(1.8 * travel - .82 * time), .1 * sin(3 * travel + time));
                float2 bent = xz + drift + (.075 + .69 * spread) * roll.xy + .27 * spread * curl.xy;
                float distance = length(bent) / radius;
                float billow = roll.z + .81 * curl.w + .6 * lace.y;
                float edge = 1 - smoothstep(.3, 1.36, distance - .65 * billow);
                float density = edge * max(.07, .8 + 2.5 * billow + .85 * curl.x) * (1.96 - .77 * spread)
                    * (1 - smoothstep(1.27, 1.69, r)) * smoothstep(.04, .53, p.y);
                // Evaluate the outlet as it was when this parcel left the grille.
                float u = _Flow.z + travel * _Flow.w;
                density *= SAMPLE_TEXTURE2D_LOD(_Outflow, sampler_Outflow, float2(u, .5), 0).r;
                float lamp = _Explorer.z / (1 + .46 * Dist2(p.xz - _Explorer.xy) + .45 * p.y * p.y);
                float3 cold = float3(1.48, 2.08, 2.62) * (.91 + .52 * billow + .28 * distance);
                float3 warm = float3(1, .76, .47) * (lamp * _Mist.z + 1.2 * exp2(-2 * drop));
                return float4(cold + warm, density);
            }

            // Integrate optical depth through the bank up to the nearest opaque
            // surface. The player can look straight down or walk inside the box.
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
                int steps = (int)min(_Current.w, 8 + ceil(len * 3));
                float ds = len / steps;
                float3 delta = (ray * _Size.xyz) * ((leave - enter) / steps);
                float jitter = frac(52.982 * frac(dot(floor(i.positionCS.xy), float2(.06711, .00584))));
                float3 p = _Centre.xyz + (origin + ray * enter) * _Size.xyz + delta * (.25 + .5 * jitter);
                float t = _Current.z;
                float3 colour = 0;
                float transmission = 1;
                // Permanent bands of incense. Sample in world metres, so the
                // same eddies drift around a bend and up the next stair.
                if (_Natron.x > .5)
                {
                    [loop] for (int j = 0; j < steps; j++, p += delta)
                    {
                        float2 uv = (p.xz - _Map.xy) * _Map.zw;
                        float2 mask = SAMPLE_TEXTURE2D_LOD(_Coverage, sampler_Coverage, uv, 0).rg;
                        if (mask.r < .03) continue;
                        float h = p.y - _Natron.y - mask.g / max(.03, mask.r);
                        if (h < -.06 || h > .82) continue;
                        float3 q = float3(p.x, h * 2.6, p.z);
                        float4 eddy = Eddies(q * 1.65 + float3(.12, -.34, .08) * t);
                        float4 lace = Eddies(q.zxy * float3(3.8, 3.8, 2.4) + .94 * eddy.zwy - float3(.31, .11, .49) * t);
                        float billow = eddy.w * .85 + lace.x * .52 + eddy.y * .43;
                        float height = .13 + .29 * mask.r + .40 * billow;
                        float weight = mask.r * smoothstep(-.42, .29, billow + .18) * _Current.x;
                        weight *= (1 - smoothstep(height - .16, height + .17, h)) * smoothstep(-.06, .055, h);
                        float alpha = 1 - exp2(-weight * ds * 2.35);
                        float3 glow = lerp(float3(.045, .58, .18), float3(.97, 4.5, 1.38),
                            saturate(.28 + billow + .72 * h));
                        colour += transmission * alpha * glow;
                        transmission *= 1 - alpha;
                        if (transmission < .025) break;
                    }
                    return float4(colour * GetCurrentExposureMultiplier(), 1 - transmission);
                }
                if (_Outlet.w > .5)
                {
                    [loop] for (int k = 0; k < steps; k++, p += delta)
                    {
                        float4 cloud = Falling(p, t);
                        float alpha = 1 - exp2(-cloud.w * ds * 1.443);
                        colour += transmission * alpha * cloud.rgb;
                        transmission *= 1 - alpha;
                    }
                    return float4(colour * GetCurrentExposureMultiplier(), 1 - transmission);
                }
                [loop] for (int n = 0; n < steps; n++, p += delta)
                {
                    float2 uv = (p.xz - _Map.xy) * _Map.zw;
                    float extent = SAMPLE_TEXTURE2D_LOD(_Coverage, sampler_Coverage, uv, 0).r;
                    // Thin out well before the outer edge of the integration volume.
                    float cameraFalloff = 1 - smoothstep(.30, .965, Dist2((p.xz - _Centre.xz) * (2 / _Size.x)));
                    extent *= cameraFalloff;
                    if (extent <= 0) continue;

                    // Slow, broad currents carry smaller billows. Stretch the
                    // curls horizontally as they settle under the warmer air.
                    float2 a = NearestVent(p.xz, _VentsA);
                    float2 b = NearestVent(p.xz, _VentsB);
                    float2 v = Dist2(a) < Dist2(b) ? a : b;
                    float dist = _Basin.z > 0 ? length(v) : 10;
                    float3 q = p + float3(-.121, .009, .05) * t;
                    float4 roll = Eddies(q * float3(.68, 2.35, .68));
                    float3 bend = p + roll.xyz * float3(.38, .095, .38);
                    float4 curl = Eddies(bend.zxy * float3(1.8, 1.8, 5.6) + float3(.041, -.26, -.19) * t);
                    // Unroll a stream along its path up through the bore, out
                    // over the lip of a billow, then down into the colder pool.
                    float cascade = saturate((dist - .12) * 2.25);
                    float3 stream = float3(bend.xz, p.y * (1 - 2 * cascade) + dist);
                    float4 wisp = Eddies((stream + .11 * curl.yzx) * float3(4.4, 4.4, 6.5) - float3(.19, -.095, 1.64) * t);
                    float drift = .62 * roll.w + .48 * curl.x + .33 * wisp.z;
                    float ceiling = (.49 + .47 * drift + .17 * roll.y) * (.47 + .53 * extent);
                    ceiling *= lerp(.55, 1, _Flow.x);
                    // Let the layer settle into wisps as coverage runs out so a
                    // threshold never looks like a vertical slice of fog.
                    ceiling *= lerp(.14, 1, smoothstep(.02, .53, extent + .15 * roll.w));
                    float layer = 1 - smoothstep(ceiling - .19, ceiling + .13, p.y);

                    // Narrow, rising cores spread and cool near the top of the bank.
                    float2 jet = v + p.y * (.35 * wisp.xy + .51 * curl.yz - float2(.12, -.03));
                    float radius = .125 + p.y * .51;
                    float rise = exp2(-1.5 * Dist2(jet) / (radius * radius)) * (1 - smoothstep(.24, .71, p.y));
                    float lip = (.55 - .32 * cascade) + .18 * curl.y + .17 * wisp.x;
                    float fall = exp2(-3.4 * dist * dist - 47 * (p.y - lip) * (p.y - lip));
                    float plume = _Basin.z > 0 ? (rise * (1.65 - p.y) + fall * .65) * saturate(.77 + 1.25 * wisp.w + .7 * curl.y) : 0;

                    // Cold air spills over the moulding in shifting strands.
                    // The flow is thin over the open water, deepest outside the rim.
                    float2 pool = p.xz - _Basin.xy;
                    float r = length(pool);
                    float bank = 0;
                    if (_Basin.z > 0 && r < _Basin.z + 1)
                    {
                        float drop = max(0, _Basin.w + .12 - p.y);
                        float4 folds = Eddies(float3(pool * 4 + curl.xy * .64, (r + drop) * 5 - 1.9 * t));
                        float rim = r - _Basin.z - .42 * drop - .086 * curl.z - .115 * folds.z;
                        float crest = p.y - _Basin.w - .105 - .12 * folds.y;
                        float rollOver = exp2(-2.7 * rim * rim - 52 * crest * crest);
                        float veil = exp2(-28 * rim * rim) * smoothstep(.06, .48, p.y)
                            * (1 - smoothstep(_Basin.w, _Basin.w + .195, p.y));
                        bank = (rollOver + veil * 1.35) * saturate(.61 + 1.18 * folds.x + .75 * roll.x)
                            * (1 - smoothstep(_Basin.z + .53, _Basin.z + 1, r));
                    }
                    if (_Outlet.z > 0)
                    {
                        float radiusOut = length(p.xz - _Outlet.xy);
                        float4 front = Eddies(float3((p.xz - _Outlet.xy) * 2 + curl.xy * .4, radiusOut * 4 - t * 3.6));
                        float crest = p.y - .51 - front.y * .22 - curl.w * .12;
                        bank += exp2(-.72 * radiusOut * radiusOut - 30 * crest * crest) * saturate(.65 + 1.4 * front.x);
                    }
                    float2 offset = p.xz - _Explorer.xy;
                    // Moving legs draw a pair of low, ragged curls behind them.
                    // Let the disturbed air settle while the explorer stands still.
                    float2 back = _Current.xy;
                    float2 side = float2(back.y, -back.x) * rsqrt(.01 + Dist2(back));
                    float2 wake = offset - .46 * back + .15 * curl.xy;
                    float spread = .24 + .29 * p.y;
                    float track = min(Dist2(wake - side * spread), Dist2(wake + side * spread));
                    float stirred = exp2(-3.35 * track) * _Explorer.w
                        * (1 - smoothstep(.34, .65, p.y + .16 * wisp.w + .14 * curl.z));
                    float density = max(.22, .95 + 2.68 * drift + .62 * curl.z) * layer;
                    density = (density * _Mist.x + _Mist.w * (plume + bank) * _Flow.y + 1.1 * stirred) * extent * _Flow.x;
                    float opacity = 1 - exp2(-density * ds * 1.443);
                    float light = _Explorer.z / (1 + .32 * Dist2(offset));
                    float3 scatter = float3(.55, .76, .94) * _Mist.y * (.44 + .93 * p.y + .67 * drift)
                        + float3(1, .77, .55) * _Mist.z * light + float3(1.57, 1.99, 2.28) * (plume + bank)
                        + float3(2.05, 2.76, 3.22) * stirred;
                    colour += transmission * opacity * scatter;
                    transmission *= 1 - opacity;
                    if (transmission < .018) break;
                }
                return float4(colour * GetCurrentExposureMultiplier(), 1 - transmission);
            }
            ENDHLSL
        }
    }
}
