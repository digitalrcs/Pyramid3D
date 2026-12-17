using System.Collections.Generic;
using UnityEngine;

// One loose stone in the masonry. No glow or proximity assist gives away the switch.
internal sealed class TrickStone
{
    internal const string Flag = "loose-stone";
    const float FaceOffset = .08f, Raised = .058f, Recessed = -.068f;
    static readonly Vector2 Size = new Vector2(.64f, .41f);
    internal Interactable button;
    internal Mummy guest;
    internal Transform block;
    Vector3 contact;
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
                Vector3 face = WorldBuilder.Center(room) + outward * (room.width * .5f - FaceOffset);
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
        bool peaceful = GameController.Instance.State.peaceful;
        Vector3 contact = stone.position - inside * FaceOffset;
        Transform block = null;
        if (!peaceful)
        {
            var room = LevelLoader.FindRoom(level, roomId);
            string side = inside.x < 0 ? "east" : "west";
            var panel = parent.Find(room.name + "/Masonry " + side);
            block = PassageStone.Builder.FitStone(panel, WorldBuilder.WallSurface(room, side), contact, inside, Size);
            block.position = contact + inside * Raised;
        }
        // The trigger is separate from the visible stone, which remains in its
        // socket after the interaction is consumed or a saved game is restored.
        var shape = stone.gameObject.AddComponent<BoxCollider>();
        shape.center = Vector3.forward * (Raised * .5f - FaceOffset);
        shape.size = new Vector3(Size.x, Size.y, Raised);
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
        if (peaceful) stone.gameObject.SetActive(false);
        return new TrickStone { button = button, guest = guest, block = block, contact = contact };
    }

    internal bool Press(GameController game)
    {
        if (game.State.peaceful || !game.State.flags.Add(Flag)) return false;
        Release(game, true);
        game.SaveSoon();
        return true;
    }

    System.Collections.IEnumerator Slide(Vector3 inward)
    {
        Sound.PlayAt("pressure_plate", contact, .54f, 0);
        const float seconds = .26f;
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            block.position = contact + inward * Mathf.SmoothStep(Raised, Recessed, t / seconds);
            yield return null;
        }
        block.position = contact + inward * Recessed;
    }

    internal void Release(GameController game, bool animate = false)
    {
        if (released || game.State.peaceful) return;
        released = true;
        button.gameObject.SetActive(false);
        Vector3 inward = button.transform.forward;
        if (animate) block.GetComponent<PassageStone>().StartCoroutine(Slide(inward));
        else block.position = contact + inward * Recessed;
        if (!guest || SaveGame.Defeated.Contains(guest.netId)) return;
        Vector3 toward = game.Player.transform.position - guest.transform.position;
        toward.y = 0;
        if (toward.sqrMagnitude > .01f) guest.transform.forward = toward;
        guest.EmergeFromStone(button.transform.position);
        guest.gameObject.SetActive(true);
        guest.Wake();
    }
}
