// PlayerController.cs
// First-person explorer: walking, looking, using objects, fighting and the lamp.
//
// Keyboard and mouse:
//   W A S D move, Shift run, mouse look, E use, L lamp, J journal, H hint, Esc menu
//   Left click: quick attack.  Hold left click and release: heavy attack.
//   Bow: hold left click to draw, release to shoot.  Fire flask: click to throw.
//   Right click (hold): aim guns or block.  Blocking just before a blow lands is a parry,
//   which stuns the attacker.  Alt: dash. Space: jump or swim up. Ctrl: crouch or dive.
//   1-9 and 0, mouse wheel, Q / Z: change weapon; hold G or the
//   middle mouse button for the weapon wheel.  R: drink a healing potion (works mid-fight;
//   version 2.17: it heals over two seconds, and the belt holds three).
//   V: switch between first person and third person (see Oklahoma Smith).
// Gamepad (Xbox, PlayStation or other; see PadInput.cs for the whole layout): left stick
//   move, right stick look, A use or jump, RT attack (hold for heavy), LT aim/block, B dash, Y lamp,
//   LB/RB change weapon, D-pad up (hold) weapon wheel, X potion, Start menu.
//   Aim assist and vibration are in the settings (Gameplay).
//
// Running, attacking, blocking and dodging use stamina, which recovers quickly
// when you stop.

using UnityEngine;
using UnityEngine.InputSystem;

public enum HitResult { Hit, Blocked, Parried, Dodged }

public partial class PlayerController : MonoBehaviour
{
    const float WalkSpeed = 4.5f;
    const float RunSpeed = 7f;
    const float MouseSensitivity = 0.1f;   // Degrees per pixel of mouse movement.
    const float StickSensitivity = 140f;   // Degrees per second at full stick.
    const float Gravity = -20f;
    const float ReachDistance = 3.5f;      // How far away the player can use things.
    const float AimAssistAngle = 12f;      // Degrees off the centre dot that still count as aiming at something.
    const float HeavyHoldTime = 0.35f;     // Hold the attack this long for a heavy attack.
    const float ParryWindow = 0.22f;       // Seconds after raising the guard that count as a parry.
    const float DodgeSpeed = 13f;
    const float DodgeTime = 0.25f;
    const float DodgeCost = 22f;
    const float StaminaRegen = 32f;        // Per second, after a short pause.

    public static bool LookEnabled = true; // Turned off by the screenshot tour.
    public bool ThirdPerson { get; private set; }
    internal GameObject Necklace { get; private set; }

    // Oklahoma Smith, the explorer seen in third person (a Blender model with
    // separately posed limbs, made by ArtSource/build_characters.py).
    Transform character, torso, head, armLeft, armRight, legLeft, legRight;
    readonly System.Collections.Generic.Dictionary<string, GameObject> handWeapons = new System.Collections.Generic.Dictionary<string, GameObject>();
    GameObject lampLightObject;
    // The first-person lamp is only for a free left hand. At the belt the real
    // body lamp is visible in both views, with its light following the hip.
    const float FirstPersonLampScale = .80f;
    static readonly Vector3 FirstPersonLamp = new Vector3(-.304f, -.356f, .562f);
    static readonly Vector3 FirstPersonFlame = FirstPersonLamp + Vector3.up * (ExplorerHands.FlameHeight * FirstPersonLampScale);
    public static Vector3 FirstPersonLampHold = Vector3.up * ExplorerHands.GripHeight;
    GameObject handLamp;                 // The body lamp, also seen in reflections.
    ExplorerHands bodyHands;
    FirstPersonArms arms;                // Version 2.17: hands on the weapon in first person.
    public const int MirrorOnlyLayer = 29, CarriedLayer = 30;   // Version 2.17: see Spawn.
    public FirstPersonArms Arms => arms;
    public CharacterAnimation Acting => acting;   // The third-person explorer's animation (not the first-person arms).
    // Version 2.17: where the first-person weapon sits, from the eye (metres: right, up, forward).
    // Kept within arm's reach so the hands close on it. Tune with the console "fphold" and "fpgun".
    internal static readonly Quaternion BladeRest = Quaternion.Euler(15f, -30f, -9f);
    public static Vector3 MeleeRest = new Vector3(0.28f, -0.24f, 0.4f);
    public static float CameraBack = 3f;      // Third-person camera distance (console "tpcam" for close-ups).
    public static Vector3 LongGunHold = new Vector3(0.2f, -0.27f, 0.38f);
    public static Vector3 PistolHold = new Vector3(0.24f, -0.3f, 0.42f);
    // Version 2.17: the finishing-move camera (see GameController.FinishingBlow).
    const float FinisherSeconds = 1.1f, FinisherGap = 6f;
    float finisherUntil = -10f, lastFinisher = -100f;
    Vector3 finisherTarget, finisherFrom, finisherDrift;
    bool cutShowsBody;
    bool CinematicView => FinisherActive || GameController.Instance.Passage.WideShot;
    float ascentLift;
    public bool FinisherActive => Time.unscaledTime < finisherUntil;
    public Fingers FingersRight => bodyHands?.Right;
    public Fingers FingersLeft => bodyHands?.Left;
    float walkCycle;
    Vector3 lastPosition;
    static readonly Vector3 HandGrip = new Vector3(-0.007f, -0.684f, 0.069f);   // Right hand, relative to the shoulder.

    public Camera view;
    public Interactable Target { get; private set; }   // What the player is looking at.
    public bool Blocking { get; private set; }
    public float BowDraw { get; private set; }         // 0..1 while drawing the bow.

    CharacterController body;
    Light lamp, heldLamp, relicGlow, portrait, rim;
    Renderer[] handLampParts;
    Transform nearFlame, farFlame;
    GameObject lampModel, shieldModel;
    Transform weaponPivot;
    readonly System.Collections.Generic.Dictionary<string, GameObject> weaponModels = new System.Collections.Generic.Dictionary<string, GameObject>();
    float pitch, verticalSpeed;
    float attackCooldown, swingTimer, swingLength = 0.3f, holdTime;
    string recoiling;
    internal float ReticleLift { get; private set; }  // Fraction of the viewport height.
    internal Vector3 AimDirection => ReticleLift > 0f
        ? view.ViewportPointToRay(new Vector3(.5f, .5f + ReticleLift, 0f)).direction
        : view.transform.forward;

    void SettleGun()
    {
        if (recoiling != null) swingTimer = 0f;
        recoiling = null;
        ReticleLift = 0f;
    }
    bool holding, heavySwing, strikePending;
    string swingItem;
    float strikeAt;
    float blockStart, staminaPause;
    float dodgeTimer, invulnerable;
    Vector3 dodgeDirection;
    float shake;
    readonly RaycastHit[] viewHits = new RaycastHit[24];
    float safeTimer;
    float stepDistance;    // Metres walked since the last footstep sound.
    int stepVariant;

    // Creates the player, the camera, the lamp light and the held models.
    public static PlayerController Spawn(Vector3 position)
    {
        GameObject root = new GameObject("Player");
        root.transform.position = position;
        CharacterController controller = root.AddComponent<CharacterController>();
        controller.height = StandingHeight;
        controller.radius = 0.35f;
        controller.center = new Vector3(0, 0.9f, 0);
        controller.stepOffset = 0.4f;

        GameObject cameraObject = Shapes.Root("Camera", root.transform, new Vector3(0, 1.65f, 0));
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 150f;
        camera.fieldOfView = Settings.Current.fieldOfView;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraObject.AddComponent<AudioListener>();
        Atmosphere.SetUpCamera(camera);

        PlayerController player = root.AddComponent<PlayerController>();
        player.body = controller;
        player.view = camera;

        // The lamp: a warm light that shines from the flame of the lamp in the left hand,
        // casting soft shadows. (Before 2.17 it hung above and behind the eye.)
        GameObject lampObject = Shapes.Root("Lamp light", cameraObject.transform, FirstPersonFlame);
        player.lampLightObject = lampObject;
        player.lamp = Atmosphere.PointLight(lampObject, new Color(1f, 0.82f, 0.59f), 17f, Atmosphere.LampStrength, true);
        lampObject.AddComponent<Flicker>().amount = .34f;
        // Version 2.7: the lamp lights only the world; this gentler copy at the same spot
        // lights the weapons in the hands, so they show their metal and wood without glare.
        Atmosphere.LightLayers(player.lamp, Atmosphere.WorldLayer);
        GameObject heldGlow = Shapes.Root("Lamp light on the hands", lampObject.transform, Vector3.zero);
        player.heldLamp = Atmosphere.PointLight(heldGlow, new Color(1f, 0.86f, 0.67f), 3f, Atmosphere.LampStrength * Atmosphere.HeldLampShare, false);
        player.lamp.shapeRadius = .69f;
        player.heldLamp.shapeRadius = 0.35f;
        Atmosphere.LightLayers(player.heldLamp, Atmosphere.HeldLayer);
        player.relicGlow = Atmosphere.Bounce(lampObject.transform, new Vector3(.9f, .63f, -.18f),
            new Color(1f, .89f, .74f), 6.8f, 2.1f);
        Atmosphere.LightLayers(player.relicGlow, Atmosphere.RelicLayer);
        var fill = Atmosphere.Bounce(cameraObject.transform, new Vector3(-0.95f, 1.12f, -1.18f),
            new Color(0.7f, 0.85f, 1f), 6.5f, 0.83f);
        Atmosphere.LightLayers(fill, Atmosphere.HeldLayer);
        // A soft, camera-side key and cool edge separate the explorer from the
        // room. Both use the existing held layer and never light the masonry.
        player.portrait = Atmosphere.Bounce(root.transform, new Vector3(1.25f, 2.1f, -1.35f),
            new Color(1f, 0.85f, 0.67f), 4.7f, 3.6f);
        player.rim = Atmosphere.Bounce(root.transform, new Vector3(-1.35f, 2.6f, 0.7f),
            new Color(0.5f, 0.78f, 1f), 4.5f, 3.4f);
        Atmosphere.LightLayers(player.portrait, Atmosphere.HeldLayer);
        Atmosphere.LightLayers(player.rim, Atmosphere.HeldLayer);
        player.portrait.enabled = player.rim.enabled = false;
        // Version 2.17: no glare. The lamp no longer lights the dusty air (that hung an orange
        // haze over the view), and it reaches the hands only gently, over 3 m instead of 6.
        Atmosphere.NoHaze(player.lamp);
        Atmosphere.NoHaze(player.heldLamp);
        heldGlow.AddComponent<Flicker>().amount = .34f;

        player.lampModel = Shapes.ItemModel("lamp", cameraObject.transform);
        player.nearFlame = player.lampModel.transform.Find("Flame");
        player.lampModel.transform.localPosition = FirstPersonLamp;
        player.lampModel.transform.localScale = Vector3.one * FirstPersonLampScale;

        // One model for each weapon, shown only while that weapon is in hand.
        player.weaponPivot = Shapes.Root("Weapon pivot", cameraObject.transform, MeleeRest).transform;
        foreach (WeaponInfo weapon in Weapons.All)
        {
            if (weapon.id == "fists") continue;
            GameObject held = weapon.id == "shotgun" ? Shapes.ItemModel("shotgun", player.weaponPivot) : weapon.id == "khopesh" ? Shapes.ItemModel("bronze khopesh", player.weaponPivot)
                : weapon.id == "scarabbomb" ? Shapes.ItemModel("scarab bomb", player.weaponPivot)
                : weapon.id == "ibisfeed" ? IbisGrain.Pouch(player.weaponPivot) : Models.Spawn(weapon.model, player.weaponPivot, Vector3.zero);
            if (held == null) held = Shapes.ItemModel("bronze khopesh", player.weaponPivot);
            held.transform.localEulerAngles = new Vector3(-15, -20, 0);
            // Keep the decorative crest and the curve of the blade inside the frame.
            if (weapon.id == "khopesh" || weapon.id == "axe")
            {
                held.transform.localScale *= weapon.id == "khopesh" ? 0.79f : 0.82f;
                held.transform.localPosition = new Vector3(-0.014f, -0.016f, 0.065f);
                held.transform.localRotation = BladeRest;
            }
            if (weapon.id == "bow") { held.transform.localPosition = new Vector3(-0.21f, -0.21f, 0f); held.transform.localEulerAngles = BowModelAngles; held.transform.localScale = Vector3.one * 0.7f; }
            // Version 2.8: thrown weapons sit higher, inside the view (the flask was held below it).
            if (weapon.id is "flask" or "dynamite" or "scarabbomb" or "ibisfeed")
            {
                held.transform.localScale = Vector3.one * (weapon.id == "scarabbomb" ? .5f : weapon.id == "flask" ? .82f : 1f);
                held.transform.localPosition = weapon.id == "ibisfeed" ? new Vector3(-.046f, .075f, .087f) : new Vector3(-.036f, .054f, .062f);
                held.transform.localEulerAngles = new Vector3(2, -12, -5);
            }
            // Version 2.17: guns sit level, barrel along the line of sight, so they point where
            // the shot goes. Long guns are drawn back so the stock rests against the shoulder.
            if (weapon.id == "shotgun") { held.transform.localPosition = new Vector3(-0.08f, 0.08f, 0.02f); held.transform.localEulerAngles = Vector3.zero; held.transform.localScale = Vector3.one; }
            if (weapon.id == "pistol") { held.transform.localPosition = new Vector3(-0.04f, 0.1f, 0.08f); held.transform.localEulerAngles = Vector3.zero; held.transform.localScale = Vector3.one; }
            held.SetActive(false);
            player.weaponModels[weapon.id] = held;
        }
        player.shieldModel = Models.Spawn("weapon_shield", cameraObject.transform, new Vector3(-0.55f, -0.6f, 0.75f), 0.8f, 10f);
        if (player.shieldModel != null) player.shieldModel.SetActive(false);

        // Version 2.7: the held models keep their real, textured materials and are lit like
        // everything else, but on their own light layer (see Atmosphere.HeldLayer), where the
        // lamp is gentler. Before, they were drawn unlit in flat colours.
        foreach (Renderer part in cameraObject.GetComponentsInChildren<Renderer>(true))
        {
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.renderingLayerMask = Atmosphere.HeldLayer;
        }
        player.BuildCharacter();
        player.arms = FirstPersonArms.Build(camera);
        player.TurnBowModel();   // Version 2.17: the string toward the eye.
        // Version 2.17: what the camera carries (arms, weapons, lamp) is on its own layer, kept
        // out of mirror reflections; the explorer's body in first person is on a layer the
        // camera does not draw, but mirrors do (Settings.ApplyToVolume), so he walks in them.
        foreach (Transform part in cameraObject.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = CarriedLayer;
        camera.cullingMask &= ~(1 << MirrorOnlyLayer);
        return player;
    }

    CharacterAnimation acting;     // Oklahoma's keyframed animations (anim_explorer.fbx, or the older anim_oklahoma.fbx).

    void BuildCharacter()
    {
        // Prefer the rigged, animated explorer: version 2.15's realistic one (ExplorerModel.cs),
        // else the older hand-built one.
        GameObject rigged = ExplorerModel.Spawn(transform, Vector3.zero);
        acting = CharacterAnimation.Attach(rigged);
        if (acting != null)
        {
            character = rigged.transform;
            Necklace = SpiritWard.Attach(acting);
            bodyHands = new ExplorerHands(rigged, acting);
            foreach (WeaponInfo weapon in Weapons.All)
            {
                GameObject held = bodyHands.Attach(weapon);
                if (held) handWeapons[weapon.id] = held;
            }
            BuildHandLamp();
            acting.Loop("idle");
            SetCharacterVisible(false);
            return;
        }
        if (rigged != null) Destroy(rigged);

        GameObject model = Models.Spawn("player_oklahoma", transform, Vector3.zero);
        if (model == null) return;
        character = model.transform;
        torso = character.Find("Torso"); head = character.Find("Head");
        armLeft = character.Find("ArmL"); armRight = character.Find("ArmR");
        legLeft = character.Find("LegL"); legRight = character.Find("LegR");
        if (armRight != null)
            foreach (WeaponInfo weapon in Weapons.All)
            {
                if (string.IsNullOrEmpty(weapon.model)) continue;
                GameObject held = weapon.id == "khopesh" ? Shapes.ItemModel("bronze khopesh", armRight) : Models.Spawn(weapon.model, armRight, Vector3.zero);
                if (held == null) continue;
                held.transform.localPosition = HandGrip;
                held.transform.localEulerAngles = weapon.id == "bow" ? new Vector3(0, 90, 0) : new Vector3(60, 0, 0);
                held.SetActive(false);
                handWeapons[weapon.id] = held;
            }
        var lampHand = armLeft ? Shapes.Root("Lamp hand", armLeft, HandGrip).transform : null;
        bodyHands = new ExplorerHands(character, lampHand, torso);
        BuildHandLamp();
        SetCharacterVisible(false);
    }

    // The body lamp stays upright as the hand or pelvis animates.
    void BuildHandLamp()
    {
        handLamp = bodyHands.CreateLamp(transform);
        farFlame = handLamp.transform.Find("Flame");
        handLampParts = handLamp.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer part in handLampParts)
        {
            part.enabled = false;
            part.renderingLayerMask = Atmosphere.HeldLayer;
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // Apply the current equipment after input, including same-frame changes
    // to the weapon, shield, perspective or finishing camera.
    void UpdateLamp(GameState state, bool hasLamp, bool fallen)
    {
        bool inHand = !ThirdPerson && !CinematicView && !Braced && !ExplorerHands.NeedsBelt(state.weapon, Blocking);
        bool visible = hasLamp && !fallen;
        lampModel.SetActive(visible && inHand);
        lamp.enabled = hasLamp && state.lampOn;
        relicGlow.enabled = heldLamp.enabled = lamp.enabled;
        nearFlame.gameObject.SetActive(lamp.enabled);
        if (farFlame) farFlame.gameObject.SetActive(lamp.enabled);

        if (handLamp)
        {
            // Looking down can reveal the hip lamp. The rest of the explorer
            // stays on the mirror layer while the camera is inside the body.
            int layer = inHand ? MirrorOnlyLayer : 0;
            foreach (var part in handLampParts)
            {
                if (part.enabled != visible) part.enabled = visible;
                if (part.gameObject.layer != layer) part.gameObject.layer = layer;
            }
        }
        Transform anchor = inHand ? view.transform : handLamp ? handLamp.transform : transform;
        if (inHand) lampModel.transform.localPosition = FirstPersonLamp;
        if (lampLightObject.transform.parent != anchor)
        {
            lampLightObject.transform.SetParent(anchor, false);
            lampLightObject.transform.localPosition = inHand ? FirstPersonFlame :
                handLamp ? Vector3.up * ExplorerHands.FlameHeight : new Vector3(-.28f, .82f, .27f);
        }
    }

#if PYRAMID_QA
    internal float PunchContact => strikeAt;
    internal bool PunchHeld => holding;
    internal bool PunchHeavy => heavySwing;
    internal float PunchExtension => bodyHands.PunchPose().extension;
    internal bool LampAtBelt => bodyHands?.OnBelt == true && handLampParts[0].enabled &&
        handLampParts[0].gameObject.layer == 0 && !lampModel.activeSelf &&
        lampLightObject.transform.parent == handLamp.transform;
#endif

    // Lower the first-person rig together while reading a mechanism or admiring the skyline.
    // Restore the previous pose before input, IK and combat run again.
    float summitRest;
    Vector3 displayShift;
    void MoveDisplay(Vector3 delta)
    {
        if (delta==Vector3.zero) return;
        if (arms) arms.transform.localPosition+=delta;
        if (lampModel) lampModel.transform.localPosition+=delta;
        if (weaponPivot) weaponPivot.localPosition+=delta;
        if (shieldModel) shieldModel.transform.localPosition+=delta;
    }

    void LateUpdate()
    {
        GameState state = GameController.Instance != null ? GameController.Instance.State : null;
        if (state == null) return;
        bool hasLamp = state.Has("lamp"), fallen = GameController.Instance.DeathTimer > 0;
        UpdateLamp(state, hasLamp, fallen);
        if (!ThirdPerson && !CinematicView) PoseFirstPersonArms(state);
        else if (arms != null) arms.Show(false);   // Third person or the finishing cut: the first-person arms are hidden.
        bool resting = !ThirdPerson && !CinematicView && !Aiming && !Blocking && !Braced && !holding &&
            attackCooldown<=0 && swingTimer<=0 && (GameController.Instance.View?.summit?.LookingOutside(view.transform)==true ||
            GameController.Instance.View?.mechanism?.Reading(view.transform)==true);
        summitRest=Mathf.MoveTowards(summitRest,resting ? 1 : 0,Time.deltaTime*(resting ? 2.2f : 5.4f));
        if (!ThirdPerson && !CinematicView && summitRest>0f)
        {
            displayShift=Vector3.down*Mathf.SmoothStep(0,.97f,summitRest);
            MoveDisplay(displayShift);
        }
        // The body is posed in first person too: mirrors show it (version 2.17).
        handWeapons.TryGetValue(state.weapon, out var held);
        bodyHands?.Pose(state.weapon, held, handLamp, hasLamp, Blocking, BowDraw > 0, fallen,
            crouch, jumpPose, state.hasShield && (Blocking || Braced),
            !CinematicView && Weapons.IsGun(state.weapon) ? AimDirection.y : 0f);
    }

    // First person: both hands on what they hold (see FirstPersonArms.cs).
    void PoseFirstPersonArms(GameState state)
    {
        if (arms == null) return;
        bool show = GameController.Instance.DeathTimer <= 0f && !FinisherActive;
        arms.Show(show);
        if (!show) return;
        weaponModels.TryGetValue(state.weapon, out GameObject held);
        Transform weapon = held != null && held.activeInHierarchy ? held.transform : null;
        Vector3? right = null, left = null;
        Quaternion? leftTurn = null;
        string rightHolds = weapon != null ? state.weapon : state.weapon == "fists" ? "fists" : null, leftHolds = null;
        (Vector3 finger, Vector3 palm)? leftAim = null;
        Transform eye = view.transform;
        Vector3 pivotMoved = weaponPivot.position - eye.TransformPoint(MeleeRest);
        float extension = 0;
        if (state.weapon == "bow" && weapon != null)
        {
            // The left hand holds the bow; the right draws the string back toward the cheek.
            left = weapon.position;
            // At rest the right hand waits low at the side; it comes to the string to draw.
            right = BowDraw > 0.05f ? weapon.position - eye.forward * (0.12f + 0.38f * BowDraw) + eye.right * 0.05f : eye.TransformPoint(new Vector3(0.25f, -0.8f, 0.15f));
            if (BowDraw <= 0.05f) rightHolds = null;
            weapon = null;
            if (BowDraw > 0.05f) rightHolds = "draw";
            leftHolds = "bow";
            leftAim = (eye.TransformDirection(BowFinger).normalized, eye.TransformDirection(BowPalm).normalized);   // Fingers round the grip, palm against it.
        }
        else if (state.weapon == "fists" && !Blocking && bodyHands != null)
        {
            // The empty pivot only rotates on a swing. Move the wrist itself,
            // in camera space so looking up or turning never changes the arc.
            var pose = bodyHands.PunchPose();
            extension = pose.extension;
            right = eye.TransformPoint(new Vector3(.213f, -.264f, .39f)
                + new Vector3(.045f, .018f, -.085f) * pose.load
                + new Vector3(-.177f, .19f, .25f) * extension);
        }
        else if (weapon == null) right = eye.TransformPoint(new Vector3(.213f, -.264f, .39f)) + pivotMoved;
        if (state.weapon is "khopesh" or "axe" && bodyHands != null) extension = bodyHands.Motion.Extension;
        if (!left.HasValue)
        {
            if (Blocking && shieldModel != null && shieldModel.activeSelf)
            {
                left = shieldModel.transform.position;
                leftHolds = "shield";
                leftAim = (eye.forward, eye.right);
            }
            else if (weapon != null && ExplorerModel.SupportGrips.TryGetValue(state.weapon, out Vector3 support)) { left = weapon.TransformPoint(support); leftHolds = "support"; leftAim = ((weapon.right * 0.8f + weapon.forward * 0.6f).normalized, weapon.up); }   // Palm up under the barrel.
            else if (weapon != null && state.weapon == "pistol" && Braced)
            {
                left = weapon.TransformPoint(ExplorerHands.PistolBrace);
                leftHolds = "brace";
                leftAim = (weapon.forward, weapon.right);
            }
            else if (lampModel.activeSelf)
            {
                left = lampModel.transform.TransformPoint(FirstPersonLampHold);
                leftHolds = "lantern";
                leftAim = (eye.forward, -eye.up);
            }
            else if (state.weapon == "fists")
            {
                left = eye.TransformPoint(new Vector3(-.216f, -.251f, .42f)
                    + new Vector3(.015f, .038f, -.035f) * extension);
                if (Blocking) left += eye.TransformVector(new Vector3(.054f, -.003f, .06f));
                leftHolds = "fists";
            }
            else left = eye.TransformPoint(new Vector3(-0.25f, -0.8f, 0.15f));       // Hand down at the side, out of view.
        }
        arms.Pose(weapon, state.weapon, right, left, leftTurn, rightHolds, leftHolds, leftAim, extension, heavySwing);
        if (leftHolds == "shield") shieldModel.transform.position += arms.GripCorrection;
        if (lampModel.activeSelf && leftHolds == "lantern")
        {
            // A short reach or a shifted shoulder must move the lightweight
            // bail with the hand. Start afresh each frame to avoid drift.
            lampModel.transform.position += arms.GripCorrection;
            lampLightObject.transform.localPosition = FirstPersonFlame + eye.InverseTransformVector(arms.GripCorrection);
        }
    }

    // The explorer is drawn by the camera only in third person. Version 2.17: in first person
    // he is still there, walking, on a layer only mirrors see (before, he was switched off,
    // and the mirror showed nothing but the arms gliding along). He casts no shadow then:
    // the lamp is in his own hand, and his shadow would cover the view.
    void SetCharacterVisible(bool visible)
    {
        portrait.enabled = rim.enabled = visible;
        if (character == null) return;
        foreach (Transform part in character.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = visible ? 0 : MirrorOnlyLayer;
        foreach (Renderer part in character.GetComponentsInChildren<Renderer>(true))
        {
            part.enabled = true;
            part.shadowCastingMode = visible ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            part.renderingLayerMask = Atmosphere.HeldLayer;   // Version 2.17: the lamp in his hand lights him gently (no hot spots on sleeve and hip).
        }
    }

    public void ToggleView()
    {
        ThirdPerson = !ThirdPerson;
        SetCharacterVisible(ThirdPerson);
        GameController.Instance.Say((ThirdPerson ? "Third person" : "First person") + ". Press " + Controls.Name("View") + " to switch back.");
    }

    // A ray from the camera through the centre dot that ignores the explorer himself.
    bool CastFromView(float distance, out RaycastHit result)
    {
        result = default;
        Transform eye = view.transform;
        var hits = viewHits;
        Vector3 direction = AimDirection;
        // A personal chest is a trigger so it can never block the other explorer.
        int count = Physics.RaycastNonAlloc(eye.position, direction, hits, distance, ~0, QueryTriggerInteraction.Collide);
        // A full buffer is unordered and may omit the nearest surface.
        if (count == hits.Length)
        {
            hits = Physics.RaycastAll(eye.position, direction, distance, ~0, QueryTriggerInteraction.Collide);
            count = hits.Length;
        }
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (found && hit.distance >= result.distance || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.isTrigger && hit.collider.GetComponent<Interactable>()?.kind is not (InteractKind.SupplyChest or InteractKind.TrickStone or InteractKind.Cache or InteractKind.Torch or InteractKind.Mechanism)) continue;
            result = hit;
            found = true;
        }
        return found;
    }

    float ViewReach => ReachDistance + (ThirdPerson ? 3f : 0f);

    // Version 2.4.1: things lying on the floor to pick up (coins, relics, potions, ankhs)
    // never stop a shot. Bullets, arrows and flasks pass over them to what is behind.
    public static bool IsPickup(Collider collider)
    {
        Interactable thing = collider.GetComponentInParent<Interactable>();
        return thing != null && (thing.kind == InteractKind.Item || thing.kind == InteractKind.Ankh);
    }

    // Unity physics queries run synchronously on the main thread. A shotgun uses
    // this once to aim and then once per pellet, so reuse the normal hit buffer.
    static readonly RaycastHit[] shotHits = new RaycastHit[32];

    public static bool ShotCast(Vector3 from, Vector3 direction, float distance, out RaycastHit result, bool ignoreEnemies = false)
    {
        result = default;
        var hits = shotHits;
        int count = Physics.RaycastNonAlloc(from, direction, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
        {
            // The nonallocating overload can omit the closest hit when full.
            hits = Physics.RaycastAll(from, direction, distance, ~0, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (found && hit.distance >= result.distance) continue;
            if (IsPickup(hit.collider) || hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            if (ignoreEnemies && hit.collider.GetComponentInParent<Mummy>()) continue;
            result = hit;
            found = true;
        }
        return found;
    }

    void AimFrom(out Vector3 origin, out Vector3 direction)
    {
        Vector3 look = AimDirection;
        origin = ThirdPerson ? transform.position + Vector3.up * (1.5f - EyeDrop) + transform.forward * 0.7f : view.transform.position + look * 0.5f;
        bool found = ShotCast(view.transform.position, look, 80f, out var hit);
        Vector3 target = found ? hit.point : view.transform.position + look * 80f;
        // Never start a shot on the far side of a close wall. The camera
        // is behind the player in third person, so also check the muzzle.
        if (!ThirdPerson && found && hit.distance <= .55f) origin = view.transform.position;
        if (ThirdPerson)
        {
            var shoulder = transform.position + Vector3.up * (1.5f - EyeDrop);
            if (ShotCast(shoulder,transform.forward,.72f,out _)) origin = shoulder;
        }
        direction = (target - origin).normalized;
    }

    // How far the view looks up (negative) or down (positive), in degrees.
    public float Pitch { get => pitch; set => pitch = Mathf.Clamp(value, -80f, 80f); }

    public void TeleportTo(Vector3 position)
    {
        SettleGun();
        CancelDraw();
        if (aimBlend > 0) view.fieldOfView = Settings.Current.fieldOfView;
        aimBlend = 0;
        Aiming = false;
        body.enabled = false;
        LandingReset();
        // The old half-second sample belongs to the previous position.
        // Record the destination on the first grounded step, never in midair.
        safeTimer = 0;
        padJump = false;
        stickDown = stickHeld = false;
        dodgeTimer = -.36f;
        invulnerable = 0;
        transform.position = position;
        transform.rotation = Quaternion.identity;
        pitch = 0;
        verticalSpeed = 0;
        body.enabled = true;
        SetCrouch(false);
    }

    // Cuts to a side view of a big kill for about a second. Returns false when it does not
    // (turned off, too soon after the last one, or no clear spot for the camera).
    public bool FinisherCamera(Vector3 target)
    {
        if (!Settings.Current.finisherCamera || Time.unscaledTime - lastFinisher < FinisherGap) return false;
        Vector3 toPlayer = transform.position - target;
        toPlayer.y = 0f;
        toPlayer = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : -transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, toPlayer);
        Vector3 focus = target + Vector3.up * 1f;
        foreach (Vector3 way in new[] { side, -side, toPlayer })
        {
            Vector3 spot = target + (way * 0.85f + toPlayer * 0.5f).normalized * 3f + Vector3.up * 1.4f;
            if (Physics.Linecast(focus, spot, ~0, QueryTriggerInteraction.Ignore)) continue;   // A wall in the way.
            finisherFrom = spot;
            finisherDrift = Vector3.Cross(Vector3.up, spot - target).normalized * 0.6f;
            finisherTarget = focus;
            finisherUntil = Time.unscaledTime + FinisherSeconds;
            lastFinisher = Time.unscaledTime;
            return true;
        }
        return false;
    }

    public void Shake(float amount)
    {
        if (Settings.Current.cameraShake) shake = Mathf.Max(shake, amount);
        PadInput.Rumble(amount * 0.7f, amount, 0.12f + amount * 0.3f);     // The controller feels it too.
    }

    void Update()
    {
        MoveDisplay(-displayShift);
        displayShift=Vector3.zero;
        GameController game = GameController.Instance;
        if (Necklace && Necklace.activeSelf != game.State.Warded) Necklace.SetActive(game.State.Warded);
        UpdateSights(game);
        UpdateHands(game.State);
        UpdateShake();
        if (game.Paused) return;
        if (Time.frameCount == game.MenuClosedFrame) return;    // B just closed a screen: not a dodge.
        GameState state = game.State;

        if (LookEnabled && !WheelOpen) Look();
        ReadPosture();
        UpdateStamina(state);
        Dodge(state);
        Move(state);
        FindTarget();
        if (UsePressed() && !WheelOpen)
        {
            if (Target != null) { game.Interact(Target); Act("use"); }
            else if (!PushWall() && Pad != null && Pad.buttonSouth.wasPressedThisFrame && !Swimming)
                padJump = true;   // Honour A / Cross on a hidden door before attempting a jump.
        }
        SwitchWeapons(state);
        if (!WheelOpen)
        {
            Block(state);
            Attack(state);
        }
        if (PotionPressed()) game.DrinkPotion();
        if (LampPressed()) game.ToggleLamp();
        RememberSafeSpot(game);
        if (!DevConsole.Fly && transform.position.y < Layout.LowestFloor - 4f && !Underworld.Below(transform.position + Vector3.up)) game.PlayerFell();
    }

    // ----- Input -----

    static Keyboard Keys => GameController.Instance?.CommandLineOpen == true ? null : Keyboard.current;
    static Mouse Pointer => RunOptions.ShowTest && !RunOptions.Regression ? null : Mouse.current;
    static Gamepad Pad => Gamepad.current;

    // First-person bow: the model's turn under the hand, and the left hand's fingers and palm
    // (eye space). Console "bowaim" and "bowturn" tune them.
    public static Vector3 BowModelAngles = new Vector3(0, 0, -15), BowFinger = new Vector3(0.25f, 0f, 1f), BowPalm = new Vector3(1f, 0f, -0.25f);   // 2.17: palm inward, fingers round the front of the riser (it was palm forward, the hand backwards).
    // The string toward the eye whichever way the model was built.
    public void TurnBowModel() { if (weaponModels.TryGetValue("bow", out GameObject bow)) bow.transform.localRotation = Quaternion.Euler(BowModelAngles) * Quaternion.Euler(0, ExplorerModel.BowStringSign(bow) > 0f ? 180f : 0f, 0); }

    // For checks: where each bow's string side is, seen from the eye (FP) and the body (TP).
    public string BowInfo()
    {
        string text = "";
        Transform eye = view.transform;
        if (weaponModels.TryGetValue("bow", out GameObject fp)) foreach (Renderer r in fp.GetComponentsInChildren<Renderer>(true))
            text += "FP bow up " + eye.InverseTransformDirection(fp.transform.up).ToString("F2") + " string side " + eye.InverseTransformDirection(r.bounds.center - fp.transform.position).ToString("F3") + ". ";
        if (handWeapons.TryGetValue("bow", out GameObject tp)) foreach (Renderer r in tp.GetComponentsInChildren<Renderer>(true))
            text += "TP bow up " + transform.InverseTransformDirection(tp.transform.up).ToString("F2") + " fwd " + transform.InverseTransformDirection(tp.transform.forward).ToString("F2") + " string side " + transform.InverseTransformDirection(r.bounds.center - tp.transform.position).ToString("F3") + ". ";
        if (FingersLeft != null && FingersLeft.Directions(out Vector3 f, out Vector3 p)) text += "TP left finger " + transform.InverseTransformDirection(f).ToString("F2") + " palm " + transform.InverseTransformDirection(p).ToString("F2") + ". ";
        return text;
    }

    public static float WalkUntil;   // Version 2.17: console "walk SECONDS" walks forward, for checks.

    static Vector2 MoveInput()
    {
        Vector2 input = Vector2.zero;
        if (Time.time < WalkUntil) input.y += 1;
        if (Keys != null)
        {
            if (Controls.Held("Forward") || Keys.upArrowKey.isPressed) input.y += 1;
            if (Controls.Held("Back") || Keys.downArrowKey.isPressed) input.y -= 1;
            if (Controls.Held("Right") || Keys.rightArrowKey.isPressed) input.x += 1;
            if (Controls.Held("Left") || Keys.leftArrowKey.isPressed) input.x -= 1;
        }
        if (Pad != null) input += Pad.leftStick.ReadValue();
        return Vector2.ClampMagnitude(input, 1f);
    }

    static bool RunHeld() => Controls.Held("Run") || (Pad != null && Pad.leftStickButton.isPressed);
    static bool UsePressed() => Controls.Pressed("Use") || (Pad != null && Pad.buttonSouth.wasPressedThisFrame);
    public static float AttackUntil;   // Version 2.17: console "draw SECONDS" holds the attack (to check the bow at full draw).
    static bool AttackHeld() => Time.time < AttackUntil || (Pointer != null && Pointer.leftButton.isPressed) || (Pad != null && Pad.rightTrigger.isPressed);
    static bool BlockHeld() => (Pointer != null && Pointer.rightButton.isPressed) || (Pad != null && Pad.leftTrigger.isPressed);
    static bool DodgePressed() => Controls.Pressed("Dash") || (Pad != null && Pad.buttonEast.wasPressedThisFrame);
    static bool LampPressed() => Controls.Pressed("Lamp") || (Pad != null && Pad.buttonNorth.wasPressedThisFrame);
    static bool PotionPressed() => Controls.Pressed("Potion") || (Pad != null && Pad.buttonWest.wasPressedThisFrame);

    // ----- Movement -----

    void Look()
    {
        Vector2 turn = Vector2.zero;
        if (Pointer != null) turn += Pointer.delta.ReadValue() * Settings.Current.mouseSensitivity;
        if (Settings.Current.invertY) turn.y = -turn.y;
        if (Pad != null)
        {
            Vector2 stick = Pad.rightStick.ReadValue();
            stick = stick.normalized * Mathf.Pow(stick.magnitude, 1.6f);      // Fine control near the middle.
            if (Settings.Current.invertStickY) stick.y = -stick.y;
            float speed = Settings.Current.stickSensitivity;
            if (PadInput.Active && AimAssist(out Vector2 pull, out bool onTarget))
            {
                if (onTarget) speed *= Settings.Current.aimAssist == 2 ? 0.5f : 0.7f;   // Aim slows over an enemy.
                if (stick.magnitude > 0.05f || MoveInput().magnitude > 0.1f) turn += pull;
            }
            turn += stick * speed * Time.deltaTime;
        }
        turn *= Mathf.Lerp(1,.68f,aimBlend);
        transform.Rotate(0f, turn.x, 0f);
        pitch = Mathf.Clamp(pitch - turn.y, -80f, 80f);
    }

    // Aim assist for controllers (Settings: Off, Light, Strong): finds the living enemy
    // nearest the middle of the view, within a few degrees and 30 m, and gives the turn
    // needed to drift onto its chest this frame. onTarget is true when the aim is close.
    bool AimAssist(out Vector2 pull, out bool onTarget)
    {
        pull = Vector2.zero;
        onTarget = false;
        int level = Settings.Current.aimAssist;
        if (level == 0 || view == null) return false;
        float cone = level == 2 ? 12f : 8f;
        Transform eye = view.transform;
        Mummy best = null;
        float bestAngle = cone;
        foreach (Mummy enemy in Mummy.All)
        {
            if (enemy == null || enemy.IsDead || enemy.Sealed) continue;
            Vector3 to = enemy.transform.position + Vector3.up * enemy.Height * 0.6f - eye.position;
            if (to.magnitude > 30f) continue;
            float angle = Vector3.Angle(eye.forward, to);
            if (angle < bestAngle) { bestAngle = angle; best = enemy; }
        }
        if (best == null) return false;
        Vector3 aim = best.transform.position + Vector3.up * best.Height * 0.6f - eye.position;
        if (Physics.Linecast(eye.position, eye.position + aim * 0.9f, out RaycastHit hit) && hit.collider.GetComponentInParent<Mummy>() == null) return false;   // A wall in the way.
        Vector3 flat = Vector3.ProjectOnPlane(aim, Vector3.up);
        float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(eye.forward, Vector3.up), flat, Vector3.up);
        float wantPitch = -Mathf.Atan2(aim.y, flat.magnitude) * Mathf.Rad2Deg;
        float strength = (level == 2 ? 6f : 3f) * Time.deltaTime;
        pull = new Vector2(yaw * strength, (pitch - wantPitch) * strength);
        onTarget = bestAngle < cone * 0.5f;
        return true;
    }

    public bool Swimming { get; private set; }
    public bool HeadUnderwater { get; private set; }
    float drownTimer;

    // In water: swim where you look, Space to rise, C (or Ctrl) to sink. Breath runs out under water.
    bool Swim(GameState state)
    {
        Swimming = Underworld.InWater(transform.position + Vector3.up * 0.9f);
        HeadUnderwater = Underworld.InWater(view.transform.position);
        if (HeadUnderwater)
        {
            state.breath -= Time.deltaTime;
            if (state.breath <= 0f)
            {
                state.breath = 0f;
                drownTimer -= Time.deltaTime;
                if (drownTimer <= 0f) { drownTimer = 1f; GameController.Instance.DamagePlayer(8f); GameController.Instance.Say("You are drowning! Swim up for air!", true); }
            }
        }
        else state.breath = Mathf.Min(15f, state.breath + Time.deltaTime * 5f);
        if (!Swimming) return false;

        Vector2 input = MoveInput();
        Vector3 move = (view.transform.forward * input.y + transform.right * input.x) * 3.2f;
        bool up = Controls.Held("Jump / swim up") || Pad != null && Pad.buttonSouth.isPressed;
        bool down = Controls.Held("Swim down") || Controls.Held("Crouch") || Pad != null && Pad.buttonEast.isPressed;
        move.y += up ? 2.4f : down ? -2.4f : -0.25f;
        // Never rise far above the surface.
        if (transform.position.y + 1.4f > Underworld.WaterLevel + 0.15f && move.y > 0f) move.y = 0f;
        verticalSpeed = 0f;
        body.Move(move * Time.deltaTime);
        ClimbOut(input);
        return true;
    }

    // At the surface, swimming against a ledge lifts the explorer out of the water.
    void ClimbOut(Vector2 input)
    {
        if (input.y < 0.5f || HeadUnderwater) return;
        Vector3 ahead = transform.position + transform.forward * 0.9f + Vector3.up * 3f;
        if (Physics.Raycast(ahead, Vector3.down, out RaycastHit ledge, 3.2f, ~0, QueryTriggerInteraction.Ignore)
            && ledge.point.y > Underworld.WaterLevel + 0.1f && ledge.point.y - transform.position.y < 2.4f)
        {
            Quaternion facing = transform.rotation;
            TeleportTo(ledge.point + Vector3.up * 0.1f);
            transform.rotation = facing;
        }
    }

    // Developer console fly mode: through walls, where you look.
    bool FlyAround()
    {
        if (!DevConsole.Fly)
        {
            if (!body.enabled) body.enabled = true;
            return false;
        }
        body.enabled = false;
        Swimming = HeadUnderwater = false;
        Vector2 input = MoveInput();
        float speed = RunHeld() ? 20f : 7f;
        Vector3 move = (view.transform.forward * input.y + transform.right * input.x) * speed;
        if (Controls.Held("Jump / swim up")) move.y += speed * 0.7f;
        if (Controls.Held("Swim down") || Controls.Held("Crouch")) move.y -= speed * 0.7f;
        transform.position += move * Time.deltaTime;
        verticalSpeed = 0f;
        return true;
    }

    void Move(GameState state)
    {
        bool gamepadJump = padJump;
        padJump = false;
        if (FlyAround()) { LandingReset(); return; }
        if (Swim(state)) { LandingReset(); SetCrouch(false); return; }
        SetCrouch(!WheelOpen && (Controls.Held("Crouch") || stickHeld));
        bool takeOff = TryJump(gamepadJump);
        Vector2 input = MoveInput();
        bool running = RunHeld() && state.stamina > 1f && !Blocking && !Crouching && !Aiming;
        float speed = Blocking ? WalkSpeed * 0.5f : running ? RunSpeed : WalkSpeed;
        if (BowDraw > 0f || Aiming) speed *= .60f;
        if (Crouching) speed *= .52f;
        if (running && input.sqrMagnitude > 0.01f) UseStamina(state, 7f * Time.deltaTime);

        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
        if (dodgeTimer > 0f) move = dodgeDirection * DodgeSpeed;
        if (GameController.Instance.View?.haunting?.Slowed == true)
            move = Vector3.ClampMagnitude(move * RoyalHaunting.WalkFraction, WalkSpeed * .36f);
        if (takeOff) { verticalSpeed = JumpVelocity; jumped = true; }
        else if (body.isGrounded && !jumped) verticalSpeed = -2f;
        float dt = Time.deltaTime;
        move.y = verticalSpeed + Gravity * dt * .5f;
        verticalSpeed += Gravity * dt;
        Vector3 beforeMove = transform.position;
        CollisionFlags hit = body.Move(move * dt);
        if ((hit & CollisionFlags.Above) != 0 && verticalSpeed > 0) verticalSpeed = 0;
        if ((hit & CollisionFlags.Below) != 0 && jumped && verticalSpeed <= 0)
        {
            jumped = false;
            Sound.Step((stepVariant + 1) % 4, false, transform.position);
            stepDistance = 0;
        }
        jumpPose = Mathf.MoveTowards(jumpPose, jumped ? 1 : 0, dt * 9f);

        // A footstep every stride while walking on the ground.
        if (body.isGrounded && input.sqrMagnitude > 0.01f && dodgeTimer <= 0f)
        {
            Vector3 walked = transform.position - beforeMove;
            walked.y = 0;
            stepDistance += walked.magnitude;
            float stride = running ? 2.4f : 1.9f;
            if (GameController.Instance.View.shallows && GameController.Instance.View.shallows.Wet(transform.position))
                stride *= .79f;
            if (stepDistance >= stride)
            {
                stepDistance %= stride;
                stepVariant = (stepVariant + 1) % 4;
                Sound.Step(stepVariant, running, transform.position);
            }
        }
    }

    // A quick dash in the direction you are moving (backward if standing still).
    void Dodge(GameState state)
    {
        dodgeTimer -= Time.deltaTime;
        invulnerable -= Time.deltaTime;
        if (DevConsole.Fly || Swimming || WheelOpen || !body.enabled || !body.isGrounded || Crouching || !DodgePressed() || dodgeTimer > -0.35f) return;
        if (state.stamina < DodgeCost * 0.5f) { Sound.Play("stamina_empty", 0.6f); return; }
        UseStamina(state, DodgeCost);
        Vector2 input = MoveInput();
        dodgeDirection = input.sqrMagnitude > 0.01f ? (transform.right * input.x + transform.forward * input.y).normalized : -transform.forward;
        dodgeTimer = DodgeTime;
        invulnerable = DodgeTime + 0.08f;
        Sound.Play("dodge", 0.7f, 0.1f);
        Act("dodge");
    }

    void UseStamina(GameState state, float amount)
    {
        state.stamina = Mathf.Max(0f, state.stamina - amount);
        staminaPause = 0.6f;
    }

    void UpdateStamina(GameState state)
    {
        staminaPause -= Time.deltaTime;
        if (staminaPause <= 0f && !Blocking) state.stamina = Mathf.Min(state.maxStamina, state.stamina + StaminaRegen * Time.deltaTime);
    }

    // Remembers a recent safe place to stand, so a fall returns the player there.
    void RememberSafeSpot(GameController game)
    {
        safeTimer -= Time.deltaTime;
        if (safeTimer > 0f || !body.isGrounded) return;
        safeTimer = 0.5f;
        if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 1.5f, ~0, QueryTriggerInteraction.Ignore)
            && ground.collider.GetComponentInParent<Trap>() == null && (transform.position.y > Layout.LowestFloor - 0.5f || Underworld.Below(transform.position + Vector3.up)) && !Swimming)
            game.SafeSpot = transform.position;
    }

    // ----- Using things -----

    // Finds what the centre dot points at. First a straight line from the eye;
    // if that misses, the usable object closest to the line of sight (within a
    // small angle and in clear view) is chosen, so aiming need not be exact.
    internal bool OnPanel => Target && Target.hotspotId=="levers" && GameController.Instance.View.mechanism;
    internal void FindTarget()
    {
        Target = null;
        Vector3 eye = view.transform.position;
        Vector3 look = AimDirection;
        if (CastFromView(ViewReach + 2.4f, out RaycastHit hit))
        {
            Target = hit.collider.GetComponentInParent<Interactable>();
            if (Target != null && Target.isActiveAndEnabled)
            {
                var distance = (hit.point - transform.position).magnitude;
                if ((Target.kind == InteractKind.Mechanism || OnPanel) && distance < TreasuryMechanism.Reach ||
                    hit.distance <= ViewReach && distance < ReachDistance + 1f) return;
            }
            Target = null;
        }

        float bestAngle = AimAssistAngle;
        foreach (Interactable candidate in Interactable.Active)
        {
            if (candidate == null || candidate.kind is InteractKind.TrickStone or InteractKind.FloodSeal or InteractKind.Mechanism) continue;
            Collider shape = candidate.Shape;
            if (shape == null || !shape.enabled) continue;
            Vector3 toCentre = shape.bounds.center - eye;
            if (toCentre.magnitude > ViewReach + 0.5f || (shape.bounds.center - transform.position).magnitude > ReachDistance + 1f) continue;
            float angle = Vector3.Angle(look, toCentre);
            if (angle >= bestAngle) continue;
            if (Physics.Raycast(eye, toCentre.normalized, out RaycastHit blocker, toCentre.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && blocker.collider.GetComponentInParent<Interactable>() != candidate) continue;
            bestAngle = angle;
            Target = candidate;
        }
    }

    // Pushing on a false wall (no prompt is shown for these: they are secret).
    internal bool PushWall()
    {
        if (CastFromView(ViewReach, out RaycastHit hit) && (hit.point - transform.position).magnitude < ReachDistance)
        {
            HiddenWall wall = hit.collider.GetComponentInParent<HiddenWall>();
            if (wall != null) { wall.Open(); Act("use"); return true; }
        }
        return false;
    }

    // ----- Fighting -----

    // The nine available weapon slots use the number row.
    static readonly Key[] SlotKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
    static readonly string[] SlotNames = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };

    public static string SlotLabel(int slot) => slot >= 0 && slot < SlotNames.Length ? SlotNames[slot] : "";

    // The weapon wheel (version 2.9.1): while its key (G) or the middle mouse button is held,
    // every weapon is shown in a ring; moving the mouse (or the right stick) points at one,
    // and letting go takes it up. Looking around stops while the wheel is open.
    public bool WheelOpen { get; private set; }
    public int WheelChoice { get; private set; } = -1;
    Vector2 wheelAim;

    public static bool ForceWheel;     // Developer console "wheel": hold the wheel open.
    static bool WheelHeld() => ForceWheel || Controls.Held("Weapon wheel (hold)") || (Pointer != null && Pointer.middleButton.isPressed)
                               || (Pad != null && Pad.dpad.up.isPressed);

    // Which slot of the ring the aim points at, or -1 near the middle. Slot 0 is at the top
    // and the rest follow clockwise.
    public static int WheelSlot(Vector2 aim, int count)
    {
        if (count == 0 || aim.magnitude < 40f) return -1;
        float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;      // 90 is straight up.
        float step = 360f / count;
        return ((Mathf.RoundToInt((90f - angle) / step) % count) + count) % count;
    }

    void UpdateWheel(GameState state)
    {
        bool held = WheelHeld();
        if (held && !WheelOpen) { WheelOpen = true; wheelAim = Vector2.zero; WheelChoice = -1; }
        if (!WheelOpen) return;
        if (held)
        {
            if (Pointer != null) wheelAim += Pointer.delta.ReadValue();
            if (Pad != null && Pad.rightStick.ReadValue().magnitude > 0.5f) wheelAim = Pad.rightStick.ReadValue() * 200f;
            wheelAim = Vector2.ClampMagnitude(wheelAim, 200f);
            WheelChoice = WheelSlot(wheelAim, state.weapons.Count);
            return;
        }
        WheelOpen = false;            // Let go: take up the weapon pointed at.
        if (WheelChoice >= 0) Wield(state, WheelChoice);
    }

    void SwitchWeapons(GameState state)
    {
        UpdateWheel(state);
        if (WheelOpen) return;
        int chosen = -1;
        if (Keys != null)
            for (int i = 0; i < SlotKeys.Length; i++)
                if (Keys[SlotKeys[i]].wasPressedThisFrame) chosen = i;
        int step = 0;
        if (Pointer != null) { float wheel = Pointer.scroll.ReadValue().y; step = wheel > 0.1f ? -1 : wheel < -0.1f ? 1 : 0; }
        if (Pad != null) { if (Pad.rightShoulder.wasPressedThisFrame) step = 1; if (Pad.leftShoulder.wasPressedThisFrame) step = -1; }
        if (Controls.Pressed("Next weapon")) step = 1;
        if (Controls.Pressed("Previous weapon")) step = -1;
        if (chosen < 0 && step == 0) return;

        int current = state.weapons.IndexOf(state.weapon);
        Wield(state, chosen >= 0 ? chosen : (current + step + state.weapons.Count) % state.weapons.Count);
    }

    void CancelDraw()
    {
        if (BowDraw > 0) Sound.EndBowDraw();
        BowDraw = 0;
    }

    void Wield(GameState state, int slot)
    {
        if (slot < 0 || slot >= state.weapons.Count || state.weapons[slot] == state.weapon) return;
        state.weapon = state.weapons[slot];
        SettleGun();
        CancelDraw();
        holding = false;
        Sound.Play("weapon_pickup", 0.4f, 0.1f);
    }

    void Block(GameState state)
    {
        bool wantBlock = BlockHeld() && state.weapon != "bow" && !Weapons.IsGun(state.weapon) && dodgeTimer <= 0f;
        if (wantBlock && !Blocking)
        {
            blockStart = Time.time;
            if (bodyHands?.CanPunch != true || state.weapon is not ("khopesh" or "axe")) Act("block", true);
        }
        if (!wantBlock && Blocking && acting != null) acting.Release("block");
        Blocking = wantBlock;
    }

    internal static float MeleeDuration(bool heavy) => heavy ? .55f : .32f;
    internal static float MeleeContact(bool heavy) => heavy ? .28f : .1f;

    // Light attack on a tap, heavy attack on a long press. The bow draws while held.
    bool pressingStone;

    void Attack(GameState state)
    {
        attackCooldown -= Time.deltaTime;
        WeaponInfo weapon = Weapons.Get(state.weapon);

        // Changing equipment during the windup cancels the gesture. Switching
        // to bare hands at the instant of contact must not count as a punch.
        if (strikePending && swingItem != weapon.id)
        {
            strikePending = false;
            swingTimer = 0;
        }
        if (strikePending && Time.time >= strikeAt) { strikePending = false; Strike(state, weapon, heavySwing); }

        // A direct click presses the stone. Swallow the entire gesture, including release.
        bool held = AttackHeld();
        bool pressed = held && !triggerDown;
        triggerDown = held;
        if (pressingStone) { pressingStone = held; return; }
        if (pressed && Target && (OnPanel || Target.kind is InteractKind.TrickStone or InteractKind.Mechanism))
        {
            pressingStone = true;
            GameController.Instance.Interact(Target);
            Act("use");
            return;
        }
        if (Weapons.IsGun(weapon.id))
        {
            if (pressed) TryFireGun(state);
            return;
        }

        if (weapon.id == "bow")
        {
            if (AttackHeld() && state.arrows > 0 && attackCooldown <= 0f)
            {
                if (BowDraw == 0f) Act("bow_draw", true);
                float previous = BowDraw;
                BowDraw = Mathf.Min(1f, BowDraw + Time.deltaTime / 0.8f);
                if (previous < .125f && BowDraw >= .125f) Sound.Play("bow_draw", .46f, .04f);
            }
            else if (BowDraw > 0f)
            {
                float power = BowDraw;
                CancelDraw();
                ShootArrow(state, power);
                Act("bow_release");
                attackCooldown = weapon.cooldown;
            }
            else if (AttackHeld() && state.arrows == 0 && holdTime == 0f) { GameController.Instance.Say("No arrows left."); holdTime = 1f; }
            if (!AttackHeld()) holdTime = 0f;
            return;
        }

        if (AttackHeld())
        {
            if (!holding) { holding = true; holdTime = 0f; }
            holdTime += Time.deltaTime;
            return;
        }
        if (!holding) return;
        holding = false;
        if (attackCooldown > 0f || Blocking || dodgeTimer > 0f) return;

        if (weapon.id == "ibisfeed")
        {
            TryThrowFeed();
            return;
        }

        bool heavy = holdTime >= HeavyHoldTime && !weapon.ranged;
        float cost = weapon.stamina * (heavy ? 2f : 1f);
        if (state.stamina < cost * 0.5f) { Sound.Play("stamina_empty", 0.6f); return; }
        UseStamina(state, cost);

        if (weapon.id == "dynamite")
        {
            // Version 2.8: a stick of dynamite, lit and thrown; the blast clears a room.
            if (state.dynamite <= 0) { GameController.Instance.Say("No dynamite left."); return; }
            state.dynamite--;
            AimFrom(out Vector3 throwFrom, out Vector3 throwDirection);
            Projectile.Launch(Projectile.Kind.Dynamite, throwFrom, throwDirection * 15f + Vector3.up * 3f, weapon.damage, true);
            Sound.Play("flask_throw", 0.7f, 0.1f);
            Sound.Play("dynamite_fuse", 0.6f, 0.05f);
            Act("throw");
            attackCooldown = weapon.cooldown;
            swingTimer = swingLength = 0.3f;
            if (state.dynamite == 0) { state.weapons.Remove("dynamite"); state.weapon = state.weapons[state.weapons.Count - 1]; }
            return;
        }

        if (weapon.id == "scarabbomb")
        {
            // Version 2.17: the scarab bomb, thrown like a flask; its smoke kills scarabs.
            if (state.scarabBombs <= 0) { GameController.Instance.Say("No scarab bombs left."); return; }
            state.scarabBombs--;
            AimFrom(out Vector3 throwFrom, out Vector3 throwDirection);
            Projectile.Launch(Projectile.Kind.ScarabBomb, throwFrom, throwDirection * 13f + Vector3.up * 3f, weapon.damage, true);
            Sound.Play("flask_throw", 0.7f, 0.1f);
            Act("throw");
            attackCooldown = weapon.cooldown;
            swingTimer = swingLength = 0.3f;
            if (state.scarabBombs == 0) { state.weapons.Remove("scarabbomb"); state.weapon = state.weapons[state.weapons.Count - 1]; }
            return;
        }

        if (weapon.id == "flask")
        {
            if (state.flasks <= 0) { GameController.Instance.Say("No fire flasks left."); return; }
            state.flasks--;
            AimFrom(out Vector3 throwFrom, out Vector3 throwDirection);
            Projectile.Launch(Projectile.Kind.Flask, throwFrom, throwDirection * 14f + Vector3.up * 3f, weapon.damage, true);
            Sound.Play("flask_throw", 0.7f, 0.1f);
            Act("throw");
            attackCooldown = weapon.cooldown;
            swingTimer = swingLength = 0.3f;
            if (state.flasks == 0) { state.weapons.Remove("flask"); state.weapon = state.weapons[state.weapons.Count - 1]; }
            return;
        }

        // Swing now, strike a moment later (longer for a heavy blow).
        heavySwing = heavy;
        if (weapon.id == "fists" && bodyHands?.CanPunch == true)
        {
            bodyHands.BeginPunch(heavy);
            Coop.Send("ACT", heavy ? "punch_heavy" : "punch");
        }
        else if (weapon.id is "khopesh" or "axe" && bodyHands?.CanPunch == true)
        {
            bodyHands.BeginCut(weapon.id, heavy);
            Coop.Send("ACT", heavy ? "cut_heavy" : "cut");
        }
        else Act(heavy ? "attack_heavy" : "attack_light", false, heavy ? 1f : 1.1f);
        swingLength = MeleeDuration(heavy);
        swingTimer = swingLength;
        strikePending = true;
        swingItem = weapon.id;
        strikeAt = Time.time + MeleeContact(heavy);
        attackCooldown = weapon.cooldown * (heavy ? 1.5f : 1f);
        Sound.Play(SwingSound(weapon.id), heavy ? 0.9f : 0.6f, 0.12f);
    }

    // Version 2.17: every weapon has its own sound, for the swing and for the blow that lands.
    static string SwingSound(string id) =>
        id == "axe" ? "axe_swing" : id == "fists" ? "fist_swing" : "sword_swing";

    static string HitSound(string id) =>
        id == "fists" ? "punch_hit" : id == "axe" ? "axe_hit" : "sword_hit";

    static string ShotSound(string id) => id == "shotgun" ? "shotgun_blast" : "pistol_shot";

    // The sweep can extend past a thin wall. Check solid cover from the
    // explorer's chest even when the third-person camera sees around it.
    static bool Reachable(Vector3 origin, Collider target, Transform owner, out Vector3 point)
    {
        point = target is MeshCollider mesh && !mesh.convex ? target.bounds.ClosestPoint(origin) : target.ClosestPoint(origin);
        Vector3 delta = point - origin;
        float distance = delta.magnitude;
        return distance < .02f || !ShotCast(origin,delta/distance,distance-.01f,out var stop, true)
            || stop.collider.transform.IsChildOf(owner);
    }

    readonly System.Collections.Generic.List<Breakable> struckThings = new();
    readonly System.Collections.Generic.List<Mummy> targets = new();
    void Strike(GameState state, WeaponInfo weapon, bool heavy)
    {
        Vector3 strikePoint = ThirdPerson
            ? transform.position + Vector3.up * (1.3f - EyeDrop) + transform.forward * (weapon.reach + 0.2f)
            : view.transform.position + view.transform.forward * weapon.reach + Vector3.down * 0.3f;
        float damage = weapon.damage * (heavy ? weapon.heavyFactor : 1f);
        bool hitSpirit = weapon.id == "fists" && GameController.Instance.View?.haunting?.Punch(strikePoint, heavy) == true;
        bool hitSomething = hitSpirit;
        bool struckEnemy = hitSpirit;
        // Point at the surface under the reticle. A short unassisted ray
        // distinguishes a real wall hit from a swing through empty space.
        Vector3 palm = transform.position + Vector3.up * (1.42f - EyeDrop);
        Vector3 eye = view.transform.position, look = view.transform.forward;
        bool hardSurface = ShotCast(eye,look,weapon.reach+weapon.radius+(ThirdPerson ? CameraBack+1 : 0),out var contact)
            && Vector3.Distance(contact.point,palm) <= weapon.reach+weapon.radius+.09f
            && !contact.collider.GetComponentInParent<Mummy>();
        var force = weapon.id=="fists" ? CombatContact.Force.Fist : CombatContact.Force.Blade;
        bool heard = false;
        // A normal blow strikes the single nearest enemy; a heavy blow at most two.
        struckThings.Clear();
        targets.Clear();
        foreach (Collider other in Physics.OverlapSphere(strikePoint, weapon.radius, ~0, QueryTriggerInteraction.Ignore))
        {
            HiddenWall wall = other.GetComponentInParent<HiddenWall>();
            if (wall && weapon.id != "fists")
            {
                if (Reachable(palm,other,wall.transform,out var surface))
                {
                    if (!heard) CombatContact.At(force,other,surface,heavy);
                    heard = true;
                    wall.Open();
                }
                continue;
            }
            Breakable thing = other.GetComponentInParent<Breakable>();
            if (thing != null && !struckThings.Contains(thing))
            {
                if (!Reachable(palm,other,thing.transform,out var touch)) continue;
                struckThings.Add(thing);
                if (!heard)
                {
                    CombatContact.At(force,other,touch,heavy);
                    heard = true;
                }
                thing.Hit(transform.position,true);
                hitSomething = true;
                continue;
            }
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy && !enemy.IsDead && !targets.Contains(enemy) && Reachable(palm,other,enemy.transform,out _))
                targets.Add(enemy);
        }
        targets.Sort((x, y) => (x.transform.position - strikePoint).sqrMagnitude.CompareTo((y.transform.position - strikePoint).sqrMagnitude));
        int limit = (heavy ? 2 : 1) - (hitSpirit ? 1 : 0);
        for (int i = 0; i < targets.Count && i < limit; i++)
        {
            targets[i].TakeHit(damage, transform.position, heavy || weapon.id == "axe", weapon.id);
            hitSomething = struckEnemy = true;
        }
        if (!struckEnemy && !heard && hardSurface)
            CombatContact.At(force,contact.collider,contact.point,heavy);
        if (hitSomething)
        {
            if (struckEnemy) Sound.Play(HitSound(weapon.id), 0.9f, 0.1f);
            if (heavy && struckEnemy) Sound.Play("heavy_hit", 0.7f, 0.1f);          // A heavy blow lands with an extra thud.
            GameController.Instance.HitStop(heavy ? 0.09f : 0.05f);
            Shake(heavy ? 0.25f : 0.12f);
        }
        GameController.Instance.OnPlayerAttack(struckEnemy && !hitSpirit, weapon.id != "fists");
    }

    bool triggerDown;

    internal bool TryFireGun(GameState state)
    {
        if (attackCooldown > 0f || !Weapons.IsGun(state.weapon)) return false;
        WeaponInfo weapon = Weapons.Get(state.weapon);
        if (Settings.Current.limitedAmmo && !state.ammo.Change(weapon.id, -1)) return false;
        recoiling = weapon.id;
        FireGun(weapon);
        return true;
    }

    void FireGun(WeaponInfo weapon)
    {
        attackCooldown = weapon.cooldown;
        bool shotgun = weapon.id == "shotgun";
        if (!shotgun)
        {
            if (weaponModels.TryGetValue("pistol",out var first)) RevolverAction.Fire(first);
            if (handWeapons.TryGetValue("pistol",out var bodyModel)) RevolverAction.Fire(bodyModel);
        }
        swingTimer = swingLength = shotgun ? 0.3f : 0.15f;
        Sound.Play(ShotSound(weapon.id), shotgun ? 1f : 0.9f, 0.04f);
        Act(acting != null && acting.Has("pistol_shoot") ? "pistol_shoot" : "bow_release");
        Shake(shotgun ? 0.18f : 0.06f);
        AimFrom(out Vector3 from, out Vector3 direction);
        // The close-up hands need a softer reflection than the surrounding stone.
        var flash = new GameObject("Muzzle flash");
        flash.transform.position = from;
        var warm = new Color(1f, .75f, .4f);
        float brightness = shotgun ? 12f : 8f;
        var light = Atmosphere.PointLight(flash, warm, shotgun ? 10f : 8f, brightness, false);
        Atmosphere.LightLayers(light, Atmosphere.WorldLayer | Atmosphere.PartnerLayer);
        Atmosphere.NoHaze(light);
        var reflection = Atmosphere.Bounce(flash.transform, Vector3.zero, warm, 1.8f, brightness * .03f);
        Atmosphere.LightLayers(reflection, Atmosphere.HeldLayer);
        Destroy(flash, shotgun ? .08f : .06f);
        if (shotgun) { FireShotgun(weapon, from, direction); return; }
        if (!ShotCast(from, direction, 80f, out RaycastHit hit)) return;
        Mummy enemy = hit.collider.GetComponentInParent<Mummy>();
        Breakable jar = hit.collider.GetComponentInParent<Breakable>();
        if (enemy != null && !enemy.IsDead) enemy.TakeHit(weapon.damage, transform.position, false, weapon.id);
        else
        {
            CombatContact.At(CombatContact.Force.Bullet,hit.collider,hit.point);
            if (jar) jar.Hit(transform.position,true);
        }
        // A small spark where the bullet strikes.
        GameObject spark = Shapes.Part(PrimitiveType.Sphere, "Spark", null, hit.point, Vector3.one * 0.08f, Art.Glow(new Color(1f, 0.8f, 0.5f), 8f));
        Destroy(spark, 0.08f);
    }

    // The shotgun: the main charge (full damage) goes where the dot points, and four
    // pellets spread a little around it, each doing a sixth as much to whatever they hit.
    // So one enemy in the middle takes at least twice a pistol shot.
    void FireShotgun(WeaponInfo weapon, Vector3 from, Vector3 direction)
    {
        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized, up = Vector3.Cross(direction, right).normalized;
        bool contactPlayed = false;
        for (int i = 0; i < 5; i++)
        {
            Vector3 aim = i == 0 ? direction : (direction + (right * Mathf.Cos(i * 1.57f) + up * Mathf.Sin(i * 1.57f)) * 0.06f).normalized;
            if (!ShotCast(from, aim, i == 0 ? 60f : 30f, out RaycastHit hit)) continue;
            float damage = i == 0 ? weapon.damage : weapon.damage / 6f;
            Mummy enemy = hit.collider.GetComponentInParent<Mummy>();
            Breakable thing = hit.collider.GetComponentInParent<Breakable>();
            if (enemy != null && !enemy.IsDead) enemy.TakeHit(damage, transform.position, i == 0, "shotgun");
            else
            {
                // Keep five pellets from stacking five full-volume reports.
                if (!contactPlayed) CombatContact.At(CombatContact.Force.Bullet,hit.collider,hit.point);
                contactPlayed = true;
                if (thing) thing.Hit(transform.position,true);
            }
            GameObject spark = Shapes.Part(PrimitiveType.Sphere, "Spark", null, hit.point, Vector3.one * 0.07f, Art.Glow(new Color(1f, 0.8f, 0.5f), 8f));
            Destroy(spark, 0.08f);
        }
    }

    internal bool TryThrowFeed()
    {
        var game = GameController.Instance;
        if (game.State.weapon != "ibisfeed" || attackCooldown > 0 || Blocking || dodgeTimer > 0) return false;
        if (!IbisFeed.CanThrow(game)) return false;
        AimFrom(out var from, out var direction);
        game.View.feedFlight = Projectile.Launch(Projectile.Kind.IbisFeed, from, direction * 7.8f + Vector3.up * 1.55f, 0, true);
        Sound.Play("flask_throw", .42f, .12f);
        Act("throw");
        attackCooldown = Weapons.Get("ibisfeed").cooldown;
        swingTimer = swingLength = .3f;
        return true;
    }

    void ShootArrow(GameState state, float draw)
    {
        if (state.arrows <= 0) return;
        state.arrows--;
        AimFrom(out Vector3 from, out Vector3 direction);
        float power = Mathf.Lerp(0.35f, 1f, draw);
        Projectile.Launch(Projectile.Kind.Arrow, from, direction * 38f * power, Weapons.Get("bow").damage * power, true);
        Sound.Play("bow_release", 0.8f, 0.05f);
    }

    // Called by enemies, traps and darts. Works out dodges, blocks and parries.
    public HitResult ReceiveHit(float damage, Vector3 from, bool unblockable, Mummy attacker)
    {
        GameController game = GameController.Instance;
        GameState state = game.State;
        if (DevConsole.God) return HitResult.Dodged;
        damage *= Difficulty.EnemyDamage;
        if (invulnerable > 0f) return HitResult.Dodged;
        Vector3 toAttacker = from - transform.position;
        toAttacker.y = 0;
        bool facing = Vector3.Angle(transform.forward, toAttacker) < 75f;
        if (Blocking && facing && !unblockable)
        {
            if (Time.time - blockStart < ParryWindow && attacker != null)
            {
                Sound.Play("parry", 1f, 0.05f);
                game.HitStop(0.12f);
                Shake(0.15f);
                game.Say("Parried!", true);
                return HitResult.Parried;
            }
            float kept = state.hasShield ? 0.1f : 0.35f;
            UseStamina(state, damage * (state.hasShield ? 0.8f : 1.4f));
            if (state.stamina > 0f)
            {
                Sound.Play("block", 0.9f, 0.1f);
                Shake(0.1f);
                if (!AbsorbBlow(game, state, damage * kept)) game.DamagePlayer(damage * kept);
                return HitResult.Blocked;
            }
            game.Say("Your guard breaks!");
        }
        if (AbsorbBlow(game, state, damage)) return HitResult.Blocked;
        Shake(damage < 1f ? .05f : .3f);
        game.DamagePlayer(damage);
        if (state.health > 0f) Act("hit");
        return HitResult.Hit;
    }

    bool AbsorbBlow(GameController game, GameState state, float damage)
    {
        int before = state.durability;
        if (!state.AbsorbImpact(damage)) return false;
        Sound.Play("parry", damage <= 3 ? .22f : .58f, .06f);
        game.ArmourFlash = .29f;
        if (state.durability == 0) game.Say("Armour broken. Visit the trader for repairs.", true);
        else if (before > 20 && state.durability <= 20) game.Say("Armour is wearing thin. The trader can repair it.", true);
        game.SaveSoon();
        return true;
    }

    // ----- Held models and camera -----

    void UpdateHands(GameState state)
    {
        bool cut = CinematicView;
        bool alive = GameController.Instance.DeathTimer <= 0;
        bool holdingItem = alive && !(state.weapon == "ibisfeed" && GameController.Instance.View?.feedFlight);
        foreach (var pair in weaponModels)
        {
            bool show = holdingItem && pair.Key == state.weapon && !ThirdPerson && !cut;
            if (pair.Value.activeSelf != show) pair.Value.SetActive(show);
        }
        foreach (var pair in handWeapons)
        {
            bool show = holdingItem && pair.Key == state.weapon;  // Seen in the mirror too.
            if (pair.Value.activeSelf != show) pair.Value.SetActive(show);
        }
        if (shieldModel)
        {
            shieldModel.SetActive(alive && state.hasShield && (Blocking || Braced) && !ThirdPerson && !cut);
            shieldModel.transform.localPosition = Braced ? new Vector3(-.285f,-.334f,.241f) : new Vector3(-.348f,-.313f,.454f);
            shieldModel.transform.localRotation = Quaternion.Euler(Braced ? new Vector3(15,68,-23) : new Vector3(-8,-19,-9));
        }
        AnimateCharacter();

        if (recoiling != null && recoiling != state.weapon) SettleGun();
        swingTimer -= Time.deltaTime;
        float t = swingTimer > 0f ? 1f - swingTimer / swingLength : 0f;
        float swing = swingTimer > 0f ? Mathf.Sin(t * Mathf.PI) : 0f;
        if (swingTimer <= 0f) SettleGun();
        Vector3 rest = MeleeRest;
        weaponPivot.localPosition = Blocking ? new Vector3(0.1f, -0.25f, 0.6f) : rest;
        float power = heavySwing ? 1.4f : 1f;
        weaponPivot.localEulerAngles = Blocking ? new Vector3(-10, -60, -70) : new Vector3(swing * 70f * power, -swing * 40f, -swing * 30f * power);
        if (state.weapon is "khopesh" or "axe" && bodyHands?.CanPunch == true)
            bodyHands.Motion.FirstPerson(weaponPivot, rest);
        if (state.weapon == "bow") weaponPivot.localPosition = rest + new Vector3(-0.25f, 0.25f, -0.1f * BowDraw);
        if (Weapons.IsGun(state.weapon))
        {
            // Version 2.17: the gun turns in slightly so its barrel meets the centre dot about
            // 15 m ahead, and kicks up and back when fired (harder for the long guns).
            bool longGun = state.weapon != "pistol";
            Vector3 hold = longGun ? LongGunHold : PistolHold;
            float kick = recoiling == state.weapon ? swing * (longGun ? 1.6f : 1f) : 0f;
            ReticleLift = .022f * kick;
            // Front and rear sights sit just below the point of aim. Each
            // offset is measured from the weapon pivot, including the mesh offset.
            Vector3 sight = longGun ? new Vector3(.08f,-.202f,.439f) : new Vector3(.04f,-.230f,.36f);
            float raise = Mathf.SmoothStep(0, 1, aimBlend);
            float recoil = kick * Mathf.Lerp(1,.56f,raise);
            weaponPivot.localPosition = Vector3.Lerp(hold,sight,raise) + Vector3.back * (.07f*recoil) + Vector3.up * (.015f*recoil);
            Quaternion hip = Quaternion.LookRotation(new Vector3(0, 0, 15) - hold);
            weaponPivot.localRotation = Quaternion.Slerp(hip, longGun ? Quaternion.Euler(-2.78f,0,0) : Quaternion.identity, raise)
                * Quaternion.Euler(-16f*recoil, 0, 0);
        }
    }

    // The stair is clear behind a walking explorer. A partner may be next
    // to a wall, so leave their own camera alone when there is no safe shot.
    internal bool CanFrameAscent()
    {
        Vector3 pivot = transform.position + Vector3.up * 1.55f;
        return character && !Physics.SphereCast(pivot, .53f, -transform.forward, out _, 3.1f, ~0, QueryTriggerInteraction.Ignore);
    }

    float aimBlend;
    bool Braced => aimBlend >= .14f;

    void UpdateSights(GameController game)
    {
        bool gun = Weapons.IsGun(game.State.weapon);
        Aiming = gun && !game.Paused && !CinematicView && !WheelOpen && !game.CommandLineOpen
            && dodgeTimer <= 0 && BlockHeld();
        if (!Aiming && aimBlend == 0) return;
        aimBlend = !gun || game.Paused || CinematicView ? 0 :
            Mathf.MoveTowards(aimBlend, Aiming ? 1 : 0, Time.deltaTime * 5.8f);
        float normal = Settings.Current.fieldOfView;
        float scoped = Mathf.Max(40, normal * (ThirdPerson ? .82f : .7f));
        view.fieldOfView = Mathf.SmoothStep(normal, scoped, aimBlend);
    }

    void UpdateShake()
    {
        shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 1.2f);
        Vector3 jitter = shake > 0f ? Random.insideUnitSphere * shake * 0.08f : Vector3.zero;
        float dodgeTilt = dodgeTimer > 0f ? 6f : 0f;
        Vector3 local = new Vector3(0, 1.65f - EyeDrop, 0);
        if (ThirdPerson)
        {
            // Over the right shoulder, pulled in if a wall is in the way.
            Vector3 pivot = new Vector3(0, 1.6f - EyeDrop, 0);
            Vector3 offset = Quaternion.Euler(pitch, 0, 0) * new Vector3(0.6f * CameraBack / 3f, 0.25f, -CameraBack);
            offset = Vector3.Lerp(offset, Quaternion.Euler(pitch,0,0) * new Vector3(.47f,.086f,-1.33f),aimBlend);
            Vector3 worldPivot = transform.TransformPoint(pivot);
            Vector3 worldWanted = transform.TransformPoint(pivot + offset);
            float distance = offset.magnitude;
            if (Physics.SphereCast(worldPivot, 0.2f, (worldWanted - worldPivot).normalized, out RaycastHit wall, distance, ~0, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0.4f, wall.distance - 0.1f);
            local = pivot + offset.normalized * distance;
        }
        view.transform.localPosition = local + jitter;
        view.transform.localEulerAngles = new Vector3(pitch, 0, dodgeTilt);
        var passage = GameController.Instance.Passage;
        float lift = 0;
        if (passage.WideShot)
        {
            float t = Mathf.SmoothStep(0, 1, passage.Age / 1.5f);
            lift = .48f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, 1.44f, passage.Age));
            view.transform.localPosition = new Vector3(.24f - t * .44f, 1.89f - t * .49f, -2.61f - t * .43f);
            view.transform.LookAt(transform.position + Vector3.up * (1.1f + lift));
        }
        else if (FinisherActive)
        {
            // The cut: from the side, drifting slowly around the kill; the explorer is seen too.
            float t = 1f - (finisherUntil - Time.unscaledTime) / FinisherSeconds;
            view.transform.position = finisherFrom + finisherDrift * t;
            view.transform.LookAt(finisherTarget);
        }
        if (character && lift != ascentLift)
        {
            character.localPosition += Vector3.up * (lift - ascentLift);
            ascentLift = lift;
        }
        bool showBody = CinematicView && !ThirdPerson;
        if (showBody != cutShowsBody) { cutShowsBody = showBody; SetCharacterVisible(ThirdPerson || showBody); }
    }

    // Walking, striking, blocking and drawing poses for Oklahoma Smith.
    // One-off moves on the animated explorer (ignored with the older posed model).
    void Act(string clip, bool hold = false, float speed = 1f)
    {
        if (acting != null) acting.Play(clip, 0.08f, speed, hold);
        if (clip != "idle") Coop.Send("ACT", clip);        // The partner sees the swing too.
    }

    // Called by the game when the explorer falls, and when he gets up again.
    public void PlayDeath(bool dead)
    {
        if (acting == null) return;
        // The partner sees the persistent down state in POS, even on rejoin.
        // A separate one-shot ACT could outlast a quick revival.
        if (dead) acting.Play("death", .08f, 1f, true);
        else
        {
            acting.Release("death");
            acting.Loop("idle", .2f);
        }
        foreach (var pair in handWeapons) if (dead) pair.Value.SetActive(false);
    }

    void AnimateCharacter()
    {
        if (character == null) return;
        if (acting != null)
        {
            Vector3 step = transform.position - lastPosition;
            lastPosition = transform.position;
            step.y = 0;
            float pace = Time.deltaTime > 0f ? step.magnitude / Time.deltaTime : 0f;
            if (pace > 5.5f) acting.Loop("run", 0.2f, Mathf.Clamp(pace / RunSpeed, 0.8f, 1.3f));
            else if (pace > 0.4f) acting.Loop("walk", 0.2f, Mathf.Clamp(pace / WalkSpeed, 0.6f, 1.4f));
            else acting.Loop(Weapons.IsGun(GameController.Instance.State.weapon) && acting.Has("pistol_idle") ? "pistol_idle" : "idle", 0.3f);
            return;
        }
        Vector3 moved = transform.position - lastPosition;
        lastPosition = transform.position;
        moved.y = 0;
        float speed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
        float stride = Mathf.Clamp01(speed / RunSpeed);
        walkCycle += Time.deltaTime * (3f + speed * 1.2f) * (stride > 0.05f ? 1f : 0f);
        float swing = Mathf.Sin(walkCycle) * 38f * stride;
        if (legLeft != null) legLeft.localEulerAngles = new Vector3(swing, 0, 0);
        if (legRight != null) legRight.localEulerAngles = new Vector3(-swing, 0, 0);

        float attack = swingTimer > 0f ? Mathf.Sin((1f - swingTimer / swingLength) * Mathf.PI) : 0f;
        float rightArm = -swing * 0.6f;
        float leftArm = swing * 0.6f;
        if (Blocking) { rightArm = -75f; leftArm = -70f; }
        if (BowDraw > 0f) { rightArm = -85f; leftArm = -90f; }
        if (attack > 0f) rightArm = heavySwing ? -150f + attack * 130f : -110f + attack * 100f;
        if (armRight != null) armRight.localEulerAngles = new Vector3(rightArm, 0, Blocking ? -20f : 0f);
        if (armLeft != null) armLeft.localEulerAngles = new Vector3(leftArm, 0, Blocking ? 20f : 0f);
        if (torso != null) torso.localEulerAngles = new Vector3(dodgeTimer > 0f ? 18f : stride * 5f, attack * 15f, 0);
        if (head != null) head.localEulerAngles = new Vector3(Mathf.Clamp(pitch * 0.5f, -30f, 30f), 0, 0);
    }
}
