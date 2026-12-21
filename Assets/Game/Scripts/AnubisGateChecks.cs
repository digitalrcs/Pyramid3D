#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckArena()
    {
        Require(Profiles.Create("Keeper") && StartExpedition(1), "Start keeper's expedition");
        var arrival = Sound.Clip("anubis_arrive");
        var departure = Sound.Clip("anubis_return");
        Require(arrival && departure && Mathf.Abs(arrival.length-3.806f)<.03f &&
            Mathf.Abs(departure.length-3.218f)<.03f, "Short storm effects fit both smoke envelopes");
        PlayerController.LookEnabled = false;
        DevConsole.God = true;
        Settings.Current.lives = false;
        Mummy.Frozen = true;
        Take("lamp");
        State.lampOn = true;
        for (int floor=1; floor<=6; floor++)
        {
            if (floor > 1) AdvanceLevel();
            // ContinueGame clears assists, including the freeze used to stage a pursuit.
            Mummy.Frozen = true;
            DevConsole.God = true;
            yield return new WaitForSeconds(.4f);
            var gate = View.arena;
            Require(gate && gate.Guardian && gate.Guardian.Sealed && !gate.Blocked,
                "Open approach to a sleeping guardian on floor "+floor);
            Vector3 forward = gate.transform.forward;
            Vector3 foot = gate.transform.position;
            Vector3 shoulder = foot + Vector3.up * 1.4f;
            Vector3 dais = gate.Guardian.transform.position;
            Vector3 shrine = Checkpoint;
            var player = Player.GetComponent<CharacterController>();
            void Step(int sign, int steps)
            {
                for (int i=0; i<steps; ++i) player.Move(forward * (sign*.091f) - Vector3.up*.048f);
            }
            bool Blocked() => PlayerController.ShotCast(shoulder + forward, -forward, 2, out var hit)
                && hit.collider.GetComponent<AnubisGate>() == gate;
            WatchFrom(gate.Approach,shoulder);
            yield return new WaitForSeconds(.48f);
            Debug.Log($"[Trial] {floor} approach {gate.Approach:F2}, actual {Player.transform.position:F2}, seal at {foot:F2}");
            Require(!Blocked() && Vector3.Distance(gate.Approach,Player.transform.position)<.3f,
                $"Solid approach and clear sightline on floor {floor}, planned {gate.Approach:F2}, actual {Player.transform.position:F2}");
            Step(1,60);
            yield return new WaitForSeconds(.38f);
            Require(gate.Contains(Player.transform.position) && !gate.Shut && gate.Guardian.Sealed,
                "Explore without all requirements on floor "+floor);
            Step(-1,59);
            Require(!gate.Contains(Player.transform.position),"Unprepared explorers can retreat");
            DevReadyForAnubis();
            yield return new WaitForSeconds(.35f);
            Require(!gate.Shut && gate.Guardian.Sealed, "No seal until entry");
            Step(1,62);
            WatchFrom(foot + forward*3.9f,shoulder);
            yield return Await(() => gate.Shut, "Gate closes on entry", 2);
            Require(Blocked() && gate.Blocked,"Slam stops shots from the first frame");
            yield return new WaitForSeconds(.46f);
            if (floor == 1) ReviewFrame("review-gate-falling");
            yield return new WaitForSeconds(.53f);
            if (floor==1 || floor==6) ReviewFrame("review-gate-shut-"+floor);
            yield return new WaitForSeconds(.35f);
            Require(!gate.GetComponent<Interactable>().isActiveAndEnabled,"No join prompt from inside");
            Step(-1,68);
            Require(gate.Contains(Player.transform.position) && !gate.MayEnter(this) && Blocked(),
                "Reverse dash meets the door, cannot use inside face to leave");
            gate.Join(this);
            Require(gate.Contains(Player.transform.position) && gate.Shut, "No exit using the join prompt");
            yield return new WaitForSeconds(1.17f);
            var boss = gate.Guardian;
            Require(!boss.Sealed && boss.GetComponent<CharacterController>().enabled, "Visible active Anubis");
            if (floor<=4 || floor==6)
            {
                boss.TakeHit(30,Player.transform.position,false,"pistol");
                Require(boss.health < boss.maxHealth && !boss.IsDead, "Wounded boss");
                if (floor is 1 or 6)
                {
                    DevConsole.God = false;
                    DamagePlayer(State.maxHealth*5);
                    Require(DeathTimer > 0 && gate.Retry && !gate.Shut,"Defeat lifts the seal");
                    Require(Voice.Speaker != "Anubis","No obsolete threat over a retry");
                    DevConsole.God = true;
                    yield return Await(() => DeathTimer <= 0,"Wake after battle",5);
                    yield return new WaitForSeconds(1.15f);
                    ReviewFrame("review-gate-retry-"+floor);
                    yield return new WaitForSeconds(.22f);
                }
                else if (floor==2)
                {
                    Require(SaveNow() && ContinueGame(), "Save an unfinished trial");
                    Mummy.Frozen = true;
                    DevConsole.God = true;
                    yield return new WaitForSeconds(.4f);
                    gate = View.arena;
                    boss = gate.Guardian;
                }
                else
                {
                    DevConsole.God = floor==3;
                    if (floor==4) State.health = 1;
                    Player.TeleportTo(gate.Landing + Vector3.down*12);
                    PlayerFell();
                    Require((DeathTimer>0) == (floor==4), "Fall and blackout have different costs");
                    DevConsole.God = true;
                    yield return new WaitForSeconds(2.5f);
                }
                Require(!gate.Retry && !gate.Blocked && !gate.Shut && boss.Sealed && boss.health == boss.maxHealth,
                    "Fresh attempt with the door open on floor "+floor);
                Require((boss.transform.position-dais).sqrMagnitude<.02f && Vector3.Distance(Player.transform.position,gate.Approach)<.32f,
                    $"Dais and explorer return points on {floor}, expected {gate.Approach}, got {Player.transform.position}");
                Require(Checkpoint==shrine && ReadyForAnubis() && Vector3.Dot(Player.transform.forward,forward)>.95f,
                    "Retry retains shrine, completed tasks and faces the entrance");
                Step(1,55);
                yield return new WaitForSeconds(2.8f);
                Require(gate.Shut && !boss.Sealed && Blocked(),"Retry seals the chamber again");
            }
            if (floor is 1 or 6) yield return CheckGuardianCover(gate);
            // The endpoint is the original lotus, even after a retry or reload.
            Require((GrandHall.BossSpot(Level,gate.Hall)-dais).sqrMagnitude < .0001f,
                "The waiting point is on the centre of the dais");
            WatchFrom(dais + new Vector3(-1.45f,-.4f,-10.4f),dais + Vector3.up * 1.9f);
            CapsuleCollider bowl = null;
            if (floor == 6)
            {
                // Walk around a real brazier to a point with no straight path home.
                bowl = System.Array.Find(View.root.GetComponentsInChildren<CapsuleCollider>(),
                    c => c.name == "Fire bowl" &&
                    Vector3.Distance(c.transform.position,dais+new Vector3(5.6f,-.5f,-4.4f)) < .1f);
                Require(bowl,"Locate the brazier beside the throne");
                var inward = Vector3.ProjectOnPlane(dais-bowl.transform.position,Vector3.up).normalized;
                for (int i=0; i<=8; ++i)
                    yield return LeadGuardian(boss,bowl.transform.position +
                        Quaternion.AngleAxis(-22.5f*i,Vector3.up)*inward*2.13f);
            }
            else if (floor != 2) // Include a defeat on the spot, plus one on the rim.
                yield return LeadGuardian(boss,dais + (floor==3 ? Vector3.right : Vector3.back*(4+floor)));
            var end = boss.transform.position;
            if (floor == 2) Require(end == dais,$"Centred defeat starts on the lotus, found {end:F3} expected {dais:F3}");
            var actor = boss.GetComponentInChildren<CharacterAnimation>();
            Require(actor && actor.Has("depart") && !actor.Has("death"), "Anubis has a standing farewell");
            int kills = State.levelKills;
            boss.TakeHit(100000,end+forward,true,"shotgun");
            int award = State.score;
            boss.TakeHit(100000,end+forward,true,"shotgun");
            Require(boss.IsDead && !boss.GetComponent<CharacterController>().enabled &&
                State.levelKills == kills+1 && State.score == award, "One victory and no more attacks");
            float began = Time.time;
            bool walked = false, continuous = true;
            float nearest = float.PositiveInfinity, priorStep = Time.deltaTime;
            var before = end;
            AnubisStorm shroud = null;
            while (boss && Time.time < began+18f)
            {
                var at = boss.transform.position;
                continuous &= Vector3.Distance(before,at) <= 5f*Mathf.Max(priorStep,Time.deltaTime)+.04f;
                priorStep = Time.deltaTime;
                walked |= actor.Current=="walk";
                if (bowl) nearest = Mathf.Min(nearest,
                    Vector3.ProjectOnPlane(at-bowl.transform.position,Vector3.up).magnitude);
                before = at;
                shroud = ReturningStorm();
                if (shroud) break;
                yield return null;
            }
            Require(continuous, "No jump to the dais on floor "+floor);
            Require(floor==2 ? !walked : walked, $"Walk only when away from the lotus on floor {floor}, start {end:F2}, walked {walked}");
            Require(!bowl || nearest > 1.63f,"Full body clears the brazier on the way back");
            Require(boss && (boss.transform.position-dais).sqrMagnitude<.0001f &&
                Vector3.Dot(boss.transform.forward,Vector3.back)>.995f,
                "Anubis faces down the hall from the centre before the fog");
            Require(shroud && shroud.GetComponentInChildren<MeshRenderer>() &&
                (shroud.transform.position-dais-Vector3.up*(boss.Height*.51f)).sqrMagnitude < .001f,
                "Returning storm anchored to the original medallion");
            Debug.Log($"[Procession] Floor {floor} from {end:F2} to {dais:F2} in {Time.time-began:F2}s, walked {walked}" +
                (bowl ? $", closest brazier {nearest:F2}m" : ""));
            yield return new WaitForSeconds(1.1f);
            Require(!gate.Shut && !gate.Blocked && !Blocked() && !BossAlive(), "Victory reopens the door");
            yield return new WaitForSeconds(.75f);
            Require(actor && actor.Current=="depart" && boss.transform.position==dais &&
                actor.Bone("head").position.y > dais.y + .68f*boss.Height,
                "Anubis remains upright as the smoke closes on floor "+floor);
            yield return new WaitForSeconds(.68f);
            Require(!boss && shroud, "The mist outlasts the guardian");
            yield return new WaitForSeconds(.95f);
            Require(!shroud,"Smoke and light dissipate on floor "+floor);
            WatchFrom(gate.Landing,shoulder);
            yield return new WaitForSeconds(.3f);
            if (floor==1) ReviewFrame("review-gate-open");
            yield return new WaitForSeconds(.25f);
            Step(-1,60);
            Require(!gate.Contains(Player.transform.position),"Walk out after victory on floor "+floor);
            if (floor==1)
            {
                Require(SaveNow() && ContinueGame(),"Continue after victory");
                yield return new WaitForSeconds(.5f);
                Require(!View.arena.Blocked && !BossAlive(),"Defeated encounter stays open");
            }
            Debug.Log($"[Arena] Floor {floor} crossed, sealed, blocked and reopened");
        }
        // Reload during the walk, before the farewell has begun. The
        // victory must already be durable and the old procession must end.
        Require(StartExpedition(1), "Begin a trial for the mid-return save");
        LoadLevel(5);
        Mummy.Frozen = true;
        DevConsole.God = true;
        DevReadyForAnubis();
        DevGoToHall();
        var returning = View.arena.Guardian;
        yield return Await(() => !returning.Sealed && returning.GetComponent<CharacterController>().enabled,
            "Active guardian for the mid-return save", 5);
        var home = returning.transform.position;
        yield return LeadGuardian(returning, home + Vector3.back*6);
        returning.TakeHit(100000,Player.transform.position,true,"shotgun");
        int victoryScore = State.score, victoryKills = State.levelKills;
        yield return new WaitForSeconds(.75f);
        Require(returning.IsDead && returning.NetWalking && Vector3.Distance(returning.transform.position,home)>2 &&
            !ReturningStorm() && !View.arena.Shut, "Save before reaching the dais with the door open");
        Require(SaveNow() && ContinueGame(), "Reload during the walk to the lotus");
        yield return new WaitForSeconds(.8f);
        Require(!returning && !BossAlive() && !ReturningStorm() && !View.arena.Blocked &&
            State.score == victoryScore && State.levelKills == victoryKills,
            "Victory survives a mid-return reload with no duplicate rewards or guardian");

        Require(StartExpedition(1,true), "Begin a peaceful visit");
        LoadLevel(6);
        DevReadyForAnubis();
        DevGoToHall();
        var final = View.arena.Guardian;
        yield return Await(() => ReturningStorm(), "Peaceful Anubis yields in a storm", 9);
        int peacefulKills = State.levelKills;
        final.TakeHit(100000,Player.transform.position,true);
        Require(!final.IsDead && !View.arena.Shut, "No combat during the peaceful farewell");
        yield return Await(() => !final, "Peaceful guardian departs", 4);
        Require(State.levelKills == peacefulKills && !BossAlive(), "Peaceful passage without a kill");
        var remaining = ReturningStorm();
        int points = State.score;
        Require(SaveNow() && ContinueGame(),"Reload while the mist is still visible");
        yield return new WaitForSeconds(.8f);
        Require(!remaining && !ReturningStorm() && !BossAlive() && State.score == points,
            "No second award, boss, or lingering storm after load");
        Mummy.Frozen = false;
        DevConsole.God = false;
        PlayerController.LookEnabled = true;
    }

    AnubisStorm ReturningStorm() => System.Array.Find(
        View.root.GetComponentsInChildren<AnubisStorm>(), storm => storm.Returning);

    IEnumerator LeadGuardian(Mummy boss, Vector3 goal)
    {
        float deadline = Time.time+6;
        while (true)
        {
            var leg = Vector3.ProjectOnPlane(goal-boss.transform.position,Vector3.up);
            if (leg.sqrMagnitude < .01f) yield break;
            if (Time.time > deadline)
            {
                Require(false,$"Approach blocked at {boss.transform.position:F2}, goal {goal:F2}");
                yield break;
            }
            boss.TestGuardianStep(Vector3.ClampMagnitude(leg/Mathf.Max(.001f,Time.deltaTime),3.7f));
            yield return null;
        }
    }

    IEnumerator CheckGuardianCover(AnubisGate gate)
    {
        var boss = gate.Guardian;
        var start = boss.transform.position;
        var rotation = boss.transform.rotation;
        var wall = System.Array.Find(View.root.GetComponentsInChildren<BoxCollider>(),
            shape => shape.name == "Wall" && shape.transform.parent &&
                shape.transform.parent.name == "Low wall" && gate.Contains(shape.bounds.center));
        Require(wall,"Locate a carved wall for the cover check");
        var stone = wall.transform.parent;
        Vector3 face = stone.forward;
        Vector3 spot = stone.position + face*1.92f;
        Mummy.Frozen = true;
        boss.transform.SetPositionAndRotation(spot,Quaternion.LookRotation(-face));
        WatchFrom(stone.position-face*1.07f,spot + Vector3.up*(boss.Height*.62f));
        Physics.SyncTransforms();
        yield return new WaitForSeconds(.35f);
        ReviewFrame("review-cover-"+State.level);
        yield return new WaitForSeconds(.3f);
        float saved = State.health;
        State.health = State.maxHealth;
        DevConsole.God = false;
        try
        {
            boss.TestGuardianBlow(this,false);
            Require(State.health == State.maxHealth,"A carved wall stops a swing");
            boss.TestGuardianBlow(this,true);
            Require(State.health == State.maxHealth,"A carved wall stops a ground slam");
            wall.enabled = false;
            Physics.SyncTransforms();
            boss.TestGuardianBlow(this,false);
            Require(State.health < State.maxHealth,"Same exposed position takes damage");
            Debug.Log($"[Arena] Floor {State.level} cover stopped both attacks, uncovered blow cost {State.maxHealth-State.health} health");
        }
        finally
        {
            DevConsole.God = true;
            State.health = saved;
            wall.enabled = true;
            boss.transform.SetPositionAndRotation(start,rotation);
            Physics.SyncTransforms();
        }
    }

    IEnumerator CheckPartnerGate(bool host)
    {
        Mummy.Frozen = true;
        var gate = View.arena;
        var boss = gate.Guardian;
        Require(gate && boss && boss.Sealed, "Start outside the sealed guardian's chamber");
        Player.TeleportTo(gate.Approach);
        Player.transform.rotation = gate.transform.rotation;
        Signal("at-gate");
        yield return SignalFromPeer("at-gate");
        if (host)
        {
            DevReadyForAnubis();
            Player.TeleportTo(gate.Landing);
        }
        yield return Await(() => gate.Shut && !boss.Sealed, "Both see the battle door",8);
        if (!host)
        {
            var door = gate.GetComponent<Interactable>();
            yield return Await(() => Player.Target == door,"Guest can aim at the door from the gallery",4);
            Require(gate.MayEnter(this),"Guest can join from gallery");
            Interact(Player.Target);
            Require(gate.Contains(Player.transform.position) && !gate.MayEnter(this), "Guest joins without opening exit");
            Signal("guest-in");
            yield return SignalFromPeer("survivor");
            var shrine = Checkpoint;
            State.lives = 1;
            Settings.Current.lives = true;
            Collapse("QA guest falls");
            yield return Await(() => DeathTimer <= 0,"Guest revival",6);
            Require(gate.Shut && gate.MayEnter(this) && State.lives == StartLives && Checkpoint == shrine,
                "Host keeps fighting, partner revives outside with fresh lives and intact checkpoint");
            yield return Await(() => Player.Target == door,"Revived guest can use the door",4);
            Interact(Player.Target);
            Signal("back-in");
            yield return SignalFromPeer("host-out");
            Require(gate.Shut,"Only the last fall resets a fight");
            Collapse("QA last explorer falls");
        }
        else
        {
            yield return SignalFromPeer("guest-in");
            yield return Await(() => gate.Contains(Coop.Partner.transform.position),"Host sees partner inside",8);
            Signal("survivor");
            yield return Await(() => Coop.Partner.Fallen,"Partner down",5);
            Require(gate.Opponent(this) == Player.transform && gate.Shut,"Anubis targets remaining host");
            yield return SignalFromPeer("back-in");
            yield return Await(() => !Coop.Partner.Fallen && gate.Contains(Coop.Partner.transform.position),"Partner returned",8);
            Collapse("QA host falls");
            yield return Await(() => DeathTimer <= 0,"Host revival",6);
            Require(gate.Shut && gate.MayEnter(this) && gate.Opponent(this) == Coop.Partner.transform,
                "Anubis targets remaining guest, host outside");
            Signal("host-out");
        }
        yield return Await(() => !gate.Blocked && !gate.Shut && boss.Sealed && DeathTimer <= 0,
            "Both see the open entrance and sleeping guardian",9);
        Require(!gate.Contains(Player.transform.position),"Both can retry from outside");
        Signal("depart-ready");
        yield return SignalFromPeer("depart-ready");
        if (host) Player.TeleportTo(gate.Landing);
        yield return Await(() => gate.Shut && !boss.Sealed, "Retry for shared victory", 7);
        yield return new WaitForSeconds(2.6f);
        var centre = GrandHall.BossSpot(Level,gate.Hall);
        if (host)
        {
            yield return LeadGuardian(boss,centre+Vector3.back*6);
            boss.TakeHit(100000,Player.transform.position,true,"shotgun");
        }
        yield return Await(() => boss && boss.IsDead && Vector3.Distance(boss.transform.position,centre)>3,
            "Shared defeat away from the dais",5);
        Require(!ReturningStorm(),"Neither player sees a cloud at the point of defeat");
        yield return Await(() => boss && ReturningStorm(), "Shared farewell", 8);
        Require(Vector3.Distance(boss.transform.position,centre)<.01f, "Both see the return to the dais");
        Require(boss.GetComponentInChildren<CharacterAnimation>().Current=="depart" && !gate.Shut,
            "Both see the upright guardian and the open door");
        yield return Await(() => !boss && !ReturningStorm(), "Shared storm dissipates", 5);
        Player.TeleportTo(View.playerStart);
        Signal("over");
        yield return SignalFromPeer("over");
        Mummy.Frozen = false;
    }
}
#endif
