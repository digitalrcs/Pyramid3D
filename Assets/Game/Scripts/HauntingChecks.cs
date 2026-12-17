#if PYRAMID_QA
using System.Collections;
using System.IO;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckTribute()
    {
        Require(!Sound.Muted && Profiles.Create("Gallery") && StartExpedition(1, true), "Gallery run with music");
        PlayerController.LookEnabled = false;
        Take("lamp");
        State.lampOn = true;
        var score = GetComponent<Music>();
        bool pictureAvailable = Resources.Load<Texture2D>("RoomArt/QuestTribute") != null;
        bool musicAvailable = Resources.Load<AudioClip>("Music/quest_gallery") != null;
        Require(pictureAvailable == musicAvailable, "The optional gallery needs both assets or neither");
        int chosen = QuestTribute.Floor(State.layoutSeed), seen = 0;
        for (int i = 1; i <= 6; i++)
        {
            if (i != 1) LoadLevel(i);
            yield return new WaitForSeconds(.35f);
            int count = View.root.GetComponentsInChildren<QuestTribute>().Length;
            Require(count == (pictureAvailable && i == chosen ? 1 : 0), "Gallery matches the available content");
            if (!pictureAvailable)
                Require(!score.Gallery && WorldBuilder.SecretPlans.Exists(p => p.kind == "coins"),
                    "A regular treasury remains and no gallery audio is created");
            seen += count;
        }
        if (!pictureAvailable) yield break;
        Require(seen == 1, "One tribute across six floors");
        LoadLevel(chosen);
        yield return new WaitForSeconds(1.4f);
        var room = QuestTribute.Current;
        var frame = room.transform.Find("Gilded walnut frame");
        var painting = frame.Find("King's Quest I").GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_UnlitColorMap");
        Require(painting && painting.width == 331 && painting.height == 180 && painting.filterMode == FilterMode.Point,
            "Original pixel art on the wall");
        Require(score.Gallery && score.Gallery.clip && score.Gallery.loop && !score.Gallery.isPlaying,
            "Gallery silent elsewhere on the floor");
        Require(score.Gallery.clip.name == "quest_gallery" && score.Gallery.clip.length > 60 &&
            score.Gallery.clip.length < 64, "Only the short tribute edit is loaded");
        void StandInGallery(float distance)
        {
            Player.TeleportTo(room.transform.TransformPoint(new Vector3(0, .08f, distance)));
            Player.transform.rotation = room.transform.rotation;
            Player.Pitch = -1.3f;
        }
        StandInGallery(-1.65f);
        yield return new WaitForSeconds(.4f);
        Require(!room.Contains(Player.transform.position) && !score.Gallery.isPlaying, "Silent outside the sealed chamber");
        var wall = room.GetComponentInChildren<HiddenWall>();
        wall.Open();
        yield return new WaitForSeconds(2.4f);
        Require(!score.Gallery.isPlaying, "Discovery alone does not start the tribute");
        Hud.Hidden = true;
        ReviewFrame("gallery-door");
        yield return new WaitForSeconds(.35f);
        StandInGallery(2.15f);
        yield return new WaitForSeconds(1.45f);
        Require(room.Contains(Player.transform.position) && score.Gallery.isPlaying &&
            score.Gallery.volume > .05f && score.Gallery.time > .2f, "Inside starts tribute");
        for (int i = 0; i < 5; i++) Require(score.Part(i).volume < .001f, "Regular music gives way");
        ReviewFrame("gallery");
        score.Gallery.time = score.Gallery.clip.length - .45f;
        var probe = Player.view.gameObject.AddComponent<MixProbe>();
        probe.Begin();
        yield return new WaitForSeconds(2.5f);
        Require(probe.Save() > .001f, "Audible game mix in gallery");
        Require(score.Gallery.isPlaying && score.Gallery.time > .2f && score.Gallery.time < 5,
            "The tribute wraps to its opening while inside");
        Music.SetVolume(0);
        yield return new WaitForSeconds(.22f);
        Require(score.Gallery.volume == 0, "Music slider mutes tribute");
        Music.SetVolume(.6f);
        StandInGallery(-1.65f);
        yield return new WaitForSeconds(.25f);
        Require(score.Gallery.volume > 0 && score.Gallery.volume < .35f, "Music crossfades at the door");
        yield return new WaitForSeconds(.65f);
        Require(!score.Gallery.isPlaying && score.Gallery.volume == 0, "No music leaks into the hall");
        StandInGallery(2.15f);
        yield return new WaitForSeconds(.65f);
        Require(score.Gallery.isPlaying, "Re-entry starts the tribute again");
        var spot = room.transform.position;
        SafeSpot = Player.transform.position;
        Require(SaveNow() && ContinueGame(), "Reload original gallery");
        yield return new WaitForSeconds(1.5f);
        Require(QuestTribute.Current && (QuestTribute.Current.transform.position - spot).sqrMagnitude < .001f &&
            score.Gallery.isPlaying, "Reload keeps the same picture and cue");
        LoadLevel(chosen == 6 ? 1 : 6);
        yield return new WaitForSeconds(1);
        Require(!QuestTribute.Current && !score.Gallery.isPlaying, "Floor change clears gallery");
        Hud.Hidden = false;
        PlayerController.LookEnabled = true;
    }

    IEnumerator ApproachDaughter(RoyalHaunting haunt, bool testRange)
    {
        var actor = Player.transform;
        Vector3 Direction() => Vector3.ProjectOnPlane(haunt.Figure.position - actor.position, Vector3.up);
        yield return new WaitForSeconds(1.3f);
        if (testRange)
            Require(Direction().magnitude > 2.10f && Vector3.Dot(Direction(), actor.forward) < 0,
                "The princess trails behind and out of reach");
        actor.rotation = Quaternion.LookRotation(Direction());
        Player.Pitch = 4;
        yield return new WaitForSeconds(.46f);
        if (testRange)
        {
            ReviewFrame("daughter");
            Require(!haunt.Punch(haunt.Figure.position + Vector3.up, true), "Turning alone is insufficient");
        }
        var body = Player.GetComponent<CharacterController>();
        float deadline = Time.time + 3f;
        while (Direction().magnitude > 1.36f && Time.time < deadline)
        {
            actor.rotation = Quaternion.LookRotation(Direction());
            body.Move(actor.forward * (4.5f * RoyalHaunting.WalkFraction * Time.deltaTime));
            yield return null;
        }
        Require(Direction().magnitude < 1.6f && haunt.Slowed, "Turning and approaching catches her");
        yield return new WaitForSeconds(.2f);
    }

    IEnumerator CheckPartnerHaunting(bool host)
    {
        var haunt = View.haunting;
        bool look = PlayerController.LookEnabled;
        var item = State.weapon;
        PlayerController.LookEnabled = false;
        State.weapon = "fists";
        Signal("spirit-ready");
        yield return SignalFromPeer("spirit-ready");
        if (host)
        {
            yield return Await(() => haunt.Figure, "Host sees sister approach guest", 12);
            yield return SignalFromPeer("bound");
            Require(!haunt.Slowed && Coop.Partner.BareHands, "Host is free, guest has fists");
            Signal("punch");
        }
        else
        {
            var room = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-store"));
            Player.TeleportTo(room + Vector3.back * 1.5f + Vector3.up * .08f);
            Player.Pitch = 4;
            yield return Await(() => haunt.Slowed && haunt.Figure, "Guest is haunted", 12);
            yield return ApproachDaughter(haunt, false);
            Signal("bound");
            yield return SignalFromPeer("punch");
            PlayerController.AttackUntil = Time.time + .52f;
        }
        yield return Await(() => !haunt.Slowed && !haunt.Figure,
            "Guest punch releases both views", 12);
        if (!host) Player.TeleportTo(View.playerStart + Vector3.forward * 2.4f);
        PlayerController.AttackUntil = 0;
        State.weapon = item;
        PlayerController.LookEnabled = look;
        Signal("released");
        yield return SignalFromPeer("released");
        Debug.Log("[QA] Partner haunting cleared");
    }

    IEnumerator CheckHaunting()
    {
        Require(Profiles.Create("Lotus") && StartExpedition(1), "Start a normal expedition");
        Take("lamp");
        State.lampOn = true;
        State.weapon = "fists";
        PlayerController.LookEnabled = false;
        Require(SaveNow(), "Prepare pre-crystal save");
        string old = File.ReadAllText(SnapshotPath).Insert(1, "\"peekLevel\":1,");
        File.WriteAllText(SnapshotPath, old);
        Require(ContinueGame() && !CanPreviewNextMap, "Legacy idol preview ignored");
        yield return new WaitForSeconds(1);
        foreach (var m in Mummy.All.ToArray()) if (m) m.gameObject.SetActive(false);
        View.root.GetComponent<ScarabRoaming>().enabled = false;
        Hud.Hidden = true;

        void Stand(Vector3 foot, float pitch)
        {
            Player.TeleportTo(foot + Vector3.up * .06f);
            Player.transform.rotation = Quaternion.identity;
            Player.Pitch = pitch;
        }
        var room = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-store"));
        var haunt = View.haunting;
        Require(haunt && !haunt.Slowed, "Camp is free of spirits");
        float health = State.health;
        Stand(room + Vector3.back * 1.5f, 4);
        yield return Await(() => haunt.Slowed, "Daughter reaches explorer", 8);
        yield return new WaitForSeconds(.7f);
        Require(Voice.Speaker == "Pharaoh's daughter" && Voice.Subtitle == "I slow your progress with my haunts." &&
            (Sound.Muted || Voice.Speaking), "The haunting speaks through the dialogue channel");
        float spokenUntil = Voice.SubtitleUntil;
        Require(!haunt.Figure.GetComponentInChildren<Collider>(), "The ghost cannot block or take physical hits");
        yield return new WaitForSeconds(.4f);
        State.weapon = "pistol";
        Require(!haunt.Punch(haunt.Figure.position + Vector3.up, true), "Only bare hands can banish");
        Player.ToggleView();
        Stand(room + Vector3.right * 1.5f, 8);
        yield return new WaitForSeconds(1);
        Require(haunt.Slowed, "Haunting follows explorer");
        ReviewFrame("daughter-follow");
        yield return Await(() => haunt.InStone, "Spirit retreats into the wall", 16);
        Require(!haunt.Slowed && State.health == health, "No injury or slowdown inside stone");
        Player.ToggleView();
        State.weapon = "fists";
        Stand(room + Vector3.back * 1.5f, 4);
        yield return Await(() => haunt.Slowed, "Reappears", 10);
        Require(Voice.SubtitleUntil == spokenUntil, "No repeated phrase after the wall retreat");
        yield return ApproachDaughter(haunt, true);
        State.weapon = "khopesh";
        Require(!haunt.Punch(haunt.Figure.position + Vector3.up, true), "Equipped blade cannot banish even in reach");
        State.weapon = "fists";
        PlayerController.AttackUntil = Time.time + .12f;
        yield return new WaitForSeconds(.9f);
        Require(haunt.Slowed && State.health == health, "First jab leaves the haunting active");
        PlayerController.AttackUntil = Time.time + .12f;
        yield return new WaitForSeconds(.9f);
        Require(!haunt.Slowed, "Second jab frees the first daughter");
        var gallery = WorldBuilder.Center(LevelLoader.FindRoom(Level, "gallery"));
        foreach (var trap in Level.traps)
            if (trap.room == "gallery") gallery = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-chamber"));
        Stand(gallery, 3);
        yield return Await(() => haunt.Slowed, "Second sister", 8);
        yield return ApproachDaughter(haunt, false);
        ReviewFrame("daughter-moon");
        PlayerController.AttackUntil = Time.time + .5f;
        yield return Await(() => !haunt.Slowed && !haunt.Figure, "Heavy punch releases the second sister", 3f);
        Stand(room + Vector3.back * 4, 10);
        yield return new WaitForSeconds(2);
        Require(!haunt.Figure && !haunt.Slowed, "No immediate return after a banishment");
        var point = room + Vector3.forward * 2;
        FireBurst.Explode(point, 0, true);
        yield return new WaitForSeconds(.32f);
        var fire = FindAnyObjectByType<FireBurst>();
        Require(fire && fire.GetComponentInChildren<BurstCloud>(), "Fire has a lit volume");
        ReviewFrame("fire");
        yield return new WaitForSeconds(.39f);
        ReviewFrame("fire-rise");
        yield return new WaitForSeconds(1);
        Require(!fire, "Fire fades");
        Mummy Beetle() => Mummy.Spawn(point + Vector3.right, View.root, "x-store", 1, EnemyKind.Scarab);
        var first = Beetle();
        Physics.SyncTransforms();
        ScarabSmoke.Explode(point, 1);
        Require(first.IsDead && first.Cleansed, "Resident scarab cleared without debris");
        yield return new WaitForSeconds(.58f);
        var fog = FindAnyObjectByType<ScarabSmoke>();
        Require(fog && fog.GetComponentInChildren<BurstCloud>(), "Smoke has a lit volume");
        ReviewFrame("green");
        var late = Beetle();
        yield return new WaitForSeconds(.6f);
        Require(!late || (late.IsDead && late.Cleansed), "Later scarab cleared without debris");
        ReviewFrame("green-drift");
        yield return new WaitForSeconds(2);
        Require(!fog, "Green cloud dissipates");
        haunt.AdvanceReprieve(RoyalHaunting.ReturnDelay);
        yield return Await(() => haunt.Figure && haunt.Slowed, "The haunting can return later", 6);
        Require(StartExpedition(1, true) && !View.haunting, "Peaceful mode has no haunting");
        Hud.Hidden = false;
        PlayerController.LookEnabled = true;
    }
}
#endif
