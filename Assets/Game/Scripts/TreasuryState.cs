using System;

// The room owns one mechanism. Only committed actions and already paid prizes
// go in the expedition. A recording or a performance always loads at rest.
// These rules follow our five Pyramid VR treasuries, with deliberate desktop
// recording instead of a controller gesture and a timed second stroke.
[Serializable]
public sealed class TreasuryState
{
    public const string Flag="levers-open";
    public const int Prize=90;
    public int floor;
    public bool released,claimed;
    public int seals, lamp, bearing=1, mask;
    public int[] first=new int[4], second=new int[4], offset=new int[4];
    public int[] size={2,0,2};
    public int socket;
    public bool star;
    public int raised;
    public int[] chain=new int[7];
    public int links;
    public bool rope, clutch;
    public int turns;
    public static bool Replaces(int level)=>level>=1&&level<=5;
    public void RestoreOpen()
    {
        released=true;
        switch(floor)
        {
            case 1:seals=3;lamp=2;mask=1;bearing=1;break;
            case 3:socket=3;size[0]=size[1]=1;break;
            case 4:seals=3;break;
            case 5:links=4;chain[0]=1;chain[1]=5;chain[2]=6;chain[3]=7;rope=clutch=true;turns=3;break;
        }
    }
    public int Lit=>(bearing+mask)%3;
    public static int Colour(int target)=>target==0?1:target==1?0:2;
    public static int Shape(int target)=>target==0?0:target==1?2:1;
    public static int Witness(int stage,bool legend)=>legend?(stage==0?2:stage==1?0:1):(stage==0?0:stage==1?2:1);
    public static int Pattern(int stage,bool legend)=>legend?(stage==0?3:stage==1?4:6):(stage==0?5:stage==1?2:3);
    public int Last=>links==0?0:chain[links-1];
    public int Index(int wheel)
    {
        if(wheel==0)return 0;
        for(int i=0;i<links;i++)if(chain[i]==wheel)return i+1;
        return -1;
    }
    // The same directed graph drives the bronze guide tracks and the ratchet.
    public static bool Track(int a,int b)=>a switch
    {
        0=>b is 1 or 2, 1=>b is 3 or 5, 2=>b is 4 or 5,
        3=>b==5, 5=>b is 6 or 7, 6=>b==7, _=>false
    };
    public bool GoodDrive=>Last==7&&Index(1)>0&&Index(3)<0&&Index(6)>0&&rope&&clutch;
    static bool Range(int[] values,int n,int max)
    {
        if(values==null||values.Length!=n)return false;
        foreach(int x in values)if((uint)x>(uint)max)return false;
        return true;
    }
    public bool Valid(int level)
    {
        if(floor!=level||!Replaces(floor)||claimed&&!released||(uint)seals>3||
            (uint)lamp>2||(uint)bearing>2||(uint)mask>2||(uint)raised>7||
            !Range(size,3,2)||(uint)socket>3||!Range(first,4,7)||!Range(second,4,7)||
            !Range(offset,4,5)||!Range(chain,7,7)||(uint)links>7||(uint)turns>3)return false;
        if(floor is 1 or 4&&released!=(seals==3)||floor==3&&(socket==2||released!=(socket==3))||
            floor==5&&released!=(turns==3))return false;
        for (int i=0;i<4;i++)
            if (first[i]==0 && second[i]!=0) return false;
        for(int i=0;i<links;i++)if(!Track(i==0?0:chain[i-1],chain[i]))return false;
        if(turns!=0&&!GoodDrive)return false;
        if((socket&1)!=0&&size[0]!=1||(socket&2)!=0&&size[1]!=1||star&&size[2]!=0)return false;
        return true;
    }
}

internal enum TrialResult
{
    Rest, Moved, Locked, Shutter, Miss, WrongLight, WrongMask, Latched, Open,
    Armed, Listening, Early, Recorded, Cleared, Shifted, Playing, Handoff, Loop,
    Gap, Clash, EmptyHands, WrongStation, Overrun, ShortCast, Alone, Busy,
    Lifted, Shrunk, Grown, Limit, TooBig, TooSmall, WrongSocket, NeedPin, Socket, Star,
    DarkEye, BrokenSign, Routed, Back, DeadEnd, OffTrack, Crossed, Slack, Derail,
    Weak, Reverse, Neutral, Tight, Engaged, Turned, Paid
}

// Interaction IDs stay local to one mechanism. The host receives physical
// target numbers only. A guest cannot request a solve or transmit a pattern.
[Serializable]
internal sealed partial class TreasuryPlay
{
    public TreasuryState state;
    public TrialResult result;
    public int revision, last=-1, hand, holding=-1;
    public bool legend;
    public int Floor=>state.floor;
    public const int Extra=45, Purse=35;
    public TreasuryPlay(TreasuryState saved, bool hard)
    {
        state = saved;
        legend = hard;
    }
    public bool Valid(int level)=>state!=null&&state.Valid(level)&&revision>=0&&
        (uint)result<=(uint)TrialResult.Paid&&last>=-1&&last<=TreasuryState.Prize&&
        (uint)hand<=1&&holding>=-1&&holding<=2&&ValidClock();
    public bool Available(int id)
    {
        if(id==TreasuryState.Prize)return state.released&&!state.claimed;
        if(state.released&&Floor!=3)return false;
        return Floor switch
        {
            1=>id==0||id==1||id==2&&state.seals>0,
            2=>(uint)id<7||id>=10&&id<14||id>=20&&id<24||id>=30&&id<34||id==40,
            3=>id switch
            {
                0 or 1=>(state.socket&(1<<id))==0,
                2 or 7=>!state.star,
                3 or 4=>!state.released||!state.star,
                5 or 6=>!state.released,
                _=>false
            },
            4=>(uint)id<=3,
            5=>(uint)id<=10,
            _=>false
        };
    }
    public bool Press(int id,int actor=0,bool sight=false)
    {
        if(!Available(id)||(uint)actor>1)return false;
        hand=actor;last=id;
        if(id==TreasuryState.Prize){state.claimed=true;result=TrialResult.Paid;}
        else result=Floor switch
        {
            1=>Light(id),2=>Clock(id,actor),3=>Scale(id),
            4=>Sight(id,sight),5=>Drive(id),_=>TrialResult.Rest
        };
        revision++;
        return true;
    }
    TrialResult Open(){state.released=true;return TrialResult.Open;}
    TrialResult Light(int id)
    {
        var s=state;
        if(id==0)s.lamp=(s.lamp+1)%3;
        else if(id==1)s.bearing=(s.bearing+1)%3;
        else s.mask=(s.mask+1)%3;
        if(s.Lit!=s.seals)return TrialResult.Miss;
        if(s.lamp!=TreasuryState.Colour(s.seals))return TrialResult.WrongLight;
        if(s.mask!=TreasuryState.Shape(s.seals))return TrialResult.WrongMask;
        return ++s.seals==3?Open():TrialResult.Latched;
    }
    TrialResult Scale(int id)
    {
        var s=state;
        if(id<3)
        {
            holding=holding==id?-1:id;
            return holding==-1?TrialResult.Moved:TrialResult.Lifted;
        }
        if(holding<0)return TrialResult.EmptyHands;
        if(id==3||id==4)
        {
            int d=id==3?-1:1;
            int next=s.size[holding]+d;
            if((uint)next>2)return TrialResult.Limit;
            s.size[holding]=next;
            return d<0?TrialResult.Shrunk:TrialResult.Grown;
        }
        if(id-5!=holding)return TrialResult.WrongSocket;
        int fit=holding==2?0:1;
        if(s.size[holding]!=fit)return s.size[holding]<fit?TrialResult.TooSmall:TrialResult.TooBig;
        if(holding==2){s.star=true;holding=-1;return TrialResult.Star;}
        if(holding==1&&(s.socket&1)==0)return TrialResult.NeedPin;
        s.socket|=1<<holding;holding=-1;
        return s.socket==3?Open():TrialResult.Socket;
    }
    TrialResult Sight(int id,bool aligned)
    {
        if(id<3){state.raised^=1<<id;return TrialResult.Moved;}
        if(!aligned)return TrialResult.DarkEye;
        if(state.raised!=TreasuryState.Pattern(state.seals,legend))return TrialResult.BrokenSign;
        return ++state.seals==3?Open():TrialResult.Latched;
    }
    TrialResult Drive(int id)
    {
        var s=state;
        if(id==0)
        {
            if(s.Last==4)return TrialResult.DeadEnd;
            if(s.Last!=7)return TrialResult.Slack;
            if(s.Index(6)<0)return TrialResult.Slack;
            if(!s.rope)
            {
                s.links=s.Index(5);s.turns=0;
                return TrialResult.Derail;
            }
            if(!s.clutch)return TrialResult.Neutral;
            if(s.Index(3)>0)return TrialResult.Reverse;
            if(s.Index(1)<0)return TrialResult.Weak;
            return ++s.turns==3?Open():TrialResult.Turned;
        }
        if(id==8){s.turns=0;s.rope=!s.rope;return s.rope?TrialResult.Tight:TrialResult.Slack;}
        if(id==9){s.turns=0;s.clutch=!s.clutch;return s.clutch?TrialResult.Engaged:TrialResult.Neutral;}
        if(id==10){s.turns=0;s.links=Math.Max(0,s.links-1);return TrialResult.Back;}
        int previous=s.Index(id);
        if(previous>0)
        {
            s.turns=0;s.links=previous==s.links?previous-1:previous;
            return TrialResult.Back;
        }
        if(!TreasuryState.Track(s.Last,id))return TrialResult.OffTrack;
        s.chain[s.links++]=id;s.turns=0;
        return id==4?TrialResult.DeadEnd:TrialResult.Routed;
    }
}
internal sealed partial class TreasuryPlay
{
    // A drum holds two consecutive beats. An empty second beat is a
    // one-stroke helper. Offset sets the cam's start on the master wheel.
    public const int Lift=1, SetDown=2, Take=3, Seat=4, Throw=5, Pull=6, Return=7;
    public int armed=-1,owner=-1,stroke;
    public int beat, action, agent=-1, period=6, laps;
    public float elapsed;
    public bool replay;
    public float Seconds=>legend?.78f:1.02f;
    const float IdleLimit=25;
    public bool CanRecordNext=>armed>=0&&stroke!=0&&elapsed>=.14f&&elapsed<IdleLimit;
    public float Fraction=>Math.Min(1,elapsed/Seconds);
    public int Helpers
    {
        get{int n=0;foreach(int a in state.first)if(a!=0)n++;return n;}
    }
    bool ValidClock()=>armed>=-1&&armed<=3&&owner>=-1&&owner<=1&&(uint)stroke<=7&&
        (uint)beat<6&&(uint)action<=7&&agent>=-1&&agent<=3&&period is 4 or 6&&
        (uint)laps<=2&&float.IsFinite(elapsed)&&elapsed>=0&&elapsed<=(armed>=0?IdleLimit:5)&&
        (armed>=0?owner>=0:owner==-1&&stroke==0)&&
        (result!=TrialResult.Armed||armed>=0)&&
        (!replay||Floor==2&&!state.released&&armed==-1&&agent>=0&&action>0&&beat<period&&laps<2);
    void Disarm(){armed=owner=-1;elapsed=0;stroke=0;}
    TrialResult SaveDrum(int tail)
    {
        state.first[armed]=stroke;state.second[armed]=tail;
        agent=armed;Disarm();
        return TrialResult.Recorded;
    }
    TrialResult Clock(int id,int actor)
    {
        if(replay)
        {
            if(id!=40)return TrialResult.Busy;
            replay=false;elapsed=0;beat=laps=action=0;agent=-1;
            return TrialResult.Rest;
        }
        if(armed>=0&&actor!=owner)return TrialResult.Busy;
        if (armed>=0 && id==30+armed) Disarm();
        if(id>=10&&id<14)
        {
            int which=id-10;
            if(armed==which)
            {
                if(stroke!=0)return SaveDrum(0);
                Disarm();return TrialResult.Rest;
            }
            // Re-arming never erases a working drum until the replacement is cut.
            if(armed>=0&&stroke!=0)return TrialResult.Busy;
            Disarm();armed=which;owner=actor;agent=-1;action=beat=laps=0;
            return TrialResult.Armed;
        }
        if(armed>=0)
        {
            if(id>=7)return TrialResult.Busy;
            if(stroke==0)
            {
                action=stroke=id+1;agent=armed;elapsed=0;
                return TrialResult.Listening;
            }
            // Debounce a single physical press, then allow time to aim at any key.
            if(!CanRecordNext)return TrialResult.Early;
            action=id+1;
            return SaveDrum(action);
        }
        if(id>=20&&id<24)
        {
            int i=id-20;state.offset[i]=(state.offset[i]+1)%6;
            return TrialResult.Shifted;
        }
        if(id>=30&&id<34)
        {
            int i=id-30;state.first[i]=state.second[i]=state.offset[i]=0;
            action=0;agent=-1;
            return TrialResult.Cleared;
        }
        if(id!=40)return TrialResult.EmptyHands;
        if(Helpers<2)return TrialResult.Alone;
        replay=true;elapsed=0;beat=laps=action=0;agent=-1;
        period=At(1,out _)==Throw?4:6;
        for(int i=0;i<4;i++)
        {
            if(state.first[i]==0)continue;
            if(state.offset[i]+(state.second[i]==0?1:2)>period)
                return Fail(TrialResult.Overrun);
        }
        return BeginBeat();
    }
    // Resolving all tracks before reading a socket means hand-offs do not
    // depend on which helper was created first, even across a long frame.
    int At(int slot,out int player)
    {
        int value=0;player=-1;
        for(int i=0;i<4;i++)
        {
            int local=slot-state.offset[i];
            int a=local==0?state.first[i]:local==1?state.second[i]:0;
            if(a==0)continue;
            if(value!=0){player=-1;return -1;}
            value=a;player=i;
        }
        return value;
    }
    TrialResult Fail(TrialResult why){replay=false;elapsed=0;return why;}
    TrialResult BeginBeat()
    {
        int a=At(beat,out int who);
        int prior=agent;agent=who;action=Math.Max(0,a);
        if(a==-1)return Fail(TrialResult.Clash);
        if(a==0)return Fail(TrialResult.Gap);
        // The ball may change hands only while it rests on a tray or in
        // the basket. The direct throw bypasses two transfer stations.
        int required=beat switch
        {
            0=>Lift,1=>period==4?Throw:SetDown,
            2 when period==6=>Take,3 when period==6=>Seat,
            _=>beat==period-2?Pull:Return
        };
        if(a!=required)return Fail(TrialResult.WrongStation);
        if((a is SetDown or Seat or Throw)&&prior!=who)return Fail(TrialResult.EmptyHands);
        return laps>0&&beat==0?TrialResult.Loop:TrialResult.Handoff;
    }
    // Returns true on an authoritative transition only. A client may
    // interpolate the travelling piece but never completes the mechanism.
    public void StopRecording()
    {
        Disarm();
        result=TrialResult.Rest;
        action=0;
        agent=-1;
        revision++;
    }

    public bool Tick(float dt,bool authority=true)
    {
        if(Floor!=2||(!replay&&armed<0)||dt<=0||!float.IsFinite(dt))return false;
        if(!replay)
        {
            // Give a partner the recorder back after an abandoned arm.
            // Never replace a saved take without a first gesture.
            if(!authority){elapsed=Math.Min(IdleLimit,elapsed+dt);return false;}
            elapsed+=Math.Min(4,dt);
            if(elapsed<IdleLimit)return false;
            StopRecording();return true;
        }
        elapsed+=Math.Min(4,dt);
        if(!authority){elapsed=Math.Min(elapsed,Seconds);return false;}
        bool changed=false;
        while(replay&&elapsed>=Seconds)
        {
            elapsed-=Seconds;changed=true;revision++;
            if(++beat==period)
            {
                beat=0;laps++;
                if(laps==2)
                {
                    replay=false;elapsed=0;action=0;agent=-1;result=Open();break;
                }
            }
            result=BeginBeat();
        }
        return changed;
    }
}
