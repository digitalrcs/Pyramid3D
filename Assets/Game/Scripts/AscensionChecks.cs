#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckAscent()
    {
        Require(Profiles.Create("Sunrise") && StartExpedition(1, true), "Portal expedition");
        Take("lamp");
        State.lampOn = true;
        yield return new WaitForSecondsRealtime(1.5f);
        Require(!EnterPortal() && !Ascending, "A closed portal cannot advance");
        var settings = Settings.Current;
        for (int level = 1; level < 6; level++)
        {
            bool third = level % 2 == 0;
            if (Player.ThirdPerson != third) Player.ToggleView();
            settings.cameraShake = level != 3;
            settings.finisherCamera = level != 4;
            var portal = Portal.Current;
            Require(portal && State.level == level, "Portal present on floor " + level);
            var cloud = portal.transform.Find("Swirling blue mist");
            Require(cloud && !cloud.gameObject.activeSelf && !cloud.GetComponent<Collider>(),
                "Closed portal has no mist or blocking volume");
            var fog = settings.volumetricFog;
            if (level == 5) settings.volumetricFog = false;
            ForceOpenGate();
            Player.TeleportTo(portal.Centre + portal.transform.forward * 3.45f + Vector3.up * .08f);
            Player.transform.rotation = Quaternion.LookRotation(-portal.transform.forward);
            yield return new WaitForSecondsRealtime(1.25f);
            Require(!Ascending, "Gate alone does not start ascent");
            var mist = cloud.GetComponent<MeshRenderer>().sharedMaterial;
            var flow = mist.GetVector("_Flow");
            Require(cloud.gameObject.activeInHierarchy && mist.shader.isSupported &&
                mist.GetTexture("_Eddies") is Texture3D && flow.y > .5f && flow.w > 0,
                "Open portal keeps its blue mist even with ambient fog disabled");
            ReviewFrame("gate-" + level);
            yield return new WaitForSecondsRealtime(.22f);
            Require(mist.GetVector("_Flow").x > flow.x, "Portal current moves before contact");
            settings.volumetricFog = fog;
            var probe = level == 1 && !Sound.Muted ? Player.view.gameObject.AddComponent<MixProbe>() : null;
            if (probe) probe.Begin();
            Player.TeleportTo(portal.Centre + portal.transform.forward * 1.18f + Vector3.up * .05f);
            Player.transform.rotation = Quaternion.LookRotation(-portal.transform.forward);
            yield return Await(() => Ascending, "Portal contact", 3f);
            Require(!EnterPortal() && Paused && State.level == level, "Block repeated entry before transfer");
            ApplyRemotePortal(level);
            yield return Await(() => Passage.Age > .82f, "Surrounded in light", 3f);
            Require(State.level == level && Passage.Departing && Passage.Cover == 0, "Beam before the crossing");
            if (level == 3 || level == 4) Require(!Passage.WideShot, "Respect camera settings");
            if (probe) Require(AscentPlaying("Rising stone") && AscentPlaying("Sun barque"), "Beam sound and music");
            ReviewFrame("lift-" + level);
            yield return Await(() => State.level != level, "Arrive under cover", 4f);
            Require(Ascending && Passage.Cover >= .999f && State.level == level + 1 && !LevelFinished, "Exactly one covered load");
            ReviewFrame("crossing-" + level);
            yield return Await(() => Passage.Age > 2.58f, "Arrival glimmer", 3f);
            ReviewFrame("arrival-" + level);
            if (probe) Require(AscentPlaying("Threshold bells"), "Arrival bells");
            yield return Await(() => !Ascending, "Return control", 3f);
            Require(!cloud && !mist, "Portal mist released after transfer");
            Require(!Paused && Time.timeScale == 1 && Player.ThirdPerson == third && State.Has("lamp"), "Control, perspective and lamp restored");
            ApplyRemotePortal(level);
            Require(!Ascending && State.level == level + 1 && SaveNow(), "Ignore a late peer event and save the new floor");
            yield return new WaitForSecondsRealtime(.52f);
            if (probe)
            {
                float peak = probe.Save();
                Require(peak > .02f && peak < 1f, "Audible transfer without clipping");
                Destroy(probe);
            }
        }
        Require(!EnterPortal() && !Ascending && State.level == 6, "Final chamber uses its own ending");
        JumpToLevel(2);
        ForceOpenGate();
        Require(EnterPortal(), "Begin an interrupted ascent");
        JumpToLevel(4);
        yield return new WaitForSecondsRealtime(Ascension.Duration + .1f);
        Require(!Ascending && State.level == 4 && !Paused, "A developer jump cancels the old portal");
    }

    bool AscentPlaying(string name)
    {
        foreach (var source in GetComponents<AudioSource>())
            if (source.clip && source.clip.name == name && source.volume > 0 && source.isPlaying) return true;
        return false;
    }
}
#endif
