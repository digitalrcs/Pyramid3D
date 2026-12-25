using UnityEngine;

internal sealed partial class TreasuryArt
{
    readonly Transform[] rings=new Transform[3], bolts=new Transform[3], bars=new Transform[3],
        rearArrows=new Transform[3], nearArrows=new Transform[3];
    Transform pupil;
    bool aligned;

    void BuildWitnesses()
    {
        for(int i=0;i<3;i++)
        {
            float x=(i-1)*1.462f;
            var p=room.transform.InverseTransformPoint(room.Station(i))+Y*.035f;
            var inlay=Rim(stone,p,.712f,.078f,gold,.028f);
            inlay.localRotation=Quaternion.Euler(90,0,0);
            rings[i]=Rim(face,p+Y*.009f,.601f,.094f,brass,.027f);
            rings[i].localRotation=inlay.localRotation;
            for(int j=0;j<=i;j++)
                Box(stone,p+new Vector3((j-i*.5f)*.125f,.012f,0),new Vector3(.068f,.033f,.49f),gold);
            var a=new Vector3(x,2.422f,-.336f);
            Rim(stone,a,.401f,.041f,gold,.038f);
            Rim(stone,a,.459f,.019f,blue);
            rearArrows[i]=Root(face,"Shaft",a-Z*.07f);
            nearArrows[i]=Root(face,"Point",default);
            Rod(rearArrows[i],-Y*.278f,Y*.061f,.041f,gold);
            for(int d=-1;d<=1;d+=2)
                Rod(nearArrows[i],new Vector3(d*.158f,.105f,0),Y*.282f,.04f,green);
            Rod(nearArrows[i],Y*.061f,Y*.254f,.041f,green);
            bolts[i]=Gem(face,new Vector3(x+.513f,2.46f,-.39f),.071f,brass);
            Box(stone,new Vector3(x,1.067f,-.364f),new Vector3(.419f,.961f,.146f),brass);
            Box(stone,new Vector3(x,1.067f,-.454f),new Vector3(.245f,.859f,.082f),night);
            var pivot=bars[i]=Root(face,"Lever",new Vector3(x,1.068f,-.495f));
            Rod(pivot,default,-.45f*Z,.063f,gold);
            Rod(pivot,new Vector3(-.184f,0,-.441f),new Vector3(.184f,0,-.441f),.092f,blue);
            for(int d=-1;d<=1;d+=2)
            {
                Gem(pivot,new Vector3(d*.18f,0,-.441f),.062f,gold,1);
                Gem(stone,new Vector3(x+.277f*d,1.068f,-.365f),.046f,gold);
            }
            TreasuryBronze.Bake(pivot,owned);
            Hit(i,x,1.069f,.74f,.933f,-.911f);
        }
        var eye=new Vector3(0,1.774f,-.449f);
        for(int d=-1;d<=1;d+=2)
            for(int j=0;j<14;j++)
            {
                Vector3 Curve(int k) => eye+new Vector3((k-7)*.071f,d*Mathf.Sin(k*Mathf.PI/14)*.187f,0);
                Rod(stone,Curve(j),Curve(j+1),.035f,gold);
            }
        Gem(stone,eye,.152f,blue);
        pupil=Gem(face,eye-Z*.091f,.088f,green);
        Hit(3,0,eye.y,1.043f,.444f,-.738f);
        Words("JUDGE",.948f,eye.y,.113f);
    }
    void ShowWitnesses(bool animate)
    {
        int mask=TreasuryState.Pattern(S.seals,P.legend);
        for(int i=0;i<3;i++)
        {
            Finish(rings[i],S.released||room.Ring==i?green:brass);
            Finish(bolts[i],i<S.seals?green:brass);
            var roll=Quaternion.Euler(0,0,(mask&(1<<i))!=0?0:180);
            nearArrows[i].localRotation=rearArrows[i].localRotation=roll;
            if(!animate)bars[i].localRotation=Bar(i);
        }
    }
    Quaternion Bar(int i)=>Quaternion.Euler((S.raised&(1<<i))!=0?53:-53,0,0);
    void MoveWitnesses(PlayerController player,float dt)
    {
        if(!player.view)return;
        // Project the missing halves onto a second plane, from the correct
        // witness station at the actual camera height. Keep the shoulder offset
        // in third person. Off the ring parallax pulls the inscription apart.
        Vector3 feet=player.transform.position;
        var eye=face.InverseTransformPoint(room.Station(room.Ring)+player.view.transform.position-feet);
        bool lined=room.Aligned(feet);
        if(lined)eye=face.InverseTransformPoint(player.view.transform.position);
        if(aligned!=lined || !S.released && P.result!=TrialResult.BrokenSign && P.result!=TrialResult.DarkEye &&
            lined && line.color!=mint)
        {
            aligned=lined;
            Finish(pupil,lined||S.released?green:blue);
            if(!S.released)
            {
                line.color=aligned?mint:ivory;
                line.text=aligned?"Match the arrows, then press the eye":Feedback();
            }
        }
        for(int i=0;i<3;i++)
        {
            bars[i].localRotation=Quaternion.RotateTowards(bars[i].localRotation,Bar(i),350*dt);
            Vector3 p=rearArrows[i].localPosition;
            float ratio=Mathf.Clamp((-1.286f-eye.z)/Mathf.Max(.4f,p.z-eye.z),.45f,.91f);
            nearArrows[i].localPosition=Vector3.Lerp(eye,p,ratio);
            nearArrows[i].localScale=Vector3.one*ratio;
        }
    }
}
