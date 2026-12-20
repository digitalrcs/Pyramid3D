using System.Collections.Generic;
using UnityEngine;

// Build the free surface once, in world metres. A particle's position along
// the arc is its flight time, so waves and detached drops share gravity.
// One renderer for the whole descent. No runtime simulation or emitter objects.
internal sealed class StoneSpring
{
    const float G=9.81f, Tau=2*Mathf.PI;
    const int Soak=0, Stream=1, Bead=2, Foam=3;
    static readonly Vector3 Up=Vector3.up;
    readonly List<Vector3> points=new(), normals=new();
    readonly List<Vector4> samples=new(), payload=new();
    readonly List<int> triangles=new();
    readonly System.Random rng=new(4319);

    float Range(float low,float high) => Mathf.Lerp(low,high,(float)rng.NextDouble());

    void Add(Vector3 p,Vector3 n,Vector4 data,Vector4 attributes)
    {
        points.Add(p);
        normals.Add(n);
        samples.Add(data);
        payload.Add(attributes);
    }

    void Quad(int a,int b,int c,int d)
    {
        triangles.Add(a); triangles.Add(b); triangles.Add(c);
        triangles.Add(c); triangles.Add(d); triangles.Add(a);
    }

    void Join(int start,int count)
    {
        for(int i=0;i<count;i++)
        {
            int a=start+i, b=start+(i+1)%count;
            Quad(a,b,b+count,a+count);
        }
    }

    // An ellipsoid carries a ballistic launch vector and a separate repeat
    // period. The vertex stage clips the quiet part of each drip cycle.
    void Drop(Vector3 point, Vector3 velocity, float size, float duration, float interval, float stretch)
    {
        const int count=6;
        float phase=Range(0,1);
        var path=new Vector4(velocity.x,velocity.y,velocity.z,duration);
        var clock=new Vector4(Bead,phase,duration+interval,size);
        for(int j=0;j<=4;j++)
        {
            float lat=j*(Mathf.PI/4)-Mathf.PI*.5f;
            int start=points.Count;
            for(int i=0;i<count;i++)
            {
                float a=Tau*i/count;
                Vector3 n=new(Mathf.Cos(lat)*Mathf.Cos(a),Mathf.Sin(lat),-Mathf.Cos(lat)*Mathf.Sin(a));
                var offset=n;
                offset.y*=stretch;
                n.y/=stretch;
                Add(point+offset*size,n.normalized,clock,path);
            }
            if(j>0) Join(start-count,count);
        }
    }

    // One small grid per landing, in the incoming jet's frame of reference.
    // Heights and normals come from the same looping Blender liquid bake.
    // Phase offsets keep different jets from repeating in unison.
    void Splash(Vector3 centre, Vector3 inward, float scale, float phase)
    {
        const int cells=40;
        var across=Vector3.Cross(inward,Up);
        int start=points.Count;
        for(int j=0;j<=cells;j++)
        for(int i=0;i<=cells;i++)
        {
            float u=(float)i/cells, v=(float)j/cells;
            Vector3 offset=inward*(u-.5f)+across*(v-.5f);
            Add(centre+offset*(.64f*scale),Up,new(Foam,phase,0,scale),new(u,v,inward.x,inward.z));
            if(i==cells || j==cells) continue;
            int a=start+j*(cells+1)+i;
            Quad(a,a+cells+1,a+cells+2,a+1);
        }
        for(int i=0;i<24*scale;i++)
        {
            float angle=Tau*Range(0,1);
            var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            float speed=Range(.56f,1.86f)*scale;
            var v=Up*speed+direction*Range(.24f,1.31f);
            Drop(centre+direction*Range(.01f,.054f),v,Range(.0026f,.01f)*scale,2*speed/G,Range(.02f,.31f),1.23f);
        }
    }

    // Cross-section contracts as velocity rises, approximately conserving
    // volume flux. Flattened at the crack, it rounds as it clears the stone.
    Vector3 Pour(Vector3 origin,Vector3 side,Vector3 launch,float seconds,float width,float phase,bool main)
    {
        int count=main?18:10, rows=main?53:29;
        float speed=launch.magnitude;
        // Tuck both ends into solid stone and below the surface.
        for(int j=0;j<=rows;j++)
        {
            int start=points.Count;
            float k=(float)j/rows;
            float age=k*seconds;
            var centre=origin+launch*age-Up*(.5f*G*age*age);
            var velocity=launch-Up*(G*age);
            var axis=Vector3.Cross(velocity,side).normalized;
            var lateral=Vector3.Cross(axis,velocity).normalized;
            float ratio=Mathf.Sqrt(speed/velocity.magnitude);
            float flat=1f+.74f*Mathf.Exp(-6*k);
            float a=width*ratio*flat, b=width*ratio/flat;
            for(int i=0;i<count;i++)
            {
                float theta=Tau*i/count;
                float u=Mathf.Cos(theta),v=Mathf.Sin(theta);
                var r=lateral*(u*a)+axis*(v*b);
                var n=(lateral*(u*b)+axis*(v*a)).normalized;
                Add(centre+r,n,new(Stream,phase,age,k),new(r.x,r.y,r.z,width));
            }
            if(j>0) Join(start-count,count);
        }
        return origin+launch*seconds-Up*(.5f*G*seconds*seconds);
    }

    // The masonry scan has five courses per tile. Anchor seeps to those same
    // world-space joints, even on treads at different heights.
    internal Vector4 BuildLeak(Vector3 waterline, Vector3 inward, float height, bool room, bool pouring)
    {
        var side=Vector3.Cross(inward,Up);
        float seed=Range(0,1), tile=room?4.5f:4f;
        float course=tile*.2f;
        float y=course*Mathf.Round((waterline.y+height)/course);
        var mouth=waterline+Up*(y-waterline.y);
        float h=y-waterline.y;
        float width=room?1.67f:.98f;
        // Project the damp patch in the wall's own tangent space.
        int start=points.Count;
        var patch=new Vector4(tile,width,h,pouring?1:0);
        for(int i=0;i<4;i++)
        {
            var u=i<2?-.5f:.5f;
            var v=i==1||i==2?.42f:-h;
            Add(mouth+inward*.005f+side*(width*u)+Up*v,inward,new(Soak,seed,u*2,-v),patch);
        }
        Quad(start,start+1,start+2,start+3);
        float seconds=Mathf.Sqrt(2*h/G);
        var hits=waterline;
        float reach=room?Range(.57f,.93f):Range(.4f,.55f);
        float radius=room?Range(.051f,.084f):Range(.039f,.057f);
        if(pouring)
        {
            var launch=(inward*reach+side*Range(-.1f,.1f))/seconds;
            hits=Pour(mouth-.012f*inward,side,launch,seconds,radius,seed,true);
            if(room && seed>.57f)
            {
                float sign=seed>.79f?1:-1;
                Pour(mouth+side*sign*radius*1.64f-inward*.01f,side,launch*.64f,seconds,.023f,1-seed,false);
            }
            Splash(hits,inward,room?1.06f:.72f,seed);
        }
        // Sporadic drips remain at smaller joints. Near the jets, beads
        // fly off with roughly the same initial velocity as the main flow.
        int drops=pouring?16:5;
        for(int i=0;i<drops;i++)
        {
            float x=Range(-1,1);
            Vector3 p=mouth+side*(x*(pouring?radius*1.6f:.135f))+inward*.022f;
            float speed=pouring?Range(.57f,1.19f)*reach:Range(.052f,.19f);
            var v=(inward*speed+side*Range(-.062f,.062f))/seconds;
            Drop(p,v,Range(.0031f,.009f),seconds,Range(.07f,pouring?.77f:2.4f),Range(1.27f,2.31f));
        }
        return new Vector4(hits.x,hits.z,seed,pouring?1f:.21f);
    }

    // The 90 time slices share a texture, filtering across both space and time.
    // Only the first floor has any need for a displacement volume.
    internal static Texture3D LoadImpact()
    {
        const int n=64, frames=90;
        var file=Resources.Load<TextAsset>("Materials/SpringSurface");
        if(!file || !SystemInfo.SupportsTextureFormat(TextureFormat.R8)) return null;
        var data=file.GetData<byte>();
        if(data.Length!=n*n*frames) return null;
        var heights=new Texture3D(n,n,frames,TextureFormat.R8,false)
        {
            name="Spring displacement",
            wrapModeU=TextureWrapMode.Clamp,
            wrapModeV=TextureWrapMode.Clamp,
            wrapModeW=TextureWrapMode.Repeat,
            filterMode=FilterMode.Bilinear
        };
        heights.SetPixelData(data,0);
        heights.Apply(false,true);
        return heights;
    }

    internal Mesh Generate()
    {
        if(points.Count==0) return null;
        var mesh=new Mesh { name="Falling water and damp joints" };
        if(points.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetUVs(0,samples);
        mesh.SetUVs(1,payload);
        mesh.SetTriangles(triangles,0);
        var bounds=mesh.bounds;
        bounds.Expand(1.4f);
        mesh.bounds=bounds;
        mesh.UploadMeshData(true);
        return mesh;
    }
}
