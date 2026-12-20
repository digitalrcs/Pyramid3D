Shader "Pyramid/StoneSpring"
{
    Properties {
        _Eddies("Flow noise", 3D) = "white" {}
        _Impact("Spring surface", 3D) = "black" {}
        [Normal] _Rock("Stone normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "Masonry springs"
            Tags { "LightMode"="ForwardOnly" }
            Blend One OneMinusSrcAlpha
            ColorMask RGB
            ZWrite Off
            ZTest LEqual
            Cull Back
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            TEXTURE3D(_Eddies);
            SAMPLER(sampler_Eddies);
            TEXTURE3D(_Impact);
            SAMPLER(sampler_Impact);
            TEXTURE2D(_Rock);
            SAMPLER(sampler_Rock);
            CBUFFER_START(UnityPerMaterial)
                float4 _Lantern, _Bowl;
                float _Warmth;
                float _ImpactRate;
            CBUFFER_END
            struct Varyings {
                float4 pos : SV_POSITION;
                float3 location : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 data : TEXCOORD2;
                float4 flow : TEXCOORD3;
            };

            float3 Noise(float3 p)
            {
                return SAMPLE_TEXTURE3D_LOD(_Eddies,sampler_Eddies,p/32,0).rgb*2-1;
            }

            // The packed displacement uses half millimetres, with zero at 64.
            float Height(float2 uv, float frame)
            {
                return (255*SAMPLE_TEXTURE3D_LOD(_Impact,sampler_Impact,float3(uv,frame),0).r-64)*.0005;
            }

            Varyings Vertex(float3 vertex:POSITION,float3 normal:NORMAL,float4 data:TEXCOORD0,float4 flow:TEXCOORD1)
            {
                Varyings o;
                float3 p=GetAbsolutePositionWS(TransformObjectToWorld(vertex));
                float t=_Time.y, phase=data.y;
                if(data.x==1)
                {
                    // Advect surface folds in seconds since leaving the crack.
                    // The same ripple stretches as the water accelerates.
                    float a=data.z-t;
                    float3 r=normalize(flow.xyz);
                    float3 stream=Noise(float3(a*9,phase*27,9));
                    float3 skin=Noise(float3(r.x+phase*28,r.z+2*r.y,a*19));
                    float loosen=smoothstep(0,.16,data.w);
                    float drop=1;
                    // Thin offshoots pinch apart near the end of their flight.
                    if(flow.w<.03)
                        drop=lerp(1,smoothstep(-.53,.24,stream.z+.47*skin.y),smoothstep(.21,.63,data.w));
                    p+=flow.xyz*(drop*(1+.21*stream.z+.24*skin.x+.107*skin.z)-1);
                    p.xz+=loosen*(.006+.023*data.w)*stream.xy;
                    normal+=.135*skin;
                }
                else if(data.x==2)
                {
                    float time=frac(t/data.z+phase)*data.z;
                    if (time>flow.w) p=0;
                    else p+=flow.xyz*time-float3(0,4.905*time*time,0);
                }
                else if(data.x==3)
                {
                    if(_ImpactRate>0)
                    {
                        float clock=t*_ImpactRate+phase;
                        float2 uv=flow.xy;
                        float h=Height(uv,clock);
                        // One sample in the 64 cm patch is a centimetre. Central
                        // differences follow the waves, including sub-frame motion.
                        float2 tap=float2(1./64,0);
                        float dx=Height(uv+tap.xy,clock)-Height(uv-tap.xy,clock);
                        float dy=Height(uv+tap.yx,clock)-Height(uv-tap.yx,clock);
                        float2 slope=flow.zw*dx+float2(-flow.w,flow.z)*dy;
                        normal=normalize(float3(-slope.x,.02,-slope.y));
                        p.y+=max(-.013,h*data.w);
                        data.z=h;
                    }
                }
                o.pos=TransformWorldToHClip(GetCameraRelativePositionWS(p));
                o.location=p;
                o.normal=normal;
                o.data=data;
                o.flow=flow;
                return o;
            }

            // Reflected highlights follow the player's lamp and the closest
            // burning sconce. Keep the light size finite at close range.
            float Gleam(float3 ray,float3 toward,float enabled,float range)
            {
                float d=max(.06,length(toward));
                float incidence=saturate(dot(ray,toward/d));
                float radius=1/(1+d*.51);
                return enabled*saturate(1-d/range)*radius*
                    (pow(incidence,12)*2.6+pow(incidence,168)*42);
            }

            float4 Fragment(Varyings i): SV_TARGET
            {
                float3 p=i.location;
                float3 eye=GetAbsolutePositionWS(GetPrimaryCameraPosition())-p;
                float3 v=normalize(eye), n=normalize(i.normal);
                float3 lamp=_Lantern.xyz-p, bowl=_Bowl.xyz-p;
                float shine=_Lantern.w*saturate(1-length(lamp)/6)
                           +_Bowl.w*saturate(1-length(bowl)/9)+.35*_Warmth;
                float exposure=GetCurrentExposureMultiplier();
                float3 amber=float3(1,.637,.314);
                float3 cold=float3(.53,.82,1);
                float2 screen=i.pos.xy*_ScreenSize.zw;
                float t=_Time.y,seed=i.data.y;
                if(i.data.x<.5)
                {
                    float x=i.data.z, down=i.data.w;
                    float3 side=cross(n,float3(0,1,0));
                    float2 uv=float2(dot(p,side),p.y)/i.flow.x;
                    float2 stone=UnpackNormal(SAMPLE_TEXTURE2D(_Rock,sampler_Rock,uv)).xy;
                    float3 porous=Noise(float3(x*4,down*2,seed*22));
                    float3 chips=Noise(float3(x*16,down*14,seed*22));
                    float3 grit=Noise(float3(x*56,down*43,seed*22));
                    float rough=porous.x*.18+chips.y*.086+grit.z*.065+stone.x*.14;
                    float distance=abs(x+.08*porous.y)+rough;
                    float edge=down+.13+rough*.68-.16*abs(x);
                    float wet=(1-smoothstep(.4,.86,distance))*smoothstep(-.092,.135,edge);
                    wet*=1-smoothstep(.8,1,abs(x));
                    wet*=smoothstep(-.42,-.24,down);
                    // A chipped opening in the joint, with stone still visible
                    // through the thinner water below it.
                    float split=abs(down+.027*chips.y+.011*grit.z);
                    float hollow=(1-smoothstep(.032,.062,split+.18*abs(x)+.038*rough))*(.37+.55*i.flow.w);
                    float3 front=Noise(float3(18*x,down*5-t*2,seed*31));
                    float coat=wet*saturate(.54+.34*porous.y+.22*chips.z+.13*front.y);
                    float2 slope=stone*(.74-.37*coat)+front.xy*(.125*coat)+grit.xy*.024;
                    n=normalize(n+side*slope.x+float3(0,slope.y,0));
                    float3 refl=reflect(-v,n);
                    float glints=Gleam(refl,lamp,_Lantern.w,6)+Gleam(refl,bowl,_Bowl.w,9);
                    float3 coatLight=glints*amber*.78+cold*(.11+.68*pow(1-saturate(dot(n,v)),3))*shine;
                    float alpha=saturate(wet*(.57+.22*coat));
                    float3 rock=SampleCameraColor(screen,0)*float3(.235,.31,.42);
                    return float4((1-hollow)*(rock*alpha+coatLight*exposure*coat),lerp(alpha,1,hollow));
                }

                float3 geometry=cross(ddx(p),ddy(p));
                geometry*=rsqrt(max(1e-17,dot(geometry,geometry)));
                geometry=dot(n,geometry)<0 ? -geometry : geometry;
                float scatter=.03;
                float offset=.004;
                float opacity=.88;
                if(i.data.x<1.5)
                {
                    float age=i.data.z;
                    float3 r=normalize(i.flow.xyz);
                    float3 groove=Noise(float3(r.x*2+r.z*3+seed*22,r.y*4,(age-t)*13));
                    float3 fine=Noise(float3(r.x*5-r.z*5+seed*28,r.y*8,(age-t)*24));
                    float air=smoothstep(.16,.96,i.data.w);
                    n=normalize(n+.29*geometry+(.32+.14*air)*groove+.154*fine);
                    offset=.012+i.flow.w*.26;
                    scatter+=.36*pow(saturate(.4+groove.y+.48*groove.x+.4*fine.y),2)*air;
                }
                else if(i.data.x>2.5)
                {
                    // Aeration follows steep faces and breaking crests. Let
                    // shallow parts show the tile and rings under the jet.
                    float wave=length(i.flow.xy-.5);
                    float3 bubbles=Noise(p*48+float3(0,-t*6,0));
                    float3 small=Noise(p*124+float3(0,-t*9,0));
                    float core=1-smoothstep(.045,.31,wave+bubbles.z*.08);
                    float crest=saturate(i.data.z*17+1.1*(1-saturate(n.y))+.46*core);
                    n=normalize(n+.22*geometry+bubbles*(.15+.31*crest));
                    offset=.015;
                    scatter=.055+(.22+.89*crest+.36*core)*saturate(.57+bubbles.x+.56*small.y);
                    opacity=(.67+.25*crest)*(1-smoothstep(.26,.475,wave))*step(.001,_ImpactRate);
                }
                else
                {
                    scatter=.75;
                    opacity=.72;
                }
                // Sample the wall through the curved surface. If that ray
                // crosses the explorer or a pillar fall back to straight through.
                float ndv=saturate(dot(n,v));
                float3 ray=reflect(-v,n);
                float2 bend=mul((float3x3)UNITY_MATRIX_V,n).xy;
                bend.y*=_ProjectionParams.x;
                float2 at=clamp(screen-bend*offset*3/max(.87,length(eye)),.001,.999);
                float d=LinearEyeDepth(LoadCameraDepth((uint2)(at*_ScreenSize.xy)),_ZBufferParams);
                if(d<-TransformWorldToView(GetCameraRelativePositionWS(p)).z) at=screen;
                float3 transmitted=SampleCameraColor(at,0)*float3(.655,.89,1.0);
                float3 ambient=SampleCameraColor(clamp(screen+.097*ray.xy,.001,.999),2.5);
                float glints=Gleam(ray,lamp,_Lantern.w,6)+Gleam(ray,bowl,_Bowl.w,9);
                float edge=pow(1-ndv,3);
                float sky=saturate(.54+.43*ray.y+.14*ray.z);
                // The water reflects both the dark floor and the broad patch
                // of stone illuminated by the lantern. Fine surface waves carry
                // that reflection down the jet and break it into smaller facets.
                float rim=pow(saturate(1-ndv),1.65);
                float band=smoothstep(.63,.93,ray.y+.24*ray.x);
                float rolled=pow(saturate(dot(ray,normalize(float3(-.32,.55,-.86)))),11);
                float3 reflected=ambient*(.15+.41*sky)
                    +cold*(.28+3.1*band+6.6*rim+4.2*rolled)*shine*exposure;
                float3 water=lerp(transmitted,reflected,.16+.78*edge);
                // A narrow highlight follows the curved side of each stream;
                // reflected light breaks into points on the displaced surface.
                float streak=pow(saturate(1-abs(ndv-.44)),22);
                water+=cold*exposure*shine*(2.3*streak+.54*rim);
                float glimmer=pow(saturate(abs(ray.x*.71+ray.z*.704)),18);
                float ribbon=smoothstep(.72,.9,abs(ray.x*.53-ray.z*.848));
                water+=exposure*(glints*amber*2.03+cold*shine*(scatter*5.4+.09+1.31*band+glimmer*4.41+ribbon*.81));
                return float4(water*opacity,opacity);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
