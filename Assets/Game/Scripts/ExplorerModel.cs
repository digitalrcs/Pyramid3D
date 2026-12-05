// ExplorerModel.cs
// Version 2.15: the realistic Oklahoma Smith. One place that spawns the explorer for
// the player (third person), the co-op partner and the intro film.
//
// anim_explorer.fbx is a MakeHuman (CC0) man in khaki, rigged with the game-engine
// skeleton (hand_r, hand_l ...) and animated with the Quaternius Universal Animation
// Library (CC0) moves, renamed to the game's clip names (idle, walk, attack_light ...).
// See ArtSource/explorer/README.md for how it is built.
//
// It carries four levels of detail. The graphics preset decides the finest one used:
//   Ultra, High   LOD0 (about 200k triangles) close up, then LOD1..3 with distance
//   Medium        starts at LOD1 (about 50k)
//   Low           starts at LOD2 (about 15k)
// If the file is missing, the older hand-built model (anim_oklahoma.fbx) is used.

using UnityEngine;

public static class ExplorerModel
{
    // True for the realistic model, false for the older one.
    public static bool IsRealistic(GameObject model) => model != null && model.name.EndsWith("anim_explorer");

    public static GameObject Spawn(Transform parent, Vector3 position, float scale = 1f, float yaw = 0f)
    {
        GameObject model = Models.Spawn("anim_explorer", parent, position, scale, yaw);
        if (model != null) { ApplyDetail(model); return model; }
        model = Models.Spawn("anim_oklahoma", parent, position, scale, yaw);
        if (model != null) model.transform.localScale = new Vector3(-scale, scale, scale);   // The old rig's weapon hand is on its left.
        return model;
    }

    // The bone that holds the weapon (and the bow hand).
    public static Transform RightHand(CharacterAnimation acting, GameObject model) =>
        acting == null ? null : IsRealistic(model) ? acting.Bone("hand_r") : acting.Bone("hand.R");

    public static Transform LeftHand(CharacterAnimation acting, GameObject model) =>
        acting == null ? null : IsRealistic(model) ? acting.Bone("hand_l") : acting.Bone("hand.L");

    // Places a held weapon in the fist, for either model.
    public static void Grip(GameObject held, GameObject model, string weaponId)
    {
        if (IsRealistic(model))
        {
            held.transform.localPosition = GripPosition;
            held.transform.localRotation = Quaternion.Euler(GripAngles);
        }
        else
        {
            held.transform.localPosition = new Vector3(-0.04f, 0.126f, 0.01f);
            held.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }
        if (weaponId == "spear") held.transform.localPosition += held.transform.localRotation * Vector3.forward * -0.5f;
    }

    // The grip point and angle in hand_r's space (fingers along the bone's Y axis).
    public static Vector3 GripPosition = new Vector3(0.02f, 0.09f, 0.03f);
    public static Vector3 GripAngles = new Vector3(0f, 0f, 90f);

    // Developer console commands for checking the model (DevConsole passes on any it does not know):
    //   thirdperson            switch between first and third person
    //   act CLIP               play one of the explorer's moves (act walk, act attack_heavy ...)
    //   spin DEGREES           turn the model alone, to see his face from the third-person camera
    //   grip X Y Z AX AY AZ    move the held weapon in his hand (metres, degrees)
    // Returns the reply to print, or null if the command is not one of these.
    public static string Command(string command, string rest)
    {
        PlayerController player = GameController.Instance != null ? GameController.Instance.Player : null;
        if (player == null) return null;
        CharacterAnimation acting = player.GetComponentInChildren<CharacterAnimation>(true);
        string[] n = rest.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        float F(int i) => i < n.Length && float.TryParse(n[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f;
        switch (command)
        {
            case "thirdperson": player.ToggleView(); return player.ThirdPerson ? "Third person." : "First person.";
            case "act":
                if (acting == null || !acting.Has(rest)) return "No move called " + rest + ".";
                acting.Play(rest, 0.1f, 1f, false);
                return "Playing " + rest + ".";
            case "spin":
                if (acting == null) return "No model.";
                acting.transform.localEulerAngles = new Vector3(0, F(0), 0);
                return "Model turned " + F(0) + " degrees.";
            case "grip":
                GripPosition = new Vector3(F(0), F(1), F(2));
                GripAngles = new Vector3(F(3), F(4), F(5));
                Transform hand = acting != null ? acting.Bone("hand_r") : null;
                if (hand == null) return "No hand_r bone.";
                foreach (Transform held in hand) { held.localPosition = GripPosition; held.localRotation = Quaternion.Euler(GripAngles); }
                return "Grip " + GripPosition.ToString("F3") + " " + GripAngles.ToString("F0") + ".";
        }
        return null;
    }

    // Chooses the finest level of detail the graphics preset allows.
    public static void ApplyDetail(GameObject model)
    {
        LODGroup group = model.GetComponentInChildren<LODGroup>();
        if (group == null) return;
        int preset = Settings.Current != null ? Settings.Current.preset : 2;
        int finest = preset == 0 ? 2 : preset == 1 ? 1 : 0;      // Low, Medium, High/Ultra/Custom.
        LOD[] lods = group.GetLODs();
        if (finest <= 0 || lods.Length <= finest) return;
        // Hide the finer meshes and let the coarser ones cover the same distances.
        for (int i = 0; i < finest; i++)
            foreach (Renderer r in lods[i].renderers) if (r != null) r.gameObject.SetActive(false);
        LOD[] kept = new LOD[lods.Length - finest];
        for (int i = 0; i < kept.Length; i++)
        {
            kept[i] = lods[i + finest];
            kept[i].screenRelativeTransitionHeight = lods[i].screenRelativeTransitionHeight;
        }
        group.SetLODs(kept);
        group.RecalculateBounds();
    }
}
