#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckIbis()
    {
        Require(Profiles.Create("Keeper") && StartExpedition(1, true), "Start the ibis expedition");
        yield return new WaitForSeconds(.6f);
        Take("lamp");
        State.lampOn = true;

        const string passage = "Corridor east to east-shrine/";
        Transform Gate() => View.root.Find(passage + "Guarded arch");
        Transform Arch() => View.root.Find(passage + "Ibis arch");
        var bird = View.root.Find("Hotspot ibis").GetComponent<Interactable>();
        var frame = Arch();
        var gate = Gate();
        Require(frame && gate && bird && gate.gameObject.activeInHierarchy, "Ibis, arch and closed gate present");
        var origin = frame.position;
        var forward = frame.forward;
        var observe = Vector3.Lerp(bird.transform.position, origin, .45f) - forward * 4.4f + Vector3.up * .08f;
        void ViewBoth()
        {
            Player.TeleportTo(observe);
            Player.transform.rotation = Quaternion.LookRotation(forward);
            Player.Pitch = -3;
        }

        void Walk(bool open)
        {
            var body = Player.GetComponent<CharacterController>();
            Player.TeleportTo(origin - forward * .8f + Vector3.up * .1f);
            Physics.SyncTransforms();
            body.Move(Vector3.down * .22f);
            float Move(float direction)
            {
                for (int i = 0; i < 40; i++) body.Move(forward * (.085f * direction) + Vector3.down * .04f);
                return Vector3.Dot(Player.transform.position - origin, forward);
            }
            float depth = Move(1);
            if (!open) Require(depth > 0 && depth < 1.05f, "Closed gate stops the explorer inside the arch");
            else
            {
                Require(depth > 2.2f && Move(-1) < -.45f, "Pass through the arch in both directions");
                var arch = Arch();
                Require(arch.gameObject.activeInHierarchy && arch.GetComponent<MeshRenderer>().enabled, "Stone arch remains");
            }
        }

        ViewBoth();
        yield return new WaitForSeconds(1);
        Physics.SyncTransforms();
        var blocker = gate.GetComponent<BoxCollider>();
        var face = gate.Find("Faience gate").GetComponent<MeshRenderer>();
        Require(face.enabled && face.sharedMaterial.renderQueue < 3000, "Opaque slab");
        foreach (float x in new[] { -1.49f, 0, 1.49f })
            foreach (float y in new[] { .01f, 1.65f, 3.59f })
            {
                Vector3 at = gate.position + frame.right * x + Vector3.up * y;
                Require(face.bounds.Contains(at) && blocker.Raycast(new Ray(at - forward, forward), out _, 2f),
                    "Gate spans the opening at " + x + ", " + y);
            }
        ReviewFrame("ibis-sealed");
        yield return new WaitForSeconds(.5f);
        Walk(false);
        Require(AimFromFloor(bird), "Can target the bird from the cistern floor");
        Interact(bird);
        Require(!State.flags.Contains("east-open") && gate.gameObject.activeSelf, "No entry without grain");
        yield return null;
        Require(!bird.GetComponent<VoiceTrigger>(), "The one-shot greeting has already finished");
        Take("grain");
        Require(State.Has("grain") && AimFromFloor(bird), "Carry grain to the bird");
        float shut = gate.position.y;
        Interact(bird);
        Require(State.flags.Contains("east-open") && View.ibis.Joined && State.ibisFriend,
            "Feeding after the greeting releases the seal and wins a friend");
        ViewBoth();
        yield return new WaitForSeconds(.7f);
        Require(gate.gameObject.activeSelf && gate.position.y > shut && gate.position.y < shut + 3.6f,
            "Gate rises gradually after feeding");
        yield return new WaitForSeconds(1.2f);
        Require(!gate.gameObject.activeSelf, "Gate clears the arch");
        ReviewFrame("ibis-open");
        yield return new WaitForSeconds(.55f);
        Walk(true);

        ViewBoth();
        SafeSpot = observe;
        Require(SaveNow() && ContinueGame(), "Restore the fed ibis");
        yield return null;
        Require(State.flags.Contains("east-open") && !Gate().gameObject.activeSelf, "Solved gate restores without replay");
        Walk(true);
        LoadLevel(1);
        yield return new WaitForSeconds(.35f);
        Require(Gate().gameObject.activeSelf, "Fresh floor restores the seal");
        ApplyRemoteFlag("east-open");
        yield return new WaitForSeconds(1.8f);
        Require(!Gate().gameObject.activeSelf, "Partner feeding releases the gate");
        Walk(true);
        Debug.Log("[Ibis] Checked gate coverage, feeding, movement, save restoration and remote puzzle flag");
    }
}
#endif
