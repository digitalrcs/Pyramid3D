Shader "Pyramid/Seepage"
{
    Properties { _Eddies("Flow noise", 3D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-12" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Wet stair"
            Tags { "LightMode"="ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            TEXTURE3D(_Eddies);
            SAMPLER(sampler_Eddies);
            CBUFFER_START(UnityPerMaterial)
                float4 _Lantern, _Bowl, _Steps[4], _Drips[4];
                float _Warmth;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 location : TEXCOORD0;
                nointerpolation float4 water : TEXCOORD1;
            };
            Varyings Vertex(float3 vertex : POSITION, float4 water : TEXCOORD0)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(vertex);
                o.location = GetAbsolutePositionWS(TransformObjectToWorld(vertex));
                o.water = water;
                return o;
            }

            float3 Flow(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_Eddies,sampler_Eddies,p/32,0).rgb-.5;
            }

            // The short train of capillary waves widens and loses amplitude.
            float2 Ripple(float2 offset,float age,float speed,float energy)
            {
                float r = length(offset);
                float d = r-speed*age;
                float a = saturate(1-age*.92)*exp2(-57*d*d);
                return (offset/max(.025,r))*a*energy*sin(54*d)*.165;
            }

            void Impact(float2 offset,float seed,float t,float scale,inout float2 slope,inout float foam)
            {
                float radius=length(offset);
                if(radius>1.35*scale) return;
                float wave=frac(t*1.73+seed)/1.73;
                float3 turbulence=Flow(float3(26*offset,t*7));
                float2 local=offset+Flow(float3(6*offset,seed*32+t*.73)).xz*.028;
                slope+=Ripple(local,wave,1.07*scale,.99);
                slope+=Ripple(local,wave+1/1.73,1.07*scale,.92);
                float r=radius/scale;
                float air=1-smoothstep(.046,.316,r+turbulence.y*.162);
                slope+=turbulence.xy*(.64*air+.19*(1-smoothstep(.21,.75,r)));
                float3 bubbles=Flow(float3(113*offset,t*10));
                foam+=air*.63*saturate(.43+bubbles.x*1.35+bubbles.y*.71);
            }

            // The ratio of the surface footprint to the refracted footprint
            // estimates how much lamp light converges on the floor. Both use
            // the exact same normals as the ripples, including boot impacts.
            float Focus(float2 where, float2 slope, float depth)
            {
                float2 bent=where-slope*(.25*depth);
                float2 ax=ddx(where), ay=ddy(where);
                float2 bx=ddx(bent), by=ddy(bent);
                float area=abs(ax.x*ay.y-ax.y*ay.x);
                float spread=abs(bx.x*by.y-bx.y*by.x);
                return clamp((area+1e-8)/(spread+1e-8),.57,2.23);
            }

            float Specular(float3 ray,float3 to,float reach)
            {
                float facing = saturate(dot(ray,normalize(to)));
                return (pow(facing,23)*2.4+pow(facing,350)*43)*saturate(1-length(to)/reach);
            }

            float4 Fragment(Varyings i) : SV_TARGET
            {
                float t=_Time.y;
                float3 p=i.location;
                float3 eye=GetAbsolutePositionWS(GetPrimaryCameraPosition())-p;
                float3 view=normalize(eye);
                float3 toLamp=_Lantern.xyz-p, toBowl=_Bowl.xyz-p;
                float lamp=_Lantern.w*saturate(1-length(toLamp)/6);
                float torch=_Bowl.w*saturate(1-length(toBowl)/9);
                float light=.095+lamp+.78*torch+_Warmth*.34;
                float3 glow=float3(1,.64,.28);
                float expo=GetCurrentExposureMultiplier();
                float white=0;
                float2 slope = Flow(float3(p.xz*3.9,t*.48)).xy*.128
                             + Flow(float3(p.zx*10.8,t*.65)).xz*.046;
                [unroll] for (int j=0;j<4;j++)
                {
                    float4 hit=_Steps[j];
                    slope+=Ripple(p.xz-hit.xy,t-hit.z,1.29,hit.w);
                    if(i.water.w==-1 && _Drips[j].w>0)
                        Impact(p.xz-_Drips[j].xy,_Drips[j].z,t,1,slope,white);
                }
                if(i.water.w>=0) Impact(p.xz-i.water.yz,i.water.w,t,.63,slope,white);
                float3 n=normalize(float3(slope.x,1,slope.y));
                float3 r=reflect(-view,n);
                float grazing=pow(1-saturate(dot(view,n)),3);
                float glint=Specular(r,toLamp,5.9)*_Lantern.w+Specular(r,toBowl,8.5)*_Bowl.w;
                float strength=sqrt(i.water.x);
                // Refract the actual tiles. A depth test rejects nearby props
                // pulled over the waterline by a ripple or a moving camera.
                float2 uv=i.pos.xy*_ScreenSize.zw;
                float2 bent=clamp(uv+slope*.067*strength,.001,.999);
                float nearDepth=LinearEyeDepth(LoadCameraDepth(uint2(bent*_ScreenSize.xy)),_ZBufferParams);
                float depth= -TransformWorldToView(GetCameraRelativePositionWS(p)).z;
                float2 source=lerp(uv,bent,step(depth,nearDepth));
                float3 bed=SampleCameraColor(source,0)*float3(.735,.958,1);
                float caustic=Focus(p.xz,slope,.138*strength*strength);
                bed*=lerp(1,caustic,.58*saturate(lamp+torch)*saturate(view.y*4));
                // Trace a short reflected ray against the opaque walls. Fall
                // back to scattered light for geometry outside the frame.
                float3 reflected=lerp(float3(.37,1.07,1.41),float3(1.32,2.67,3.71),
                    smoothstep(.0,.74,r.y))*light*expo;
                [loop] for (int k=1;k<=9;k++)
                {
                    float3 cursor=GetCameraRelativePositionWS(p+r*(.113*k*k+.24));
                    float4 sampleClip=TransformWorldToHClip(cursor);
                    if (sampleClip.w <= 0) break;
                    float2 look=sampleClip.xy/sampleClip.w;
                    look.y*=_ProjectionParams.x;
                    look=look*.5+.5;
                    if(any(look<.002)||any(look>.998)) break;
                    float wall=LinearEyeDepth(LoadCameraDepth(uint2(look*_ScreenSize.xy)),_ZBufferParams);
                    if (wall<depth+.16 || wall>sampleClip.w) continue;
                    float fade=saturate(1.3-(sampleClip.w-wall)*.65)*saturate(7*min(min(look.x,look.y),1-max(look.x,look.y)));
                    reflected=lerp(reflected,SampleCameraColor(look,1.45)*.82,fade);
                    break;
                }
                float mirror=saturate(.11+grazing*.78+length(slope)*.77);
                float3 tint=float3(.14,.46,.62)*light*expo*strength;
                float3 hue=lerp(bed,reflected,mirror)+tint+glow*glint*strength*expo;
                hue+=float3(2.56,3.27,3.71)*light*expo*white;
                float alpha=.48+.46*strength;
                return float4(hue*alpha,alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
