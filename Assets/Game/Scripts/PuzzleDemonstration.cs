using UnityEngine;

// A successful action gets a short, local performance. The puzzle flag and
// FlagReactor still own all gameplay, including the final state on Continue.
internal sealed class PuzzleDemonstration : MonoBehaviour
{
    string item, mechanism;
    Transform tool, stream, sheet, beam;
    Renderer water;
    Vector3 restingPosition;
    Quaternion restingRotation;
    bool installed;
    float age, duration = 1.35f;

    // Call once after refreshing the newly solved flag. The four crossing
    // props have their own responses. Every other carried tool is listed here.
    internal static void Play(Transform hotspot, PuzzleData puzzle)
    {
        if (!hotspot || puzzle?.needs == null || puzzle.needs.Length == 0 ||
            puzzle.hotspot is "ring" or "ledge" or "plate" or "ibis") return;
        string item = puzzle.needs[0];
        string part;
        switch (item)
        {
            case "bronze key": part = "Key"; break;
            case "stone weight": part = "Weight"; break;
            case "brass cog": part = "Model brass_cog"; break;
            case "copper rod": part = "Conductor"; break;
            case "reed flute": part = "Reed"; break;
            case "bottle": case "oil flask": case "iron weight": case "stone cube": case "feather":
            case "polishing cloth": case "star chart": case "wooden mallet": case "bronze mirror":
                part = null;
                break;
            default: return;
        }

        // Reuse the prop that has just appeared so there is never a second
        // key, cog, etc. sitting in the socket during the approach.
        GameObject fitted = part == null ? null : Props.Child(hotspot.gameObject, part);
        if (!fitted && part == "Reed") fitted = hotspot.Find("Glowing reed")?.gameObject;
        if (part != null && !fitted) return;
        Transform stage = Shapes.Root("Using " + item, hotspot, Vector3.zero).transform;
        // The serpent turns and glides aside. Keep the mirror at the spot
        // where the explorer held it up instead of carrying it away too.
        if (puzzle.hotspot == "serpent") stage.SetParent(hotspot.parent, true);
        var action = stage.gameObject.AddComponent<PuzzleDemonstration>();
        action.item = item;
        action.mechanism = puzzle.hotspot;
        action.installed = fitted != null;
        action.tool = fitted ? fitted.transform : Shapes.ItemModel(item, stage).transform;
        action.restingPosition = action.tool.localPosition;
        action.restingRotation = action.tool.localRotation;
        action.Prepare(hotspot);
        action.Pose(0);
    }

    void Prepare(Transform hotspot)
    {
        switch (mechanism)
        {
            case "weightplate": duration = .68f; break; // Plate finishes sinking at .8 s.
            case "keyhole": duration = 1.05f; break;
            case "bell": duration = 1.62f; break;
            case "scales": beam = Props.Child(hotspot.gameObject, "Beam")?.transform; break;
            case "basin": case "wheel":
                if (mechanism == "basin") water = Props.Child(hotspot.gameObject, "Water")?.GetComponent<Renderer>();
                Color liquid = mechanism == "basin" ? new Color(.44f,.81f,.95f) : new Color(.92f,.53f,.1f);
                stream = Shapes.Part(PrimitiveType.Cylinder, "Pour", transform, Vector3.zero, Vector3.one,
                    Art.Glow(liquid, .13f)).transform;
                break;
            case "engine":
                if (item == "star chart") OpenChart();
                break;
        }
    }

    // The inventory scroll is the moving lower roller. A papyrus sheet
    // unfurls to show Orion's shoulders, three belt stars and feet.
    void OpenChart()
    {
        sheet = Shapes.Root("Orion", transform, new Vector3(.29f,1.48f,.99f)).transform;
        Shapes.Part(PrimitiveType.Cube, "Papyrus", sheet, new Vector3(0,-.205f,0),
            new Vector3(.47f,.41f,.009f), Art.Named("papyrus"));
        var blue = Art.Named("lapis");
        var gold = Art.Glow(new Color(1,.79f,.35f), .34f);
        Vector3 left = new Vector3(-.056f,-.19f,.009f), right = new Vector3(.056f,-.22f,.009f);
        for (int i = 0; i < 7; i++)
        {
            Vector3 star = i < 3 ? Vector3.Lerp(left,right,i*.5f) :
                new Vector3(i % 2 == 0 ? .145f : -.145f, (i < 5 ? -.065f : -.35f) + (i%2)*.024f, .009f);
            Vector3 end = i % 2 == 0 ? right : left;
            if (i == 0) end = right;
            if (i == 0 || i >= 3)
                Shapes.Part(PrimitiveType.Cube, "Ink", sheet, (star+end)*.5f,
                    new Vector3(.009f,(star-end).magnitude,.004f), blue).transform.localRotation =
                        Quaternion.FromToRotation(Vector3.up, star-end);
            Shapes.Part(PrimitiveType.Sphere, "Star", sheet, star, new Vector3(.035f,.035f,.016f), gold);
        }
    }

    static float Ease(float t, float from, float to) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));

    // Sample moving bowls and scales after FlagReactor has updated them.
    void LateUpdate()
    {
        age += Time.deltaTime;
        if (!tool || age >= duration) { Destroy(gameObject); return; }
        Pose(age / duration);
    }

    void OnDisable()
    {
        if (installed && tool) tool.SetLocalPositionAndRotation(restingPosition, restingRotation);
    }

    void Pose(float t)
    {
        if (installed) { Fit(t); return; }
        float lift = Ease(t,0,.16f) * (1 - Ease(t,.82f,1));
        tool.localScale = Vector3.one * Mathf.Max(.001f,lift);
        switch (item)
        {
            case "bottle" when mechanism == "cistern":
                float dip = Ease(t,.08f,.42f) * (1 - Ease(t,.55f,.88f));
                tool.SetLocalPositionAndRotation(new Vector3(.32f-.15f*dip,.93f-.495f*dip,1.04f-.22f*dip),
                    Quaternion.Euler(0,0,84*dip));
                break;
            case "oil flask": case "bottle": Pour(t); break;
            case "iron weight": case "stone cube": case "feather":
                float drop = 1 - Ease(t,.1f,.54f);
                Quaternion tilt = beam ? beam.localRotation : Quaternion.identity;
                Vector3 pan = new Vector3(0,2.3f,0) + tilt * new Vector3(.75f,-.55f,.049f);
                bool feather = item == "feather";
                tool.SetLocalPositionAndRotation(pan + new Vector3(-.18f,.31f,.48f)*drop,
                    tilt * Quaternion.Euler(0,feather ? 78 : 0,feather ? 35 + 20*drop : 18*drop));
                break;
            case "polishing cloth":
                float arc = Ease(t,.05f,.95f) * 4 * Mathf.PI;
                tool.SetLocalPositionAndRotation(new Vector3(.27f*Mathf.Cos(arc),1.6f+.26f*Mathf.Sin(arc),.04f+.2f*(1-lift)),
                    Quaternion.AngleAxis(-22*Mathf.Sin(arc),Vector3.forward) * Quaternion.Euler(90,0,0));
                break;
            case "wooden mallet":
                // Sun, River, Moon. The three marked points on the bell
                // are 0.18 m apart in the 1.1x model.
                float beat = t*3;
                float strike = Mathf.Pow(Mathf.Sin(beat*Mathf.PI),4);
                float x = .198f * (1 - Ease(beat,.68f,1.32f) - Ease(beat,1.68f,2.32f));
                Vector3 mark = new Vector3(x,1.912f,.478f-.033f*Mathf.Abs(x)/.198f);
                Vector3 grip = mark - Quaternion.Euler(-50,0,22) * (Vector3.up*.504f);
                tool.SetLocalPositionAndRotation(grip, Quaternion.Euler(-10-40*strike,0,22));
                break;
            case "bronze mirror":
                Vector3 hold = mechanism == "serpent" ? new Vector3(.32f,1.46f,1.06f) : new Vector3(.39f,.81f,-.19f);
                tool.SetLocalPositionAndRotation(hold + Vector3.down * (.24f*(1-lift)),
                    Quaternion.Euler(-12,Mathf.Lerp(-40,24,Ease(t,.18f,.78f)),-8));
                break;
            case "star chart":
                float spread = Ease(t,.14f,.44f) * (1 - Ease(t,.73f,.9f));
                sheet.localScale = new Vector3(lift,Mathf.Max(.001f,spread),lift);
                tool.SetLocalPositionAndRotation(sheet.localPosition - Vector3.up * (.41f*spread),
                    Quaternion.Euler(0,0,0));
                break;
        }
    }

    void Fit(float t)
    {
        float remaining = 1 - Ease(t,0,.75f);
        Vector3 from = new Vector3(.27f,.23f,.38f) * remaining;
        float turn = 38 * remaining;
        switch (item)
        {
            case "bronze key":
                from = new Vector3(-.19f,.16f,0) * (1 - Ease(t,0,.28f)) + Vector3.forward * (.27f*(1-Ease(t,.24f,.55f)));
                turn = -90 * (1 - Ease(t,.5f,.86f));
                break;
            case "stone weight": from = new Vector3(.21f,.74f,.32f)*remaining; turn = 0; break;
            case "brass cog": turn = -120 * (1 - Ease(t,.36f,.94f)); break;
            case "copper rod": turn = -72 * (1 - Ease(t,.05f,.6f)); break;
            case "reed flute":
                from = new Vector3(.18f,-.15f,.58f) * (1 - Ease(t,.52f,.9f));
                turn = (64 + 5*Mathf.Sin(6*Mathf.PI*t)) * (1 - Ease(t,.46f,.85f));
                break;
        }
        tool.SetLocalPositionAndRotation(restingPosition + from, Quaternion.AngleAxis(turn,Vector3.forward)*restingRotation);
    }

    void Pour(float t)
    {
        bool oil = item == "oil flask";
        float surface = water ? water.bounds.max.y - transform.position.y : 1.48f;
        Vector3 hit = oil ? new Vector3(0,1.64f,-.32f) : new Vector3(.18f,surface,.41f);
        float tip = Ease(t,.09f,.36f) * (1 - Ease(t,.67f,.88f));
        Quaternion angle = Quaternion.Euler(0,0,120*tip);
        Vector3 spout = hit + Vector3.up*.31f;
        Vector3 tipped = spout - angle * (Vector3.up * (oil ? .35f : .36f));
        tool.SetLocalPositionAndRotation(Vector3.Lerp(hit + new Vector3(.42f,.22f,.21f),tipped,tip),angle);
        float flow = Ease(t,.36f,.45f) * (1 - Ease(t,.59f,.67f));
        stream.localPosition = spout - Vector3.up * (.155f*flow);
        stream.localScale = new Vector3(.027f,.155f,.027f) * flow;
    }
}
