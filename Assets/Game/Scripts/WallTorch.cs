using UnityEngine;

// Keeping the bowl in the scene while the flame and light are off lets the
// lamp reveal it. The stable room/side key survives saves and co-op joins.
internal sealed class WallTorch : MonoBehaviour
{
    internal const float Dark = .29f;
    internal static readonly Color Cold = new(.4f,.57f,.78f);
    internal static bool Prelit(LevelData level, RoomData room) =>
        room == level.rooms[0] || GrandHall.Is(level,room);
    internal Light Reflected { get; set; }
    internal bool Hanging { get; private set; }
    internal string Flag { get; private set; }
    internal static string Key(string room, string wall) => "torch-" + room + "-" + wall;
    internal static bool LightsRoom(GameState state, string room) =>
        state.flags.Contains(Key(room, "east")) || state.flags.Contains(Key(room, "west")) ||
        state.flags.Contains(Key(room, "north")) || state.flags.Contains(Key(room, "south"));
    internal bool Lit => plume.activeSelf;
    Interactable target;
    GameObject plume;
    Light flame;
    Flicker flicker;
    Renderer bowl;
    Material[] burning;
    float strength, age, contributed;

    internal static void Prepare(Transform mount, string key, GameObject vessel, GameObject plume, Light fire, Flicker flicker, bool hanging = false)
    {
        var torch = mount.gameObject.AddComponent<WallTorch>();
        torch.Flag = key;
        torch.Hanging = hanging;
        torch.plume = plume;
        torch.flame = fire;
        torch.strength = fire.intensity;
        torch.flicker = flicker;
        torch.bowl = vessel.GetComponentInChildren<Renderer>();
        torch.burning = torch.bowl.sharedMaterials;
        var cold = torch.bowl.sharedMaterials;
        cold[3] = Art.Basalt();
        torch.bowl.sharedMaterials = cold;
        var box = mount.gameObject.AddComponent<BoxCollider>();
        box.center = vessel.transform.localPosition + Vector3.down * .12f;
        box.size = new Vector3(.69f, .88f, .58f);
        box.isTrigger = true;
        torch.target = mount.gameObject.AddComponent<Interactable>();
        torch.target.kind = InteractKind.Torch;
        torch.target.label = hanging ? "Unlit brazier" : "Unlit wall torch";
        plume.SetActive(false);
        flicker.enabled = false;
        fire.gameObject.SetActive(false);
        torch.enabled = false;
    }

    internal void LightFromLamp(GameController game)
    {
        if (Lit) return;
        if (!game.State.Has("lamp")) { game.Say("Take the lamp from camp to light the wall torches."); return; }
        if (!game.State.lampOn) { game.Say("Light your lamp with " + Controls.Name("Lamp") + " first."); return; }
        Ignite(game, true);
    }

    internal void Ignite(GameController game, bool local)
    {
        if (!game.State.flags.Add(Flag)) return;
        Begin();
        enabled = true;
        if (local)
        {
            game.Say(Hanging ? "You light the hanging brazier." : "The wall torch catches. It will stay lit.");
            Coop.Send("FLAG", Flag);
        }
        game.SaveSoon();
    }

    void Begin()
    {
        target.Shape.enabled = target.enabled = false;
        bowl.sharedMaterials = burning;
        plume.transform.localScale = Vector3.one * .08f;
        plume.SetActive(true);
        flame.intensity = 0;
        flame.gameObject.SetActive(true);
    }

    internal void Restore()
    {
        Begin();
        Finish();
    }

    void Update()
    {
        age += Time.deltaTime;
        float spread = Mathf.SmoothStep(0, 1, age / .46f);
        plume.transform.localScale = Vector3.one * (.08f + .92f * spread);
        Spread(spread);
        if (age >= .46f) Finish();
    }

    Renderer water;
    MaterialPropertyBlock reflection;
    int lampIndex;

    internal void ReflectIn(Renderer surface, int index)
    {
        water = surface;
        lampIndex = index;
        reflection = new MaterialPropertyBlock();
    }

    void Spread(float fraction)
    {
        flame.intensity = strength * fraction;
        if (water)
        {
            water.GetPropertyBlock(reflection);
            var lights = reflection.GetVector("_BowlLight");
            lights[lampIndex] = fraction;
            reflection.SetVector("_BowlLight",lights);
            water.SetPropertyBlock(reflection);
        }
        if (!Reflected) return;
        // Add only this sconce's change. Two fires may catch in the same frame
        // and replayed co-op flags or save restores must never double the light.
        float share = Atmosphere.Brightness(1.54f) * fraction;
        Reflected.intensity += share - contributed;
        contributed = share;
        float warmth = (Reflected.intensity / Atmosphere.Brightness(1f) - Dark) / 1.65f;
        Reflected.color = Color.Lerp(Cold, new Color(1f,.724f,.471f), warmth);
    }

    void Finish()
    {
        plume.transform.localScale = Vector3.one;
        Spread(1f);
        flicker.enabled = true;
        enabled = false;
    }
}
