#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckSurprises()
    {
        Require(Profiles.Create("Collector") && StartExpedition(1), "Start a normal run");
        // The foreground test controls the view. A real mouse or gamepad
        // must not turn the explorer while we check a precise, unassisted hit.
        bool lookEnabled = PlayerController.LookEnabled;
        PlayerController.LookEnabled = false;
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
            Debug.Log("[Trick] " + floor + " " + stone.guest.roomId + " " + kind + " wall " + button.position + " landing " + landing + " seed " + State.layoutSeed);
            Physics.SyncTransforms();
            Require(stone.block && stone.block.GetComponent<MeshRenderer>().enabled &&
                    !stone.block.GetComponentInChildren<Collider>(), "Carved push stone has no blocking collider");
            var panel = stone.block.parent;
            var wall = panel.GetComponentInChildren<BoxCollider>();
            Require(wall.Raycast(new Ray(button.position + inward, -inward), out var face, 1.5f) &&
                    Vector3.Dot(face.normal, inward) > .99f, "Aligned with the inner wall " + floor);
            Vector3 raised = stone.block.position;
            Require(Vector3.Dot(raised - face.point, inward) > .03f && stone.button.Shape.bounds.Contains(raised - inward * .01f),
                "Visible stone sits in the interaction volume");
            Require(!Physics.CheckCapsule(landing + Vector3.up * .51f, landing + Vector3.up * .84f, .49f, ~0, QueryTriggerInteraction.Ignore), "Clear landing " + floor);
            var at = basePoint + inward * 2.35f + Vector3.up * .08f;
            Player.TeleportTo(at);
            Player.transform.rotation = Quaternion.LookRotation(-inward);
            Player.Pitch = 0;
            yield return new WaitForSeconds(.3f);
            Require(Player.Target != stone.button, "No aim assist for the button");
            // Aim at the visible face from the settled eye position, including
            // any displacement by the character controller after teleporting.
            var eye = Player.view.transform;
            Vector3 aim = raised - eye.position;
            Vector3 horizontal = Vector3.ProjectOnPlane(aim, Vector3.up);
            Player.transform.rotation = Quaternion.LookRotation(horizontal);
            Player.Pitch = Mathf.Atan2(-aim.y, horizontal.magnitude) * Mathf.Rad2Deg;
            yield return new WaitForSeconds(.35f);
            if (Player.Target != stone.button)
            {
                Debug.Log("[Trick] Aim from " + eye.position + " along " + Player.AimDirection + " toward " + raised);
                foreach (var hit in Physics.RaycastAll(eye.position, Player.AimDirection, 3.5f, ~0, QueryTriggerInteraction.Collide))
                    Debug.Log("[Trick] Hit " + hit.collider.name + " at " + hit.point + " distance " + hit.distance);
            }
            Require(Player.Target == stone.button, "Target stone from the floor " + floor + " looking at " + Player.Target);
            State.weapon = "pistol";
            int rounds = State.ammo.pistol;
            if (floor == 1) ReviewFrame("loose-stone");
            yield return new WaitForSeconds(.15f);
            Mummy.Frozen = true;
            if (floor % 2 == 1) PlayerController.AttackUntil = Time.time + .24f;
            else Interact(stone.button);
            yield return new WaitForSeconds(.13f);
            if (floor == 1) ReviewFrame("loose-stone-moving");
            yield return new WaitForSeconds(.29f);
            Require(!stone.button.isActiveAndEnabled && stone.guest.IsHunting && stone.guest.isActiveAndEnabled, "Stone triggered " + floor);
            Vector3 pressed = stone.block.position;
            Require(stone.block.gameObject.activeInHierarchy && Vector3.Dot(pressed - face.point, inward) < -.04f &&
                    Vector3.Dot(raised - pressed, inward) > .10f, "Stone slides into the wall");
            if (floor == 1)
            {
                ReviewFrame("loose-stone-pressed");
                yield return new WaitForSeconds(.15f);
            }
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
            Require(View.trick.block && Vector3.Distance(View.trick.block.position, pressed) < .001f,
                "Stone stays recessed after reloading");
        }
        Require(dogs == 2, "Two hot dogs and four ducks");
        Require(StartExpedition(1, true) && !View.trick.block && !View.trick.button.isActiveAndEnabled &&
                !View.trick.Press(this), "Peaceful leaves an uninterrupted wall");
        PlayerController.LookEnabled = lookEnabled;
    }
}
#endif
