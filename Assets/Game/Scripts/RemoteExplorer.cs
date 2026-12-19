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
    // Optional cosmetic bits ride on the position update. They grant no items.
    internal const int Carry = 1, Lit = 2, Guard = 4, Draw = 8, Necklace = 16, Duck = 32, Jump = 64, Shield = 128;
    internal const int PoseMask = Carry | Lit | Guard | Draw | Necklace | Duck | Jump | Shield;
    float crouch, jumpPose;
    CapsuleCollider capsule;
    readonly System.Collections.Generic.Dictionary<string, GameObject> gear = new();
    ExplorerHands hands;
    GameObject lamp, held, necklace;
    Transform flame;
    string equipped;
    internal bool BareHands => equipped == "fists";
    int pose;
    GUIStyle label, edge;
#if PYRAMID_QA
    internal bool Upright => acting && acting.Current != "death" &&
        acting.Bone("head").position.y - transform.position.y > 1.2f;
    internal bool LampAtBelt => hands?.OnBelt == true;
    internal bool Shows(string item, bool lit) => hasTarget && !fallen && equipped == item &&
        (item == "fists" ? !held : held && held.activeInHierarchy) && lamp && lamp.activeInHierarchy &&
        flame && flame.gameObject.activeInHierarchy == lit;
#endif

    public static RemoteExplorer Create(string name)
    {
        GameObject root = new GameObject("Second explorer");
        RemoteExplorer remote = root.AddComponent<RemoteExplorer>();
        remote.explorerName = name;
        // Looking at them and pressing E opens the trade screen (PartnerTrade.cs).
        Interactable trade = root.AddComponent<Interactable>();
        trade.kind = InteractKind.Partner;
        trade.label = name;
        GameObject model = ExplorerModel.Spawn(root.transform, Vector3.zero);   // As for the local explorer.
        remote.acting = CharacterAnimation.Attach(model);
        if (remote.acting) remote.MakeHands(model);
        if (model == null) Shapes.Part(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0, 0.9f, 0), new Vector3(0.6f, 0.9f, 0.6f), Art.Named("linen_cloth"));
        CapsuleCollider body = remote.capsule = root.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        body.radius = 0.35f;
        body.center = new Vector3(0, 0.9f, 0);
        Rigidbody still = root.AddComponent<Rigidbody>();
        still.isKinematic = true;
        if (remote.acting != null) remote.acting.Loop("idle");
        return remote;
    }

    static void PartnerSurface(GameObject root)
    {
        foreach (var part in root.GetComponentsInChildren<Renderer>(true))
            part.renderingLayerMask = Atmosphere.PartnerLayer;
    }

    void MakeHands(GameObject model)
    {
        hands = new ExplorerHands(model, acting);
        necklace = SpiritWard.Attach(acting);
        // At trading distance each lamp used to light the other explorer at
        // full room intensity. Separate the close-up exposure from the floor.
        PartnerSurface(model);
        var sky = Atmosphere.Bounce(transform, new Vector3(-1.25f, 2.06f, 1.62f),
            new Color(.96f, .91f, .85f), 3.9f, 2.75f);
        Atmosphere.LightLayers(sky, Atmosphere.PartnerLayer);
        lamp = hands.CreateLamp(transform);
        PartnerSurface(lamp);
        flame = lamp.transform.Find("Flame");
        if (flame)
        {
            Vector3 centre = Vector3.up * ExplorerHands.FlameHeight - flame.localPosition;
            Light glow = Atmosphere.Bounce(flame, centre,
                new Color(1f, .71f, .38f), 4.2f, .96f);
            glow.shapeRadius = .48f;
            glow.gameObject.AddComponent<Flicker>().amount = .16f;
            Atmosphere.LightLayers(glow, Atmosphere.WorldLayer);
            Light wick = Atmosphere.Bounce(flame, centre,
                new Color(1f, .74f, .45f), 2.8f, .28f);
            wick.shapeRadius = .68f;
            Atmosphere.LightLayers(wick, Atmosphere.PartnerLayer);
        }
        lamp.SetActive(false);
    }

    public void SetTarget(Vector3 position, float yaw, string weapon, bool down, int flags = 0)
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (!hasTarget || (position - target).sqrMagnitude > 100)
        {
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            lastPosition = position;
        }
        var prop = Weapons.Get(weapon);
        if (hands != null && (prop.id != equipped || down != fallen || flags != pose))
        {
            if (held) held.SetActive(false);
            equipped = prop.id;
            if (!gear.TryGetValue(equipped, out held))
            {
                gear[equipped] = held = hands.Attach(prop);
                if (held) PartnerSurface(held);
            }
            if (held) held.SetActive(!down);
            pose = flags;
            if (necklace) necklace.SetActive((pose & Necklace) != 0);
            lamp.SetActive(!down && (pose & Carry) != 0);
            if (flame) flame.gameObject.SetActive((pose & Lit) != 0);
        }
        hasTarget = true;
        target = position;
        targetYaw = yaw;
        if (down != fallen)
        {
            fallen = down;
            if (!acting) return;
            if (down) acting.Play("death", .14f, 1f, true);
            else
            {
                acting.Release("death");
                acting.Loop("idle", .2f);
                lastPosition = position;
            }
        }
    }

    public void Hide() { gameObject.SetActive(false); hasTarget = false; }

    public void Act(string clip)
    {
        if (clip == "death" || fallen || !acting) return;
        if (equipped == "pistol" && clip == "pistol_shoot") RevolverAction.Fire(held);
        if (clip is "cut" or "cut_heavy")
        {
            bool heavy = clip == "cut_heavy";
            if (hands?.CanPunch == true && equipped is "khopesh" or "axe") { hands.BeginCut(equipped,heavy); return; }
            clip = heavy ? "attack_heavy" : "attack_light";
        }
        if (clip is "punch" or "punch_heavy")
        {
            bool heavy = clip == "punch_heavy";
            if (hands?.CanPunch == true) { hands.BeginPunch(heavy); return; }
            clip = heavy ? "attack_heavy" : "attack_light";
        }
        if (acting.Has(clip)) acting.Play(clip, .1f, 1f, false);
    }

    void Update()
    {
        if (!hasTarget) return;
        float follow = 1f - Mathf.Exp(-14f * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, target, follow);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, targetYaw, 0), follow);
        if (acting == null || fallen) return;
        Vector3 step = transform.position - lastPosition;
        lastPosition = transform.position;
        step.y = 0;
        float pace = Time.deltaTime > 0f ? step.magnitude / Time.deltaTime : 0f;
        if (pace > 5f) acting.Loop("run", 0.2f, 1f);
        else if (pace > 0.4f) acting.Loop("walk", 0.2f, Mathf.Clamp(pace / 3f, 0.6f, 1.4f));
        else acting.Loop(Weapons.IsGun(equipped) && acting.Has("pistol_idle") ? "pistol_idle" : "idle", .3f);
    }

    void LateUpdate()
    {
        if (!hasTarget) return;
        float next = Mathf.MoveTowards(crouch, !fallen && (pose & Duck) != 0 ? 1 : 0, Time.deltaTime * 6);
        if (next != crouch && capsule)
        {
            crouch = next;
            capsule.height = PlayerController.StandingHeight - crouch * PlayerController.CrouchDrop;
            capsule.center = Vector3.up * (capsule.height * .5f);
        }
        jumpPose = Mathf.MoveTowards(jumpPose, (pose & Jump) != 0 ? 1 : 0, Time.deltaTime * 9);
        hands?.Pose(equipped, held, lamp, (pose & Carry) != 0,
            (pose & Guard) != 0, (pose & Draw) != 0, fallen, crouch, jumpPose, (pose & Shield) != 0);
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !hasTarget || Hud.Hidden) return;
        var game = GameController.Instance;
        if (!game || game.Paused || !game.Player) return;
        Camera view = game.Player.view;
        if (!view || !view.enabled) return;
        Vector3 screen = view.WorldToScreenPoint(transform.position + Vector3.up * 2.2f);
        if (screen.z < .5f || screen.z > 40f) return;
        float scale = Mathf.Max(.75f, Screen.height / 1080f);
        if (label == null)
        {
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold,
                richText = false, wordWrap = false, clipping = TextClipping.Clip };
            label.normal.textColor = new Color(.72f, .92f, 1f);
            edge = new GUIStyle(label);
            edge.normal.textColor = Color.black;
        }
        label.fontSize = edge.fontSize = Mathf.RoundToInt(18 * scale);
        Rect place = new Rect(screen.x - 182 * scale, Screen.height - screen.y - 14 * scale, 364 * scale, 28 * scale);
        GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), explorerName, edge);
        GUI.Label(place, explorerName, label);
    }
}
