using UnityEngine;
using UnityEngine.UI;

internal sealed partial class TreasuryArt
{
    readonly Text[] records=new Text[4],startLabels=new Text[4],recordLabels=new Text[4];
    readonly Transform[] beatMarks=new Transform[6], helpers=new Transform[4], drums=new Transform[4];
    readonly Text[] notes=new Text[7];
    Text run;
    Transform ball;
    static float Post(int i) => (i-1.5f)*1.138f;

    void BuildHours()
    {
        for(int i=0;i<6;i++)
        {
            var at=new Vector3((i-2.5f)*.448f,2.77f,-.353f);
            Disc(stone,at,.116f,gold,.052f);
            beatMarks[i]=Disc(face,at-Z*.052f,.093f,blue,.037f);
            Words((i+1).ToString(),at.x,at.y,.114f,-.458f);
        }
        // Four articulated gilded jackals with striped collars, high ears
        // and a flail pinned to each shoulder.
        for(int i=0;i<4;i++)
        {
            float x=Post(i);
            var body=Root(stone,"Hoursmith",new Vector3(x,2.22f,-.349f));
            Disc(body,default,.308f,gold,.105f);
            Disc(body,-.072f*Z,.283f,blue);
            for(int j=0;j<3;j++)
                Rim(body,-.096f*Z,.265f-.041f*j,.031f,j==1?faience:gold);
            Gem(body,Y*.039f-Z*.165f,.182f,night,.98f);
            for(int d=-1;d<=1;d+=2)
            {
                Part(body,PrimitiveType.Sphere,new Vector3(d*.103f,.248f,-.195f),new Vector3(.088f,.306f,.105f),night,d*-9);
                Gem(body,new Vector3(d*.077f,.248f,-.243f),.027f,gold);
                Box(body,new Vector3(d*.084f,.078f,-.319f),new Vector3(.084f,.025f,.023f),gold,d*16);
                Gem(body,new Vector3(d*.082f,.052f,-.324f),.019f,green);
            }
            Part(body,PrimitiveType.Sphere,new Vector3(0,-.013f,-.356f),new Vector3(.162f,.132f,.334f),night);
            Box(body,new Vector3(0,-.057f,-.423f),new Vector3(.133f,.015f,.146f),brass);
            Gem(body,Y*.179f-Z*.28f,.043f,faience);
            Words(Servants[i],x-.384f,2.35f,.132f);
            var arm=helpers[i]=Root(face,"Flail",new Vector3(x+.204f,2.112f,-.614f));
            Rod(arm,default,.251f*X,.046f,brass);
            Gem(arm,default,.061f,gold);
            Gem(arm,.251f*X,.055f,gold);
            TreasuryBronze.Bake(arm,owned);
            drums[i]=Dial(new Vector3(x-.335f,1.223f,-.379f),.154f);
            records[i]=Words("Empty",x+.078f,1.22f,.107f);
            recordLabels[i]=Key(10+i,"REC",x-.25f,.846f,.532f,.394f);
            startLabels[i]=Key(20+i,"START 1",x+.223f,.846f,.434f,.394f,.098f);
            Key(30+i,"×",x+.464f,1.224f,.188f,.258f,.143f).color=new Color(1,.51f,.35f);
        }
        for(int j=0;j<7;j++)
            notes[j]=Key(j,Actions[j].ToUpperInvariant(),-2.002f+.564f*j,1.623f,.564f,.379f,.112f);
        run=Key(40,"RUN",1.991f,1.623f,.68f,.403f,.148f);
        Rod(stone,new Vector3(-2.27f,1.846f,-.326f),new Vector3(2.27f,1.846f,-.326f),.031f,gold);
        ball=Gem(face,default,.081f,yellow,1);
    }

    void ShowHours()
    {
        for(int i=0;i<4;i++)
        {
            bool writing=P.armed==i;
            int first=writing?P.stroke:S.first[i],last=writing?0:S.second[i];
            records[i].text=first==0?(writing?"Choose":"Empty"):Actions[first-1]+(last==0?"":"\n"+Actions[last-1]);
            records[i].color=writing||P.replay&&P.agent==i?mint:ivory;
            recordLabels[i].text=writing?first==0?"ARMED":"KEEP":"REC";
            recordLabels[i].color=writing?mint:ivory;
            startLabels[i].text="START "+(S.offset[i]+1);
        }
        for(int i=0;i<6;i++)
            Finish(beatMarks[i],S.released?green:i==P.beat?(Fault(P.result)?red:P.replay?green:brass):blue);
        for(int i=0;i<7;i++)notes[i].color=P.action==i+1?mint:ivory;
        run.text=S.released?"OPEN":P.replay?"STOP":"RUN";
        run.color=P.replay?new Color(1,.65f,.3f):mint;
    }
    void MoveHours()
    {
        float f=P.Fraction;
        for(int i=0;i<4;i++)
        {
            bool active=P.agent==i&&(P.replay||P.armed>=0);
            helpers[i].localRotation=Quaternion.Euler(0,0,-80+(active?112*Mathf.Sin(f*Mathf.PI):0));
            drums[i].localRotation=Quaternion.Euler(0,0,-60*S.offset[i]-(active?f*360:0));
        }
        Vector3 From(int i) => new Vector3(Post(i),1.91f,-.925f);
        Vector3 a=From(0),tray=From(1),basket=From(2),winch=From(3);
        float u=Mathf.SmoothStep(0,1,f);
        ball.localPosition=!P.replay?a:P.action switch
        {
            TreasuryPlay.Lift=>a+Y*.368f*u,
            TreasuryPlay.SetDown=>Vector3.Lerp(a+Y*.368f,tray,u),
            TreasuryPlay.Take=>tray+Y*.324f*u,
            TreasuryPlay.Seat=>Vector3.Lerp(tray+Y*.324f,basket,u),
            TreasuryPlay.Throw=>Vector3.Lerp(a+Y*.368f,basket,u)+Y*(2.03f*u*(1-u)),
            TreasuryPlay.Pull=>Vector3.Lerp(basket,winch,u),
            _=>Vector3.Lerp(winch,a,u)
        };
    }
}
