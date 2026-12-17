using System.Collections.Generic;
using UnityEngine;

// A personal pickup with no shared NetId. Each explorer may collect one,
// even when their partner has bought a ward or is playing with a full pack.
internal sealed class SpiritWard
{
    internal readonly string room;
    internal readonly Interactable target;

    internal SpiritWard(LevelData level, LevelView view, int seed, System.Func<string, List<Vector3>> taken)
    {
        if (GameController.Instance.State.peaceful || GameController.Instance.State.Warded) return;
        // Every one of these rooms is reachable before solving a puzzle.
        string[] places = { "x-store", "west", "study", "east", "x-levers" };
        room = places[new System.Random(seed ^ 0x74e7).Next(places.Length)];
        var chamber = LevelLoader.FindRoom(level, room);
        var occupied = new List<Vector3>(taken(room));
        foreach (var chest in view.supplies.Chests)
            if (chest.room == room) occupied.Add(chest.target.transform.position);
        var (point, rotation) = SurveySupplies.Place(chamber, occupied, false);
        var root = Shapes.Root("Spirit ward", view.root, point);
        root.transform.rotation = rotation;
        var box = root.AddComponent<BoxCollider>();
        box.center = Vector3.up * .76f;
        box.size = new Vector3(.84f, 1.48f, .84f);
        box.isTrigger = true;
        target = root.AddComponent<Interactable>();
        target.label = "Spirit ward";
        target.kind = InteractKind.Ward;

        // A jasper tyet in a gold setting above a lapis offering stand.
        var t = root.transform;
        void Disk(string name, float y, float width, float height, Material surface) =>
            Shapes.Part(PrimitiveType.Cylinder, name, t, Vector3.up * y, new Vector3(width, height * .5f, width), surface);
        Disk("Basalt foot", .055f, .68f, .11f, Art.Basalt());
        Disk("Gilt base", .125f, .55f, .035f, Art.Gold());
        Disk("Lapis column", .405f, .42f, .53f, Art.Lapis());
        Disk("Collar", .625f, .435f, .038f, Art.Gold());
        Disk("Capital", .7f, .57f, .08f, Art.Basalt());
        Disk("Gilt lip", .75f, .59f, .035f, Art.Gold());
        var holder = Shapes.Root("Jasper knot", t, Vector3.up * 1.15f);
        var knot = Shapes.ItemModel("isis knot", holder.transform);
        foreach (var renderer in knot.GetComponentsInChildren<Renderer>())
        {
            var finish = renderer.sharedMaterials;
            for (int i = 0; i < finish.Length; ++i)
                if (finish[i] == Art.Named("amber")) finish[i] = Art.Named("garnet");
            renderer.sharedMaterials = finish;
        }
        knot.transform.localScale = Vector3.one * 2.9f;
        knot.transform.localPosition = Vector3.down * .22f;
        holder.AddComponent<Hover>().FaceExplorer = true;
        Atmosphere.Bounce(t, new Vector3(0, 1.66f, .54f), new Color(1, .81f, .64f), 2.45f, .32f);
    }

    internal void Take(GameController game, Interactable pickup)
    {
        if (!target || target != pickup || !target.isActiveAndEnabled || game.State.Warded) return;
        Equip(game);
        Sound.Play("find_important", .7f, .04f);
        game.Say("Spirit ward equipped. Ghosts cannot slow you on this floor.", true);
        game.SaveSoon();
    }

    internal void Equip(GameController game)
    {
        game.State.wardFloor = game.State.level;
        game.RememberGuestWard();
        Voice.EndHaunt();
        if (target) target.gameObject.SetActive(false);
    }
}
