using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed partial class TreasuryArt
{
    static readonly Vector3[] Axles =
    {
        new(-1.978f,1.716f,-.483f),new(-1.158f,2.31f,-.483f),new(-1.172f,1.242f,-.483f),
        new(-.27f,2.487f,-.483f),new(-.467f,1.024f,-.483f),new(.03f,1.708f,-.483f),
        new(.783f,2.363f,-.483f),new(1.484f,1.743f,-.483f)
    };
    static readonly float[] Radius = {.309f,.393f,.228f,.224f,.176f,.343f,.213f,.368f};
    readonly Transform[] wheels = new Transform[8], hubs = new Transform[8];
    readonly List<(int start,int end,Transform chain)> tracks=new();
    Transform weight,spool;
    Text rope,clutch;
    float drive;

    void BuildCapstan()
    {
        string[] labels = { "CRANK", "LARGE", "SMALL", "REVERSE", "STOP", "SLIDER", "IDLER", "DOOR" };
        for(int i=0;i<8;i++)
        {
            float r=Radius[i];
            var p=Axles[i];
            var gear=wheels[i]=Root(face,labels[i],p);
            var finish=i==3||i==4?brass:i==6||i==7?faience:gold;
            Rim(gear,default,r,r*.324f,finish,.13f,Mathf.RoundToInt(50*r));
            Rim(gear,-.068f*Z,r*.752f,r*.065f,gold,.024f);
            for(int k=0;k<6;k++)
            {
                float roll=60*k;
                var axis=Quaternion.AngleAxis(roll,Z)*X;
                Box(gear,axis*(r*.436f),new Vector3(.611f*r,.124f*r,.051f),finish,roll);
                Gem(gear,axis*(r*.73f)-.083f*Z,r*.049f,brass);
            }
            Disc(gear,default,r*.264f,brass,.165f);
            if(i==0)
            {
                Box(gear,Y*.125f-Z*.15f,new Vector3(.066f,.336f,.061f),gold);
                Rod(gear,Y*.274f-Z*.15f,Y*.274f-Z*.372f,.065f,Art.Wood());
                Gem(gear,Y*.274f-Z*.376f,.054f,gold);
            }
            TreasuryBronze.Bake(gear,owned);
            hubs[i]=Gem(face,p-.084f*Z,r*.181f,green);
            Hit(i,p.x,p.y,r*2+.11f,r*2+.11f,-.778f);
            float sy=i is 1 or 3 or 6?1:-1;
            Words(labels[i],p.x,p.y+sy*(r+.102f),.105f,-.647f);
            for(int j=i+1;j<8;j++)
            {
                if(!TreasuryState.Track(i,j)) continue;
                var a=Axles[i]+Z*.132f;
                var b=Axles[j]+Z*.132f;
                var tangent=(b-a).normalized;
                Vector3 side=Vector3.Cross(tangent,Z)*.046f;
                for(int d=-1;d<=1;d+=2)
                    Rod(stone,a+side*d,b+side*d,.024f,brass);
                var thread=Root(face,"Taut links",default);
                int n=Mathf.CeilToInt((a-b).magnitude/.088f);
                for(int k=0;k<n;k++)
                {
                    var centre=Vector3.Lerp(a,b,(k+.5f)/n)-.027f*Z;
                    var ring=Rim(thread,centre,.044f,.013f,k%2==0?gold:green,.022f,0,12);
                    ring.localRotation=Quaternion.AngleAxis(k%2==0?48:-48,tangent);
                }
                TreasuryBronze.Bake(thread,owned);
                tracks.Add((i,j,thread));
            }
        }
        weight=Root(face,"Counterweight",new Vector3(2.139f,1.298f,-.429f));
        Box(stone,new Vector3(2.139f,2.009f,-.312f),new Vector3(.057f,1.513f,.095f),brass);
        Box(weight,default,new Vector3(.231f,.411f,.219f),Art.GoldRelief("TwinDoors"));
        for(int d=-1;d<=1;d+=2)
            Box(weight,Y*.176f*d,new Vector3(.267f,.044f,.232f),gold);
        spool=Dial(new Vector3(2.139f,2.632f,-.423f),.176f);
        Key(10,"BACK",-1.928f,.742f,.746f,.346f);
        clutch=Key(9,"CLUTCH",.542f,.766f,1.119f,.368f,.12f);
        rope=Key(8,"ROPE",1.797f,.766f,1.084f,.368f,.12f);
    }

    void ShowCapstan(bool animate)
    {
        foreach(var track in tracks)
            track.chain.gameObject.SetActive(S.Index(track.start)>=0&&S.Index(track.end)==S.Index(track.start)+1);
        for(int i=0;i<8;i++)
            Finish(hubs[i],S.Index(i)>=0?green:TreasuryState.Track(S.Last,i)?yellow:brass);
        clutch.text=S.clutch?"ENGAGED":"CLUTCH";
        clutch.color=S.clutch?mint:ivory;
        rope.text=S.rope?"BRACED":"ROPE";
        rope.color=S.rope?mint:ivory;
        if(!animate)drive=S.turns;
    }

    void MoveCapstan(float dt)
    {
        drive=Mathf.MoveTowards(drive,S.turns,1.78f*dt);
        for(int i=0;i<8;i++)
        {
            int idx=S.Index(i);
            float twist=idx<0?0:drive*Radius[0]/Radius[i]*137*(idx%2==0?-1:1);
            if(pressed==i)twist+=Mathf.Sin(impulse*Mathf.PI)*16;
            wheels[i].localRotation=Quaternion.Euler(0,0,twist);
        }
        spool.localRotation=Quaternion.Euler(0,0,drive*198);
        weight.localPosition=new Vector3(2.139f,1.298f+.316f*drive,-.429f);
    }
}
