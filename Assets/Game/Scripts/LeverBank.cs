using UnityEngine;

// Progress belongs to this room, independent of the menu-driven bell,
// mirror dial and niches. Only the solved flag persists across a save.
internal sealed class LeverBank : MonoBehaviour
{
    internal readonly Interactable[] handles = new Interactable[3];
    readonly Renderer[] indicators = new Renderer[3];
    internal PuzzleData Puzzle { get; private set; }
    internal int Progress { get; private set; }
    internal bool Open => Progress == handles.Length;
    float reset;
    int failed = -1;

    internal void Fit(PuzzleData puzzle, int index, GameObject lever)
    {
        Puzzle = puzzle;
        var grip = lever.AddComponent<BoxCollider>();
        grip.center = Vector3.up * .75f;
        grip.size = new Vector3(.36f, 1.06f,.35f);
        var use = handles[index] = lever.AddComponent<Interactable>();
        use.kind = InteractKind.Hotspot;
        use.hotspotId = puzzle.hotspot;
        use.lever = index;
        use.label = puzzle.options[index];
        var p = lever.transform.localPosition;
        var stud = Shapes.Part(PrimitiveType.Cylinder,"Lock indicator",transform,
            new Vector3(p.x,.66f,.344f),new Vector3(.16f,.022f,.16f),Art.Bronze());
        indicators[index] = stud.GetComponent<Renderer>();
    }

    bool Down(int i)
    {
        for(int j=0; j<Progress; ++j)
            if (Puzzle.answer[j] == Puzzle.options[i]) return true;
        return false;
    }

    internal void Show(int count, int wrong = -1)
    {
        if ((uint)count > handles.Length || wrong < -1 || wrong >= handles.Length) return;
        Progress = count;
        failed = wrong;
        reset = wrong >= 0 ? .28f : 0;
        for (int i=0; i<handles.Length; ++i)
            indicators[i].sharedMaterial = Down(i) ? Art.Glow(new Color(.29f,1f,.73f),1.6f) : Art.Bronze();
    }

    internal string Prompt(int i) => Open ? "The three levers are locked" :
        "Pull " + handles[i].label.ToLowerInvariant() + "    " + Progress + " / 3";

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !Coop.Active && game.Paused) return;
        reset = Mathf.Max(0,reset-Time.deltaTime);
        for(int i=0;i<handles.Length;++i)
        {
            var pivot = handles[i].transform;
            var target = Quaternion.Euler(Down(i) || reset>0 && i==failed ? 47 : -35,0,0);
            pivot.localRotation = Quaternion.RotateTowards(pivot.localRotation,target,340*Time.deltaTime);
        }
    }
}

public partial class GameController
{
    // The host orders simultaneous pulls. The final step uses the existing
    // puzzle flag and reward path. Earlier pulls cost nothing and never pause.
    internal void PullLever(int level, int index, bool remote = false)
    {
        var bank = View?.levers;
        if (!bank || State.level != level || (uint)index >= bank.handles.Length || bank.Open ||
            State.flags.Contains(bank.Puzzle.flag) || !State.FlagsSet(bank.Puzzle.requires)) return;
        if (remote)
        {
            if (!Coop.IsHost || !Coop.Active || !Coop.Partner || Coop.Partner.Fallen ||
                (Coop.Partner.transform.position-bank.handles[index].transform.position).sqrMagnitude > 36) return;
        }
        else if (Coop.Active && Coop.IsClient)
        {
            Coop.Send("PULL",level,index);
            return;
        }
        var puzzle = bank.Puzzle;
        var pick = puzzle.options[index];
        bool right = pick == puzzle.answer[bank.Progress];
        int progress = right ? bank.Progress+1 : 0;
        int wrong = right ? -1 : index;
        DisplayPull(level,progress,wrong);
        if (Coop.Active) Coop.Send("LEVERS",level,progress,wrong);
        if (bank.Open) SolvePuzzle(puzzle);
    }

    internal void DisplayPull(int level, int progress, int wrong)
    {
        var bank = View?.levers;
        if (State.level!=level || !bank || bank.Open || (uint)progress > 3 || wrong < -1 || wrong > 2) return;
        bank.Show(progress,wrong);
        int index = wrong >= 0 ? wrong : progress>0 ? System.Array.IndexOf(bank.Puzzle.options,bank.Puzzle.answer[progress-1]) : -1;
        if (index<0) return;
        var point = bank.handles[index].transform.position;
        Sound.PlayAt(wrong>=0 ? "door_grind" : "dial_click",point,.56f,.06f);
        if ((Player.transform.position-point).sqrMagnitude > 14*14) return;
        if (wrong >= 0) Say("The weights reset. Try the order carved in the hall.",true);
        else if (!bank.Open) Say(bank.Puzzle.options[index] + " locked    " + progress + " / 3");
    }
}
