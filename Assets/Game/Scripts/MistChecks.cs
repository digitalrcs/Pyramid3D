#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    static float MistAt(CisternMist[] banks, Vector3 point)
    {
        foreach (var bank in banks)
        {
            if (Mathf.Abs(bank.transform.position.y - point.y) > .01f) continue;
            var mat = bank.transform.Find("Ground mist").GetComponent<MeshRenderer>().sharedMaterial;
            var map = mat.GetVector("_Map");
            var texture = (Texture2D)mat.GetTexture("_Coverage");
            var cell = Layout.Cell(point);
            return texture.GetPixel(cell.x - (int)map.x, cell.y - (int)map.y).r;
        }
        return 0;
    }

    Door CheckCoverage()
    {
        var banks = View.root.GetComponentsInChildren<CisternMist>();
        int rooms = 0, hallways = 0;
        foreach (var bank in banks)
            Require(!bank.GetComponentInChildren<Collider>(), "Mist and vents add no collision");
        foreach (var room in Level.rooms)
        {
            bool covered = MistAt(banks, WorldBuilder.Center(room)) > .5f;
            foreach (var trap in Level.traps)
                if (trap.room == room.id) Require(!covered, "Clear trap in " + room.name);
            if (covered) rooms++;
        }
        Door approach = null;
        foreach (var route in Layout.Routes)
        {
            if (route.straight || route.a.face.y != route.b.face.y)
            {
                Require(MistAt(banks, route.a.face + route.a.outward * 2) < .01f, "Clear hazard or stairs");
                continue;
            }
            if (route.line.Count < 4) continue;
            foreach (var door in new[] { route.a, route.b })
                Require(MistAt(banks, door.face - door.outward * (Layout.WallThickness * .5f)) > .5f,
                    "Continuous mist through " + door.room + " threshold");
            foreach (var cell in route.line)
                Require(MistAt(banks, Layout.CellCentre(cell, route.a.face.y)) > .5f, "Covered hall including bends");
            hallways++;
            if (approach == null || route.b.room == "east") approach = route.b;
        }
        Require(rooms >= 3 && hallways >= 2 && approach != null, "Mist across level " + Level.number);
        Debug.Log("[Mist] Floor " + Level.number + ": " + rooms + " rooms, " + hallways + " halls");
        return approach;
    }

    IEnumerator CheckMist()
    {
        Require(Profiles.Create("Reeds") && StartExpedition(1, true), "Cistern expedition");
        Take("lamp");
        State.lampOn = true;
        PlayerController.LookEnabled = false;
        Hud.Hidden = true;
        var approach = CheckCoverage();
        var mist = View.root.GetComponentInChildren<CisternMist>();
        var centre = WorldBuilder.Center(LevelLoader.FindRoom(Level, "east"));
        var air = mist.transform.Find("Ground mist").GetComponent<MeshRenderer>();
        Require(mist.transform.childCount == 5 && air.sharedMaterial.shader.isSupported, "Four vents and supported volume");
        Require(MistAt(new[] { mist }, centre) > .95f, "Deep mist at cistern");
        void Pose(Vector3 at, Vector3 toward, float pitch)
        {
            Player.TeleportTo(at + Vector3.up * .08f);
            Player.transform.rotation = Quaternion.LookRotation(toward);
            Player.Pitch = pitch;
        }
        Pose(approach.face + approach.outward * 3.1f, -approach.outward, 14);
        yield return new WaitForSecondsRealtime(2);
        Require(air.enabled, "Fog visible on approach");
        ReviewFrame("mist-hall");
        yield return new WaitForSecondsRealtime(.75f);
        Pose(centre + Vector3.back * 4.9f, Vector3.forward, 13);
        yield return new WaitForSecondsRealtime(1.35f);
        ReviewFrame("mist-cistern");
        yield return new WaitForSecondsRealtime(.7f);
        Pose(centre + new Vector3(-1.92f, 0, -2.15f), Vector3.forward, 43);
        yield return new WaitForSecondsRealtime(1);
        ReviewFrame("mist-vent");
        yield return new WaitForSecondsRealtime(.75f);
        Vector4 basin = air.sharedMaterial.GetVector("_Basin");
        Require(basin.z > 1 && basin.w > 0, "The cistern rim has a mist source");
        Pose(new Vector3(basin.x - 3.55f, centre.y, basin.y - .42f), new Vector3(1, 0, .13f), 16);
        yield return new WaitForSecondsRealtime(1.1f);
        ReviewFrame("mist-basin");
        yield return new WaitForSecondsRealtime(.75f);
        if (!Player.ThirdPerson) Player.ToggleView();
        Pose(centre + Vector3.back * 1.6f, Vector3.forward, 12);
        yield return new WaitForSecondsRealtime(.75f);
        var body = Player.GetComponent<CharacterController>();
        float until = Time.time + 2.3f;
        while (Time.time < until)
        {
            body.Move(Vector3.forward * (1.32f * Time.deltaTime));
            yield return null;
        }
        Require(Player.transform.position.z > centre.z + .8f && air.enabled, "Walk through the mist in third person");
        ReviewFrame("mist-walk");
        yield return new WaitForSecondsRealtime(.8f);
        Player.ToggleView();
        Pose(centre + Vector3.right * 2, new Vector3(-.36f,0,1), 12);
        yield return new WaitForSecondsRealtime(1);
        ReviewFrame("mist-arch");
        yield return new WaitForSecondsRealtime(.75f);
        void Fog(bool on)
        {
            Settings.Current.volumetricFog = on;
            Settings.Apply();
        }
        float Strength(MeshRenderer layer) => layer.sharedMaterial.GetVector("_Flow").x;
        Fog(false);
        yield return new WaitForSeconds(.75f);
        Require(air.enabled && Strength(air) > .91f, "The bank lingers after shutoff");
        yield return new WaitForSeconds(7.5f);
        Require(!air.enabled, "Settled bank stops rendering");
        ReviewFrame("mist-clear");
        yield return new WaitForSecondsRealtime(.65f);
        Fog(true);
        // The springs take 1.2 seconds to reach full output while the bank
        // starts accumulating, so half depth is reached at about 1.6 seconds.
        yield return new WaitForSeconds(1.6f);
        Require(air.enabled && Strength(air) > .3f && Strength(air) < .7f, "Mist returns gradually");
        yield return new WaitForSeconds(1.2f);
        Require(Strength(air) > .99f, "Full bank restored");
        for (int number = 2; number <= 6; number++)
        {
            JumpToLevel(number);
            yield return new WaitForSecondsRealtime(.65f);
            Require(!mist, "Old mist unloaded");
            approach = CheckCoverage();
            mist = View.root.GetComponentInChildren<CisternMist>();
            Pose(approach.face - approach.outward, approach.outward, 15);
            yield return new WaitForSecondsRealtime(.9f);
            ReviewFrame("mist-hall-" + number);
            yield return new WaitForSecondsRealtime(.55f);
            int outlets = 0;
            foreach (var bank in View.root.GetComponentsInChildren<CisternMist>())
            {
                var outlet = bank.transform.Find("Lotus ceiling vent");
                var plume = bank.transform.Find("Falling mist");
                if (!outlet && !plume) continue;
                ++outlets;
                Require(number == 2 && outlet && plume, "One complete ceiling source in Sluice works");
                var room = LevelLoader.FindRoom(Level, "west");
                centre = WorldBuilder.Center(room);
                var falling = plume.GetComponent<MeshRenderer>();
                var floor = bank.transform.Find("Ground mist").GetComponent<MeshRenderer>();
                Require((outlet.position - centre - Vector3.up * room.height).sqrMagnitude < .001f
                    && Mathf.Abs(falling.bounds.max.y - outlet.position.y + .13f) < .01f
                    && Mathf.Abs(falling.bounds.min.y - centre.y) < .01f
                    && MistAt(new[] { bank }, centre) > .95f, "Ceiling down to deep bank");
                Pose(centre + Vector3.back * 4.9f, Vector3.forward, -13);
                yield return new WaitForSecondsRealtime(1.5f);
                Require(falling.enabled && floor.enabled, "Visible cascade and floor");
                ReviewFrame("mist-fall");
                yield return new WaitForSecondsRealtime(.6f);
                Pose(centre + Vector3.back * 1.65f, Vector3.forward, -64);
                yield return new WaitForSecondsRealtime(.95f);
                ReviewFrame("mist-ceiling");
                yield return new WaitForSecondsRealtime(.55f);
                Pose(centre + Vector3.back * 4.9f, Vector3.forward, -9);
                Fog(false);
                yield return new WaitForSeconds(1.65f);
                Require(falling.enabled && floor.enabled && Strength(floor) > .8f, "Last puff in flight");
                ReviewFrame("mist-drain");
                yield return new WaitForSeconds(4f);
                float residual = Strength(floor);
                Require(!falling.enabled && floor.enabled && residual > .13f && residual < .32f,
                    "Mist remains below the empty outlet");
                ReviewFrame("mist-settle");
                Fog(true);
                yield return new WaitForSeconds(1.2f);
                var history = (Texture2D)falling.sharedMaterial.GetTexture("_Outflow");
                Require(falling.enabled && history.GetPixel(0, 0).r > .99f
                    && history.GetPixel(history.width / 2, 0).r < .01f
                    && Mathf.Abs(Strength(floor) - residual) < .02f, "New puff at ceiling, floor still settling");
                ReviewFrame("mist-restart");
                yield return new WaitForSeconds(1.2f);
                Require(Mathf.Abs(Strength(floor) - residual) < .02f, "No refill before touchdown");
                ReviewFrame("mist-descend");
                yield return new WaitForSeconds(3.35f);
                Require(Strength(floor) > .99f && falling.enabled, "Both layers restored");
                // A quick reversal leaves a break between two descending puffs.
                Fog(false);
                yield return new WaitForSeconds(1.2f);
                Fog(true);
                yield return new WaitForSeconds(.9f);
                Require(history.GetPixel(0, 0).r > .99f && history.GetPixel(history.width / 4, 0).r < .01f
                    && history.GetPixel(history.width / 2, 0).r > .99f, "Two independent falling puffs");
                ReviewFrame("mist-gap");
                yield return new WaitForSeconds(4.3f);
                Player.ToggleView();
                Pose(centre + Vector3.back * 1.5f, Vector3.forward, 8);
                yield return new WaitForSecondsRealtime(.7f);
                until = Time.time + 2.25f;
                while (Time.time < until)
                {
                    body.Move(Vector3.forward * (1.38f * Time.deltaTime));
                    yield return null;
                }
                Require(falling.enabled && floor.enabled && Player.transform.position.z > centre.z + .9f,
                    "Restored fog, walked through falling stream");
                ReviewFrame("mist-through");
                yield return new WaitForSecondsRealtime(.7f);
                Player.ToggleView();
            }
            Require(outlets == (number == 2 ? 1 : 0), "Ceiling vent count on level " + number);
            var store = WorldBuilder.Center(LevelLoader.FindRoom(Level, "x-store"));
            Pose(store + Vector3.back * 3.9f, Vector3.forward, 17);
            yield return new WaitForSecondsRealtime(.85f);
            ReviewFrame("mist-room-" + number);
            yield return new WaitForSecondsRealtime(.55f);
        }
    }
}
#endif
