using UnityEngine;

// The entrance from the gallery is separate from the level exit on the dais.
// Its orientation and the return point come from the routed door, including
// the enlarged final court and the left/right offsets chosen for this seed.
internal sealed class AnubisGate : MonoBehaviour
{
    internal Mummy Guardian { get; private set; }
    internal bool Shut { get; private set; }
    internal bool Retry { get; private set; }
    internal bool Blocked => stop.enabled;
    internal Vector3 Approach { get; private set; }
    internal Vector3 Landing => transform.position + transform.forward * 2.84f + Vector3.up * .08f;
    internal string Gallery { get; private set; }
    internal RoomData Hall { get; private set; }

    BoxCollider stop;
    Transform slab;
    Interactable entry;
    float travel, empty;
    const float Height = 3.6f;

    internal static AnubisGate Build(Transform root, RoomData hall, Mummy guardian)
    {
        foreach (var route in Layout.Routes)
        {
            if (route.a.room != hall.id && route.b.room != hall.id) continue;
            var door = route.a.room == hall.id ? route.a : route.b;
            var frame = Shapes.Root("Anubis entrance", root, door.face - door.outward * .32f);
            frame.transform.rotation = Quaternion.LookRotation(-door.outward);
            var gate = frame.AddComponent<AnubisGate>();
            // Land in the centre of a full floor cell. A short or steep
            // route can have a stair within the first three cells.
            Vector3 approach = door.face + door.outward * 2.5f;
            var key = Layout.Cell(approach);
            if (route.floor.TryGetValue(key, out float surface))
                approach = Layout.CellCentre(key,Mathf.Round(surface*100)*.01f);
            gate.Approach = approach + Vector3.up*.08f;
            gate.Hall = hall;
            gate.Gallery = route.a.room == hall.id ? route.b.room : route.a.room;
            gate.Guardian = guardian;
            gate.stop = frame.AddComponent<BoxCollider>();
            gate.stop.enabled = false;
            gate.stop.center = Vector3.up * (Height * .5f);
            gate.stop.size = new Vector3(WorldBuilder.DoorWidth + .06f, Height + .12f, .49f);
            gate.entry = frame.AddComponent<Interactable>();
            gate.entry.kind = InteractKind.AnubisGate;
            gate.entry.enabled = false;
            gate.slab = Carve(frame.transform);
            gate.slab.gameObject.SetActive(false);
            return gate;
        }
        return null;
    }

    static Transform Carve(Transform parent)
    {
        var t = Shapes.Root("The seal of the western gate", parent, Vector3.zero).transform;
        var gilding = Art.Gold();
        var lapis = Art.Lapis();
        float width = WorldBuilder.DoorWidth;
        Shapes.Part(PrimitiveType.Cube,"Basalt slab",t,Vector3.up*1.8f,
            new Vector3(width+.04f,Height+.08f,.35f),Art.Basalt());
        // Both sides have outward-facing raised carving, including the face
        // seen by a partner who arrives after the fight has begun.
        foreach (int side in new [] { 1, -1 })
        {
            var face = Shapes.Root("Inlaid face",t,Vector3.zero).transform;
            face.localRotation = Quaternion.Euler(0,side==1 ? 0 : 180,0);
            void Inlay(string name, float x, float y, float z, float w, float h, Material material) =>
                Shapes.Part(PrimitiveType.Cube,name,face,new Vector3(x,y,z),new Vector3(w,h,.031f),material);
            Inlay("Carved limestone",0,1.8f,.181f,2.5f,3.28f,Art.Carving("Registry",new Vector2(1,1)));
            foreach (int edge in new [] { -1, 1 })
            {
                Inlay("Lapis stile",edge*1.34f,1.8f,.186f,.16f,3.62f,lapis);
                Inlay("Gold fillet",edge*1.24f,1.8f,.206f,.036f,3.6f,gilding);
                Inlay("Outer trim",edge*1.43f,1.8f,.206f,.045f,3.6f,gilding);
                Inlay("Lintel trim",0,1.8f+edge*1.61f,.208f,2.84f,.046f,gilding);
                Inlay("Sun trim",0,1.97f+edge*.39f,.225f,2.5f,.042f,gilding);
            }
            Inlay("Lapis field",0,1.97f,.209f,2.48f,.75f,lapis);
            Models.Spawn("Sanctum/Akh",face,new Vector3(0,1.96f,.246f),.244f);
        }
        return t;
    }

    // Include the inner lip of the opening. An explorer pressed against
    // the door from inside is still a combatant.
    internal bool Contains(Vector3 position)
    {
        if (GameController.InsideRoom(Hall,position)) return true;
        var p = transform.InverseTransformPoint(position);
        return p.z >= 0 && p.z < 1 && Mathf.Abs(p.x) < 1.6f && p.y > -1 && p.y < Height;
    }

    bool PartnerInside => Coop.Active && Coop.Partner && Coop.Partner.gameObject.activeInHierarchy
        && !Coop.Partner.Fallen && Contains(Coop.Partner.transform.position);

    internal Transform Opponent(GameController game)
    {
        bool local = game.DeathTimer <= 0 && game.State.health > 0 && Contains(game.Player.transform.position);
        if (PartnerInside) return local ? Coop.TargetFor(Guardian.transform.position) : Coop.Partner.transform;
        return local ? game.Player.transform : null;
    }

    // Give distant players in the final court a quieter rumble while
    // keeping a single spatial source near the moving stone.
    void Grind(float gain)
    {
        var player = GameController.Instance.Player;
        if (!player) return;
        if ((player.transform.position - transform.position).sqrMagnitude > 18*18)
            Sound.Play("door_grind", gain*.34f, .03f);
        else Sound.PlayAt("door_grind",stop.bounds.center,gain,.03f);
    }

    internal void Close(GameController game)
    {
        if (Shut || game.State.peaceful || !Guardian || Guardian.IsDead) return;
        Shut = true;
        empty = 0;
        // The portcullis blocks the whole passage on the first frame, even
        // against a backward dash or a shot while the stone is in motion.
        stop.enabled = true;
        entry.enabled = MayEnter(game);
        slab.gameObject.SetActive(true);
        Position();
        Grind(.78f);
    }

    internal void Open()
    {
        if (!Shut) return;
        Shut = false;
        entry.enabled = false;
        Grind(.62f);
    }

    void Position()
    {
        float fraction = travel*travel*(1.16f-.16f*travel);
        slab.localPosition = Vector3.up * ((Height+.12f)*(1-fraction));
        if (!Shut && slab.localPosition.y >= 2.15f) stop.enabled = false;
    }

    void Update()
    {
        var game = GameController.Instance;
        if (!game || !game.Player || game.TitleOpen || game.View?.arena != this) return;
        if (Shut)
        {
            if (!Guardian || Guardian.IsDead || Guardian.Sealed || game.LevelFinished || game.State.peaceful)
                Open();
            else if (!(Coop.IsClient && Coop.Active))
            {
                // The host also deals with the last partner falling or
                // disconnecting. Allow for interpolation of network positions.
                empty = Opponent(game) ? 0 : empty + Time.deltaTime;
                if (empty > .45f) Restart();
            }
        }
        // Only offer E on the outside. Neither the label nor aim assist
        // should draw a fighter's attention away from the guardian.
        if (Shut) entry.enabled = MayEnter(game);
        if (Shut ? travel >= 1 : !slab.gameObject.activeSelf) return;
        travel = Mathf.MoveTowards(travel,Shut ? 1 : 0,Time.deltaTime/(Shut ? .67f : .94f));
        Position();
        if (travel == 1 && Shut)
        {
            Sound.PlayAt("heavy_hit",transform.position + Vector3.up*.2f,.93f,.04f);
            if ((game.Player.transform.position - transform.position).sqrMagnitude < 144) game.Shake(.18f);
        }
        if (travel == 0 && !Shut) slab.gameObject.SetActive(false);
    }

    void Restart()
    {
        if (Guardian && !Guardian.IsDead) Guardian.ReturnToDais();
        Open();
    }

    internal bool Fall(GameController game)
    {
        if (!Shut) return false;
        // A physical fall can already be below the floor by the time the
        // controller notices it. Check the footprint, never the hallway.
        Vector3 position = game.Player.transform.position;
        position.y = transform.position.y;
        if (!Contains(position)) return false;
        Retry = true;
        if (!PartnerInside && !(Coop.IsClient && Coop.Active)) Restart();
        return true;
    }

    internal void ReturnExplorer(GameController game, bool blackedOut = false)
    {
        Retry = blackedOut;
        game.Player.TeleportTo(Approach);
        game.Player.transform.rotation = transform.rotation;
        game.SafeSpot = Approach;
        game.State.room = Gallery;
        game.SaveSoon();
    }

    // Late arrivals and revived partners join through the outside face.
    // The inner face can never be used to leave a fight.
    internal bool MayEnter(GameController game)
    {
        var at = transform.InverseTransformPoint(game.Player.transform.position);
        return Shut && game.DeathTimer <= 0 && at.z < 0 && at.z > -3.5f &&
            Mathf.Abs(at.x) < 1.8f && Mathf.Abs(at.y) < 2.3f;
    }

    internal void Join(GameController game)
    {
        if (!MayEnter(game))
        {
            game.Say("Defeat Anubis to lift the seal.");
            return;
        }
        game.Player.TeleportTo(Landing);
        game.Player.transform.rotation = transform.rotation;
        game.EnterRoom(Hall.id);
    }
}
