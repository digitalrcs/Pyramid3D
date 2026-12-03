// RemoteExplorer.cs
// The other explorer in a co-op game: Oklahoma Smith's rigged model, moved
// smoothly to where the other PC says it is, walking or running to match,
// with their name floating above. Enemies on the host hunt it like the
// local explorer (see Mummy.cs).

using UnityEngine;

public class RemoteExplorer : MonoBehaviour
{
    public string explorerName;
    CharacterAnimation acting;
    Vector3 target, lastPosition;
    float targetYaw;
    bool hasTarget, fallen;
    public bool Fallen => fallen;
    GameObject[] weaponsInHand;

    public static RemoteExplorer Create(string name)
    {
        GameObject root = new GameObject("Second explorer");
        RemoteExplorer remote = root.AddComponent<RemoteExplorer>();
        remote.explorerName = name;
        // Looking at them and pressing E opens the trade screen (PartnerTrade.cs).
        Interactable trade = root.AddComponent<Interactable>();
        trade.kind = InteractKind.Partner;
        trade.label = name;
        GameObject model = Models.Spawn("anim_oklahoma", root.transform, Vector3.zero);
        remote.acting = CharacterAnimation.Attach(model);
        if (model != null) model.transform.localScale = new Vector3(-1f, 1f, 1f);    // As for the local explorer.
        else Shapes.Part(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0, 0.9f, 0), new Vector3(0.6f, 0.9f, 0.6f), Art.Named("linen_cloth"));
        CapsuleCollider body = root.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        body.radius = 0.35f;
        body.center = new Vector3(0, 0.9f, 0);
        Rigidbody still = root.AddComponent<Rigidbody>();
        still.isKinematic = true;
        if (remote.acting != null) remote.acting.Loop("idle");
        return remote;
    }

    public void SetTarget(Vector3 position, float yaw, string weapon, bool down)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!hasTarget) { transform.position = position; lastPosition = position; }
        hasTarget = true;
        target = position;
        targetYaw = yaw;
        if (down != fallen)
        {
            fallen = down;
            if (acting != null) acting.Play(down ? "death" : "idle", 0.2f, 1f, down);
        }
    }

    public void Hide() { gameObject.SetActive(false); hasTarget = false; }

    public void Act(string clip) { if (acting != null && acting.Has(clip)) acting.Play(clip, 0.1f, 1f, false); }

    void Update()
    {
        if (!hasTarget) return;
        transform.position = Vector3.Lerp(transform.position, target, Mathf.Clamp01(Time.deltaTime * 12f));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, targetYaw, 0), Mathf.Clamp01(Time.deltaTime * 12f));
        if (acting == null || fallen) return;
        Vector3 step = transform.position - lastPosition;
        lastPosition = transform.position;
        step.y = 0;
        float pace = Time.deltaTime > 0f ? step.magnitude / Time.deltaTime : 0f;
        if (pace > 5f) acting.Loop("run", 0.2f, 1f);
        else if (pace > 0.4f) acting.Loop("walk", 0.2f, Mathf.Clamp(pace / 3f, 0.6f, 1.4f));
        else acting.Loop("idle", 0.3f);
    }

    // The name above their head.
    void OnGUI()
    {
        Camera view = Camera.main;
        if (view == null || !hasTarget) return;
        Vector3 screen = view.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
        if (screen.z < 0.5f || screen.z > 40f) return;
        float scale = Mathf.Max(0.75f, Screen.height / 1080f);
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(18 * scale), fontStyle = FontStyle.Bold };
        Rect place = new Rect(screen.x - 120 * scale, Screen.height - screen.y - 14 * scale, 240 * scale, 28 * scale);
        GUIStyle shadow = new GUIStyle(style);
        shadow.normal.textColor = Color.black;
        GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), explorerName, shadow);
        style.normal.textColor = new Color(0.62f, 0.85f, 1f);
        GUI.Label(place, explorerName, style);
    }
}
