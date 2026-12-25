using UnityEngine;

internal sealed partial class TreasuryArt
{
    readonly Transform[] pieces = new Transform[3], sockets = new Transform[3], pads = new Transform[3];
    readonly Vector3[] place = {new(-1.56f,2.268f,-.723f), new(0,2.49f,-.695f), new(1.56f,2.102f,-.726f)};
    Light beacon;
    Transform rotor;
    Vector3 Shelf(int i)=>new((i-1)*1.56f,1.012f,-.691f);

    void Bowl(float x, float y, float r, Material glow)
    {
        Vector3 p=new(x,y,-.526f);
        for(int k=0;k<6;k++)
        {
            float a=r*(.34f+k*.13f);
            Part(stone,PrimitiveType.Cylinder,p+Y*(k-5)*r*.093f,new Vector3(2*a,r*.052f,2*a),k==4?faience:gold);
        }
        Part(stone,PrimitiveType.Cylinder,p+Y*.026f,new Vector3(r*1.73f,.015f,r*1.73f),glow);
        Part(stone,PrimitiveType.Sphere,p+Y*.039f,new Vector3(r*1.76f,.044f,r*1.76f),glow);
    }
    void BuildBeacon()
    {
        // A small three-tier Pharos, a gilded axle and a port within a port.
        for(int j=0;j<3;j++)
        {
            float radius=.386f-.061f*j;
            var p=new Vector3(0,1.508f+.242f*j,-.468f);
            Box(stone,p,new Vector3(radius*2,.215f,radius),Art.GoldRelief("TwinDoors"));
            Box(stone,p+Y*.126f,new Vector3(radius*2+.054f,.045f,radius+.032f),gold);
            for(int i=-1;i<=1;i++)
                Box(stone,p+new Vector3(radius*.52f*i,0,-radius*.5f-.006f),new Vector3(.051f,.136f,.02f),blue);
        }
        for(int d=-1;d<=1;d+=2)
        {
            Rod(stone,new Vector3(.246f*d,2.127f,-.517f),new Vector3(.246f*d,2.78f,-.517f),.046f,gold);
            var tower=new Vector3(1.56f+.341f*d,1.996f,-.459f);
            Box(stone,tower,new Vector3(.158f,.48f,.24f),Art.GoldRelief("TwinDoors"));
            Box(stone,tower+Y*.22f,new Vector3(.22f,.053f,.27f),gold);
            if(d==1) Box(stone,new Vector3(0,2.786f,-.484f),new Vector3(.692f,.064f,.352f),gold);
        }
        Box(stone,new Vector3(1.56f,1.776f,-.498f),new Vector3(1.12f,.087f,.522f),blue);
        Bowl(-1.56f,1.765f,.375f,green);
        Bowl(1.56f,1.727f,.22f,yellow);
        Words("SHRINK",-1.56f,1.397f,.123f,-.895f);
        Words("GROW",1.56f,1.397f,.123f,-.895f);
        Hit(3,-1.56f,1.57f,1.043f,.528f,-.898f);
        Hit(4,1.56f,1.57f,1.043f,.528f,-.898f);
        rotor=Dial(new Vector3(-1.56f,2.268f,-.413f),.376f);
        Words("AXLE",-1.56f,2.765f,.133f);
        Words("HARBOUR",1.56f,2.58f,.126f);
        for(int i=0;i<3;i++)
        {
            Vector3 p=Shelf(i);
            pads[i]=Part(face,PrimitiveType.Cylinder,p-Y*.238f,new Vector3(.75f,.028f,.49f),gold);
            pieces[i]=Root(face,Tools[i],p);
            Words(Tools[i].ToUpperInvariant(),p.x,.612f,.138f,-.882f);
            Hit(i,p.x,.933f,1.03f,.724f,-.951f);
            sockets[i]=Rim(face,place[i]+Z*.128f,i==2?.131f:.193f,.036f,brass,.056f);
            Hit(i+5,place[i].x,place[i].y,.91f,i==1?.695f:i==2?.49f:.715f,-.899f);
        }
        var key=pieces[0];
        Rim(key,-X*.155f,.104f,.034f,gold,.054f);
        Box(key,.094f*X,new Vector3(.32f,.041f,.055f),gold);
        for(int j=0;j<2;j++) Box(key,new Vector3(.22f-.064f*j,-.048f,0),new Vector3(.031f,.09f,.042f),gold);
        Gem(pieces[1],default,.16f,faience);
        Rim(pieces[1],default,.174f,.028f,gold,.08f);
        Gem(pieces[1],new Vector3(-.04f,.054f,-.088f),.032f,green);
        Emblem(pieces[2],2,.185f,gold);
        Gem(pieces[2],default,.06f,green);
        foreach(var t in pieces) TreasuryBronze.Bake(t,owned);
        beacon=Atmosphere.Bounce(face,place[1]-Z*.375f,new Color(.18f,.96f,.9f),2.4f,2.2f);
    }
    bool Fitted(int i)=>i==2?S.star:(S.socket&(1<<i))!=0;
    void ShowBeacon(bool animate)
    {
        for(int i=0;i<3;i++)
        {
            Finish(sockets[i],Fitted(i)?green:gold);
            Finish(pads[i],P.holding==i?green:Fitted(i)?blue:gold);
        }
        beacon.enabled=S.released;
        if(!animate) MoveBeacon(1);
    }
    void MoveBeacon(float dt)
    {
        for(int i=0;i<3;i++)
        {
            var item=pieces[i];
            bool held=P.holding==i;
            var target=Fitted(i)?place[i]:Shelf(i);
            if(held)
            {
                target+=Y*(.039f+.014f*Mathf.Sin(time*4))-Z*.121f;
                if(P.last is 3 or 4)
                    target=Vector3.Lerp(target,new Vector3(P.last==3?-1.56f:1.56f,1.9f,-.963f),Mathf.Sin(impulse*Mathf.PI));
            }
            item.localPosition=Vector3.MoveTowards(item.localPosition,target,dt*11.6f);
            float r=S.size[i] switch {0=>.53f,1=>1f,_=>1.31f};
            item.localScale=Vector3.one*Mathf.MoveTowards(item.localScale.x,r,dt*2.45f);
            item.localRotation=Quaternion.Euler(0,held?Mathf.Sin(time*3)*24:0,Fitted(i)&&i==0?90:0);
        }
        if(S.socket!=0)rotor.Rotate(0,0,-dt*19f);
    }
}
