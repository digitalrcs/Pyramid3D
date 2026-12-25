using UnityEngine;

internal sealed partial class TreasuryArt
{
    readonly Transform[] eclipses = new Transform[3], targets = new Transform[3], dials = new Transform[3];
    Material[] hues;
    Transform source, bounce, reflection, vane, shutter;
    Light glint;
    UnityEngine.UI.Text vaneName;

    void Emblem(Transform t, int shape, float r, Material m)
    {
        if (shape == 0) { Disc(t,default,r*.82f,m,.025f); return; }
        if (shape == 1)
        {
            // Taper a pair of arcs towards the tips of the crescent.
            for (int i=0;i<24;i++)
            {
                float a = Mathf.Lerp(60,300,i/24f);
                float b = a+10;
                Vector3 p = Quaternion.AngleAxis(a,Z)*X*r, q = Quaternion.AngleAxis(b,Z)*X*r;
                Rod(t,p,q,r*(.07f+.42f*Mathf.Sin((i+.5f)*Mathf.PI/24)),m);
            }
            return;
        }
        for(int i=0;i<10;i++)
        {
            var a=Quaternion.AngleAxis(36*i,Z)*Y*r*(i%2==0?1:.43f);
            var b=Quaternion.AngleAxis(36*(i+1),Z)*Y*r*(i%2==0?.43f:1);
            Rod(t,a,b,.12f*r,m);
        }
    }
    Transform Dial(Vector3 at, float r)
    {
        var t=Root(face,"Sun disc",at);
        Rim(t,default,r,r*.33f,gold,.106f,22);
        Disc(t,-.042f*Z,.81f*r,blue);
        for(int j=0;j<8;j++)
        {
            var pivot=Quaternion.AngleAxis(45*j,Z);
            var p=pivot*X*(.67f*r);
            Box(t,p-.071f*Z,new Vector3(.057f,.014f,.022f),gold,45*j);
        }
        Gem(t,Y*r*.76f-.081f*Z,r*.13f,green);
        TreasuryBronze.Bake(t,owned);
        return t;
    }

    void BuildDawn()
    {
        hues = new[]{yellow,Art.Glow(new Color(.055f,.47f,1),2.6f),Art.Glow(new Color(1,.942f,.82f),1.71f)};
        for(int i=0;i<3;i++)
        {
            float x=(i-1)*1.47f;
            Vector3 p=new(x,2.16f,-.354f);
            Rim(stone,p,.526f,.145f,brass,.117f,36);
            Disc(stone,p-Z*.015f,.465f,blue);
            Rim(stone,p-Z*.046f,.47f,.017f,gold);
            Disc(stone,p-Z*.055f,.4f,night);
            eclipses[i]=Rim(face,p-Z*.082f,.423f,.044f,gold);
            var glyph=Root(stone,"Eclipse",p-Z*.117f);
            Emblem(glyph,TreasuryState.Shape(i),.266f,hues[TreasuryState.Colour(i)]);
            targets[i]=Gem(face,p+new Vector3(-.358f,.612f,-.071f),.063f,hues[TreasuryState.Colour(i)]);
            Words(Colours[TreasuryState.Colour(i)].ToUpperInvariant(),x+.036f,2.782f,.133f);
            var dial=new Vector3(x,1.107f,-.403f);
            dials[i]=Dial(dial,.32f);
            Hit(i,x,1.085f,.89f,.844f,-.74f);
            var label=Words(i==0?"LAMP":i==1?"MIRROR":"VANE",x,.626f,.153f);
            if(i==2)vaneName=label;
        }
        source=Gem(face,new Vector3(-1.47f,1.107f,-.55f),.164f,yellow);
        var optic=Rim(face,new Vector3(0,1.107f,-.55f),.178f,.028f,gold,.1f);
        Gem(face,optic.localPosition,.15f,Art.Plain("Electrum",new Color(.67f,.83f,.87f),.64f,.91f));
        vane=Root(face,"Shadow",new Vector3(1.47f,1.107f,-.54f));
        for(int i=0;i<3;i++)
        {
            var glyph=Root(vane,"Shadow mask",default);
            Emblem(glyph,i,.127f,gold);
            TreasuryBronze.Bake(glyph,owned);
        }
        shutter = Disc(face,vane.localPosition-Z*.012f,.249f,Art.GoldRelief("Lotus"));
        var incident=Rod(face,source.localPosition,optic.localPosition,.026f,yellow);
        source.name="Sun lamp";
        incident.name="Incident light";
        bounce = Rod(face,optic.localPosition,eclipses[1].localPosition,.024f,yellow);
        reflection=Gem(face,eclipses[1].localPosition,.058f,yellow);
        glint=Atmosphere.Bounce(face,default,Color.white,1.35f,.63f);
        glint.shapeRadius=.21f;
    }

    void ShowDawn(bool animate)
    {
        for(int i=0;i<3;i++)
        {
            Finish(eclipses[i],i<S.seals ? green : i==S.seals ? hues[TreasuryState.Colour(i)] : brass);
            Finish(targets[i], i<S.seals ? green : hues[TreasuryState.Colour(i)]);
            vane.GetChild(i).gameObject.SetActive(i==S.mask);
        }
        shutter.gameObject.SetActive(S.seals==0);
        vane.gameObject.SetActive(S.seals!=0);
        vaneName.text=S.seals==0?"LOCKED":"VANE";
        foreach(var part in new[]{source,face.Find("Incident light"),bounce,reflection}) Finish(part,hues[S.lamp]);
        glint.color=S.lamp==0?new Color(1,.58f,.17f):S.lamp==1?new Color(.1f,.52f,1):Color.white;
        if(!animate)MoveDawn(1);
    }
    void MoveDawn(float dt)
    {
        for(int i=0;i<3;i++)
        {
            float step=i==0?S.lamp:i==1?S.bearing:S.mask;
            dials[i].localRotation=Quaternion.RotateTowards(dials[i].localRotation,Quaternion.Euler(0,0,-120*step),dt*460);
        }
        var receiver=eclipses[S.Lit].localPosition-Y*.326f-Z*.112f;
        var a=reflection.localPosition=Vector3.MoveTowards(reflection.localPosition,receiver,dt*7.2f);
        Link(bounce,new Vector3(0,1.107f,-.565f),a,.023f+Mathf.Sin(time*4)*.003f);
        glint.transform.localPosition=a-Z*.292f;
    }
}
