using UnityEngine;
using static UnityEngine.Mathf;

// Paint the unwrapped head once at import time. These metric landmarks agree
// with the cheekbones, orbital rims and hollows sculpted in build_mikhail.py.
static class RoyalComplexion
{
    const int Width = 1024, Height = 512;

    static float Grain(float u,float v,float scale) => PerlinNoise((u+1.1f)*scale,(v+.75f)*scale*.5f)-.5f;
    static byte Channel(float c) => (byte)Clamp(RoundToInt(c),0,255);
    static float Square(float a) => a*a;
    static float Hollow(float x,float y,float w,float h) => Exp(-Square(x/w)-Square(y/h));

    public static Texture2D Paint()
    {
        var pixels=new Color32[Width*Height];
        for(int i=0;i<Width;++i)
        {
            float u=(i+.5f)/Width, angle=(u-.5f)*2*PI;
            float x=.12f*Abs(Sin(angle)), front=Max(0,Cos(angle));
            for(int j=0;j<Height;++j)
            {
                float v=(j+.5f)/Height, y=1.64f+.391f*v;
                float mottling=Grain(u,v,15), age=Grain(u,v,49), leather=Grain(u,v,142), pores=Grain(u,v,407);
                float salt=SmoothStep(0,1,InverseLerp(.11f,.41f,age+leather*.63f+pores*.26f));
                float stain=mottling+.28f*age;
                float relief=.19f*Hollow(x-.074f,y-1.786f,.036f,.014f)
                    -.46f*Hollow(x-.05f,y-1.821f,.04f,.025f)
                    -.36f*Hollow(x-.069f,y-1.746f,.029f,.027f)
                    +.15f*Hollow(x-.047f,y-1.855f,.045f,.015f)
                    -.31f*Hollow(x-.033f,y-1.716f,.036f,.017f);
                // Long folds sweep up around the temples. Break the edge with
                // salt and pinholes instead of a regular pattern across the brow.
                float t=y+x*x*1.6f+.007f*age+.0028f*leather;
                float fold=Square(Max(0,Sin(t*786+Sin(t*210+angle)+mottling*6)));
                float wrinkles=fold*Hollow(x-.058f,y-1.864f,.097f,.077f);
                float tone=1+front*(relief-.117f*wrinkles)+.43f*stain+.31f*leather+.21f*pores;
                float dust=salt*13;
                pixels[j*Width+i]=new Color32(Channel(122*tone+3*age+dust),Channel(99*tone+dust),
                    Channel(79*tone-8*stain+dust),255);
            }
        }
        var map=new Texture2D(Width,Height,TextureFormat.RGBA32,true,false)
            { name="Resin and salt", filterMode=FilterMode.Trilinear, anisoLevel=4 };
        map.SetPixels32(pixels);
        map.Apply(true,true);
        return map;
    }
}
