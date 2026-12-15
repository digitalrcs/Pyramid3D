#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckSurprises()
    {
        Require(Profiles.Create("Collector") && StartExpedition(1), "Start a normal run");
        Settings.Current.limitedAmmo = true;
        Take("lamp");
        State.lampOn = true;
        int dogs = 0;
        foreach (string sound in new[] { "toy_duck", "toy_dog", "toy_deflate" })
            Require(Sound.Clip(sound) && Sound.Clip(sound).samples > 5000, "Toy sound " + sound);

        for (int floor = 1; floor <= 6; floor++)
        {
            if (floor > 1) LoadLevel(floor);
            yield return new WaitForSeconds(.4f);
            State.health = State.maxHealth;
            View.supplies.Show(true, State);
            var stone = View.trick;
            Require(stone != null && stone.button.isActiveAndEnabled && !stone.guest.gameObject.activeSelf, "Hidden on floor " + floor);
            Require(Interactable.Active.FindAll(i => i.kind == InteractKind.TrickStone).Count == 1, "Exactly one button");
            foreach (var actor in View.root.GetComponentsInChildren<Mummy>()) actor.gameObject.SetActive(false);
            var button = stone.button.transform;
            Vector3 inward = button.forward;
            Vector3 basePoint = button.position - Vector3.up * 1.32f;
            var landing = stone.guest.transform.position;
            var kind = stone.guest.kind;
            if (kind == EnemyKind.HotDog) ++dogs;
            Debug.Log("[Trick] " + floor + " " + stone.guest.roomId + " " + kind + " wall " + button.position + " landing " + landing);
            Physics.SyncTransforms();
            Require(!Physics.CheckCapsule(landing + Vector3.up * .51f, landing + Vector3.up * .84f, .49f, ~0, QueryTriggerInteraction.Ignore), "Clear landing " + floor);
            var at = basePoint + inward * 2.35f + Vector3.up * .08f;
            Player.TeleportTo(at);
            Player.transform.rotation = Quaternion.LookRotation(-inward);
            Player.Pitch = 0;
            yield return new WaitForSeconds(.3f);
            Require(Player.Target != stone.button, "No aim assist for the button");
            Player.Pitch = Mathf.Atan2(Player.view.transform.position.y - button.position.y, 2.35f) * Mathf.Rad2Deg;
            yield return new WaitForSeconds(.35f);
            Require(Player.Target == stone.button, "Target stone from the floor " + floor + " looking at " + Player.Target);
            State.weapon = "pistol";
            int rounds = State.ammo.pistol;
            if (floor == 1) ReviewFrame("loose-stone");
            yield return new WaitForSeconds(.15f);
            Mummy.Frozen = true;
            if (floor % 2 == 1) PlayerController.AttackUntil = Time.time + .24f;
            else Interact(stone.button);
            yield return new WaitForSeconds(.33f);
            Require(!stone.button.isActiveAndEnabled && stone.guest.IsHunting && stone.guest.isActiveAndEnabled, "Stone triggered " + floor);
            Require(!stone.Press(this) && rounds == State.ammo.pistol, "Only one guest, no accidental shot");
            at += inward * 1.1f;
            Player.TeleportTo(at);
            var look = landing - at;
            look.y = 0;
            Player.transform.rotation = Quaternion.LookRotation(look);
            Player.Pitch = 17;
            Mummy.Frozen = false;
            yield return new WaitForSeconds(.6f);
            ReviewFrame("toy-" + floor + "-" + kind);
            float before = State.health;
            float end = Time.time + 4;
            while (before == State.health && Time.time < end) yield return null;
            Require(State.health < before, "Guest attacks " + floor);
            if (floor == 1)
            {
                Require(SaveNow() && ContinueGame(), "Save during ambush");
                stone = View.trick;
                Require(stone.guest.isActiveAndEnabled && stone.guest.kind == kind && !stone.button.isActiveAndEnabled, "Same opponent after continue");
            }
            int id = stone.guest.netId;
            int score = State.score;
            stone.guest.TakeHit(500, Player.transform.position, false);
            Require(stone.guest.IsDead && SaveGame.Defeated.Contains(id) && State.score == score + 50, "Defeat and score");
            yield return new WaitForSeconds(.72f);
            Require(SaveNow() && ContinueGame(), "Save cleared fight");
            Require(!View.trick.button.isActiveAndEnabled && !Mummy.FindNet(id) && !View.trick.Press(this), "No repeat on continue");
        }
        Require(dogs == 2, "Two hot dogs and four ducks");
        Require(StartExpedition(1, true) && !View.trick.button.isActiveAndEnabled && !View.trick.Press(this), "Peaceful stays peaceful");
    }
}
#endif
