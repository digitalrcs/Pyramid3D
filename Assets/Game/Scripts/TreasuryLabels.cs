using UnityEngine;

internal sealed partial class TreasuryArt
{
    static readonly string[] Colours = { "Amber", "Blue", "Pearl" };
    static readonly string[] Masks = { "Disc", "Crescent", "Star" };
    static readonly string[] Tools = { "Key", "Lens", "Star" };
    static readonly string[] Sizes = { "small", "medium", "large" };
    static readonly string[] Servants = { "I", "II", "III", "IV" };
    static readonly string[] Actions = { "Lift", "Lay", "Take", "Seat", "Throw", "Pull", "Return" };
    static readonly string[] Sides = { "left", "centre", "right" };
    static readonly string[] Wheels = { "Turn the crank", "Large wheel", "Small wheel", "Reverse gear", "Stop", "Sliding wheel", "Idler", "Door wheel" };
    internal static bool Fault(TrialResult r) => r is TrialResult.Gap or TrialResult.Clash or TrialResult.EmptyHands or TrialResult.Alone
        or TrialResult.Overrun or TrialResult.WrongStation or TrialResult.Busy or TrialResult.TooBig or TrialResult.TooSmall
        or TrialResult.WrongSocket or TrialResult.NeedPin or TrialResult.DarkEye or TrialResult.BrokenSign or TrialResult.OffTrack
        or TrialResult.Derail or TrialResult.Weak or TrialResult.Reverse or TrialResult.Neutral or TrialResult.DeadEnd or TrialResult.Limit;
    internal string Prompt(int id)
    {
        switch(P.Floor)
        {
            case 1: return id == 0 ? "Lamp   /   Switch to " + Colours[(S.lamp+1)%3] :
                id == 1 ? "Mirror   /   Aim " + Sides[(S.Lit+1)%3] : "Vane   /   Cast a " + Masks[(S.mask+1)%3];
            case 2:
                if (id < 7) return (P.armed < 0 ? "Choose a REC drum first    /    " : "Record    /    ") + Actions[id];
                if (id < 14) return (P.armed == id-10 ? P.stroke>0 ? "Keep single action on " : "Cancel recording on " : "Record drum ") + Servants[id-10];
                if (id < 24) return "Set drum " + Servants[id-20] + " to start on beat " + ((S.offset[id-20]+1)%6+1);
                if (id < 34) return "Clear drum " + Servants[id-30];
                return P.replay ? "Stop performance" : "Run two laps";
            case 3:
                if (id < 3) return (P.holding==id?"Set down ":"Select ") + Tools[id] + "   /   " + Sizes[S.size[id]];
                if (id < 5) return (id == 3 ? "Shrink" : "Grow") + (P.holding<0 ? " a selected piece" : " the " + Tools[P.holding]);
                return id == 5 ? "Fit the key in the axle" : id == 6 ? "Fit the beacon lens" : "Crown the little harbour";
            case 4: return id==3 ? "Ask the Eye to judge the handles" :
                ((S.raised & (1 << id)) != 0 ? "Lower " : "Raise ") + Sides[id] + " handle";
            case 5: return id switch
            {
                8 => S.rope ? "Loosen the rope" : "Tighten the rope", 9 => S.clutch ? "Release the clutch" : "Engage the clutch",
                10 => "Remove the last span", _ => Wheels[id] + (S.Index(id) > 0 ? "   /   Backtrack" : "")
            };
            default: return "";
        }
    }
    internal string Feedback()
    {
        if (P.result == TrialResult.Star) return "The harbour shines    +45 copper";
        if (S.released && (P.Floor != 3 || S.star)) return S.claimed ? "Sun seal collected" : "Treasury open    /    Follow the passage on the left";
        if (P.result == TrialResult.EmptyHands && P.Floor==3) return "Choose a piece on the lower shelf";
        if (P.result == TrialResult.EmptyHands && !P.replay && P.agent < 0) return "Choose REC before pressing an action";
        string error = P.result switch
        {
            TrialResult.Gap => "No action on beat " + (P.beat+1) + ". Move a start beat.",
            TrialResult.Clash => "Two hands on beat " + (P.beat+1) + ". Move a start beat.",
            TrialResult.EmptyHands => "One servant must carry the ball until it rests.",
            TrialResult.Alone => "Record at least two servants",
            TrialResult.WrongStation => "Wrong action on beat " + (P.beat+1) + ". Check the relay.",
            TrialResult.Overrun => "A drum runs past the last beat.",
            TrialResult.Busy => P.replay ? "Stop the run to edit a drum" : "Finish the current drum first",
            TrialResult.NeedPin => "The key must turn the axle first",
            TrialResult.Limit => "This piece cannot change any further in that bowl",
            TrialResult.TooBig => "Too large. Try the shrinking bowl.",
            TrialResult.TooSmall => "Too small. Try the growing bowl.",
            TrialResult.WrongSocket => "That piece belongs in another socket",
            TrialResult.BrokenSign => "The arrows and handles disagree",
            TrialResult.DarkEye => "Stand on the lit ring and aim at the eye",
            TrialResult.DeadEnd => "The stop locks the chain. Back up.",
            TrialResult.OffTrack => "No track from the last wheel",
            TrialResult.Derail => "The slider slipped. Tighten the rope.",
            TrialResult.Weak => "The small wheel cannot lift the weight",
            TrialResult.Reverse => "Reverse is lowering the weight",
            TrialResult.Neutral => "Engage the clutch to wind the drum",
            TrialResult.Slack when P.last==0 => "Loop the chain through the idler to the door",
            _ => null
        };
        if (error != null) return error;
        switch (P.Floor)
        {
            case 1: return Colours[S.lamp] + "   /   " + Masks[S.mask] + "   /   " + Sides[S.Lit] + "      •      " + S.seals + " of 3 sealed";
            case 2:
                if (P.replay) return "Lap " + (P.laps+1) + " of 2     /     Beat " + (P.beat+1) + "     /     " + Actions[P.action-1];
                if (P.armed >= 0) return "Drum " + Servants[P.armed] + (P.stroke>0 ? "    /    Choose action two or tap REC to finish" : "    /    Choose two actions in order");
                return "Set START and REC on each drum. RUN two clean laps.";
            case 3:
                if (P.holding>=0) return Tools[P.holding] + "    /    " + Sizes[S.size[P.holding]] + "    /    Select a bowl or a socket";
                return S.released ? "Treasury open    /    A tiny star still fits the harbour" :
                    S.socket==1 ? "The axle turns. Fit the lens." : "Select a piece, resize it, then fit it";
            case 4: return "Stand on the " + Sides[room.Ring] + " ring    /    " + S.seals + " of 3 bolts drawn";
            case 5: return S.Last==7 ? "Door connected    /    " + S.turns + " of 3 turns" : "Follow the tracks from the crank    /    " + S.links + " spans";
        }
        return "";
    }
}
