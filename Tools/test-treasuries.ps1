# Uses the production rule code without touching any game saves. Run with pwsh 7+.
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw -LiteralPath "$PSScriptRoot/../Assets/Game/Scripts/TreasuryState.cs"
$tests = @'
public static class TreasuryTests
{
    static int checks;
    static void Check(bool ok,string label)
    {
        if(!ok)throw new InvalidOperationException(label);
        checks++;
    }
    static TreasuryPlay New(int floor,bool hard=false)=>new TreasuryPlay(new TreasuryState{floor=floor},hard);
    static void Do(TreasuryPlay p, params int[] ids)
    {
        foreach(int id in ids)
        {
            p.Tick(.18f);
            Check(p.Press(id)&&p.Valid(p.Floor),"input or snapshot "+p.Floor+" / "+id+" / "+p.result);
        }
    }
    static void Reward(TreasuryPlay p)
    {
        Check(p.state.released&&!p.state.claimed,"no unlock "+p.Floor);
        Do(p,90);
        Check(!p.Press(90)&&p.state.claimed,"double claim");
    }
    static void RunClock(TreasuryPlay p,int period)
    {
        Do(p,40);
        Check(p.replay,"did not run");
        for(int j=0;j<2;j++)for(int i=0;i<period;i++)
        {
            Check(!p.state.released&&p.beat==i&&p.laps==j,"beat mismatch "+i);
            Check(p.Tick(p.Seconds)&&p.Valid(2),"full beat");
        }
        Reward(p);
    }
    public static int Test()
    {
        for(int i=1;i<=5;i++)
        {
            var v=New(i);
            Check(!v.Press(-1)&&!v.Press(90)&&!v.Press(99),"premature reward");
            v.state.RestoreOpen();
            Check(v.Valid(i)&&!v.Valid(i+1),"legacy flag "+i);
            Reward(v);
        }
        var p=New(1);
        Check(!p.Press(2),"hidden vane");
        Do(p,0,1,1, 0,0,2,2,1,1, 0,0,2,2,1,1);
        Reward(p);
        p=New(2);
        Do(p,10,0);
        Check(p.Press(4)&&p.result==TrialResult.Early,"double tap");
        Check(p.Press(10,1)&&p.result==TrialResult.Busy,"partner overwrite");
        Do(p,4,11,5,6,21,21,10,1);
        for(int i=0;i<26;i++)p.Tick(1);
        Check(p.state.first[0]==1&&p.armed<0&&p.Valid(2),"idle restored previous recording");
        Do(p,40);
        Check(!p.Tick(3,false)&&p.beat==0,"client advanced a beat");
        var restored=new TreasuryPlay(p.state,false);
        Check(!restored.replay&&restored.armed<0&&restored.Valid(2),"restore at rest");
        RunClock(restored,4);
        p=New(2,true);
        Do(p,10,0,1,11,2,3,21,21,12,5,12,22,22,22,22,13,6,13,23,23,23,23,23);
        RunClock(p,6);
        p=New(2);
        Do(p,10,0,10,11,1,11,21,40);
        p.Tick(1.1f);
        Check(!p.replay&&p.result==TrialResult.EmptyHands,"split lift and lay");
        Do(p,21,40);p.Tick(1.1f);
        Check(!p.replay&&p.result==TrialResult.Gap,"missing beat");
        Do(p,21,21,21,21,40);
        Check(!p.replay&&p.result==TrialResult.Clash,"overlapping beats");
        p=New(3);
        Do(p,1,4,6);
        Check(p.result==TrialResult.NeedPin,"lens before pin");
        Do(p,0,5);
        Check(p.result==TrialResult.TooBig&&p.holding==0,"oversized pin lost");
        Do(p,3,5,1,6);
        Reward(p);
        Do(p,2,3,3,7);
        Check(p.state.star&&!p.Press(7),"star double payment");
        foreach(bool legend in new[]{false,true})
        {
            p=New(4,legend);
            foreach(int mask in legend?new[]{3,4,6}:new[]{5,2,3})
            {
                for(int i=0;i<3;i++)if(((p.state.raised^mask)&1<<i)!=0)Do(p,i);
                Do(p,3);
                Check(p.result==TrialResult.DarkEye,"no gaze");
                Check(p.Press(3,0,true)&&p.Valid(4),"aligned gaze");
            }
            Reward(p);
        }
        p=New(5);
        Do(p,2,4,0);
        Check(p.result==TrialResult.DeadEnd,"dead end");
        Do(p,10,10,1,5,6,7,0);
        Check(p.state.Last==5&&p.result==TrialResult.Derail,"loose rope");
        Do(p,6,7,8,9,0,0,0);
        Reward(p);
        p=New(5);p.state.links=1;p.state.chain[0]=7;
        Check(!p.Valid(5),"invalid link");
        return checks;
    }
}
'@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $tests)
Write-Output "Treasury state checks passed: $([TreasuryTests]::Test())"
