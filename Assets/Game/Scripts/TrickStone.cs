using System.Collections.Generic;
using UnityEngine;

// One loose plug in the masonry. No glow or proximity assist gives away the switch.
internal sealed class TrickStone
{
    internal const string Flag = "loose-stone";
    internal Interactable button;
    internal Mummy guest;
    bool released;

    internal static TrickStone Build(LevelData level, Transform parent, int seed, System.Func<string, List<Vector3>> occupied)
    {
        var random = new System.Random(Layout.FloorSeed(level, seed) ^ 0x517b);
        Vector3 wall = default, inside = default, spawn = default;
        string roomId = null;
        float best = float.NegativeInfinity;
        // Use planned positions rather than live physics so late joiners agree on the wall.
        foreach (var room in level.rooms)
        {
            if (room == level.rooms[0] || room.id == "gate" || room.lit) continue;
            foreach (string side in new[] { "east", "west" })
            {
                if (Layout.DoorsOn(room.id, side).Count != 0 || Secrets.Find(WorldBuilder.SecretPlans, room.id, side) != null ||
                    Portal.SideFor(level, room.id) == side) continue;
                Vector3 outward = Layout.Out(side);
                Vector3 face = WorldBuilder.Center(room) + outward * (room.width * .5f - .08f);
                // Leave a clear place directly in front of the button and a second
                // one beside it for the toy to spring out of the wall.
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Vector3 landing = face - outward * .94f + Vector3.forward * (1.65f * sign);
                    float space = 5;
                    foreach (Vector3 p in occupied(room.id))
                        space = Mathf.Min(space, Mathf.Min((p - landing).sqrMagnitude, (p - face + outward * 1.35f).sqrMagnitude));
                    float score = space + (float)random.NextDouble();
                    if (score <= best) continue;
                    best = score;
                    roomId = room.id;
                    wall = face;
                    inside = -outward;
                    spawn = landing;
                }
            }
        }
        if (roomId == null) { Debug.LogWarning("No free wall for the loose stone"); return null; }

        occupied(roomId).Add(wall + inside);
        occupied(roomId).Add(spawn);
        Transform stone = Shapes.Root("Loose stone", parent, wall + Vector3.up * 1.32f).transform;
        stone.rotation = Quaternion.LookRotation(inside);
        var turn = new Vector3(90, 0, 0);
        Shapes.Part(PrimitiveType.Cylinder, "Recess", stone, Vector3.back * .045f,
            new Vector3(.286f, .054f, .286f), Art.Named("obsidian"), false, turn);
        Shapes.Part(PrimitiveType.Cylinder, "Plug", stone, Vector3.forward * .014f,
            new Vector3(.256f, .032f, .256f), Art.Sandstone(Vector2.one), false, turn);
        var shape = stone.gameObject.AddComponent<BoxCollider>();
        shape.size = new Vector3(.32f, .32f, .15f);
        shape.isTrigger = true;
        var button = stone.gameObject.AddComponent<Interactable>();
        button.kind = InteractKind.TrickStone;

        // Two hot dogs on different floors each expedition. Reserve the network
        // and save key now, even if the stone is never found.
        bool dog = ((uint)seed % 3 + level.number) % 3 == 0;
        WorldKeys.Area = "loose-stone";
        var guest = Mummy.Spawn(spawn + Vector3.up * .04f, parent, roomId, 1,
            dog ? EnemyKind.HotDog : EnemyKind.RubberDuck);
        guest.gameObject.SetActive(false);
        if (GameController.Instance.State.peaceful) stone.gameObject.SetActive(false);
        return new TrickStone { button = button, guest = guest };
    }

    internal bool Press(GameController game)
    {
        if (game.State.peaceful || !game.State.flags.Add(Flag)) return false;
        Release(game);
        game.SaveSoon();
        return true;
    }

    internal void Release(GameController game)
    {
        if (released || game.State.peaceful) return;
        released = true;
        button.gameObject.SetActive(false);
        if (!guest || SaveGame.Defeated.Contains(guest.netId)) return;
        Vector3 toward = game.Player.transform.position - guest.transform.position;
        toward.y = 0;
        if (toward.sqrMagnitude > .01f) guest.transform.forward = toward;
        guest.EmergeFromStone(button.transform.position);
        guest.gameObject.SetActive(true);
        guest.Wake();
    }
}
