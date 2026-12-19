// Models.cs
// Places the Blender models from Assets/Resources/Models (built by
// ArtSource/build_models.py) and gives them the game's HDRP materials,
// matched by the material names used in Blender.
// Returns null when a model is missing, so callers can fall back to
// the simple-shape versions in Shapes.cs.

using UnityEngine;

public static class Models
{
    public static GameObject Spawn(string name, Transform parent, Vector3 position, float scale = 1f, float yaw = 0f, Material overrideMaterial = null)
    {
        GameObject prefab = Resources.Load<GameObject>("Models/" + name);
        if (prefab == null) return null;
        GameObject model = Object.Instantiate(prefab, parent, false);
        model.name = "Model " + name;
        model.transform.localPosition = position;
        model.transform.localEulerAngles = new Vector3(0, yaw, 0);
        model.transform.localScale = Vector3.one * scale;
        foreach (Renderer part in model.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = part.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string slot = materials[i] != null ? materials[i].name : "";
                if (overrideMaterial != null) materials[i] = overrideMaterial;
                else if (name == "intro_camp" || name == "weapon_flask")
                {
                    materials[i] = Firelight.ReplaceFlame(part, i, slot, out Material replacement)
                        ? replacement : Art.Named(slot);
                }
                else materials[i] = Art.Named(slot);
            }
            part.sharedMaterials = materials;
        }
        if (name == "weapon_pistol") RevolverAction.Install(model);
        return model;
    }
}
