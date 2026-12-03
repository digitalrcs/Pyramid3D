// PlayerController.cs
// First-person explorer: walking, looking, using objects, fighting and the lamp.
//
// Keyboard and mouse:
//   W A S D move, Shift run, mouse look, E use, L lamp, J journal, H hint, Esc menu
//   Left click: quick attack.  Hold left click and release: heavy attack.
//   Bow: hold left click to draw, release to shoot.  Fire flask: click to throw.
//   Right click (hold): block.  Blocking just before a blow lands is a parry,
//   which stuns the attacker.  Space: dodge (a quick dash; blows miss you).
//   1-9, 0, - and = (slots 10 to 12), mouse wheel, Q / Z: change weapon; hold G or the
//   middle mouse button for the weapon wheel.  R: drink a healing potion.
//   V: switch between first person and third person (see Oklahoma Smith).
// Gamepad (Xbox, PlayStation or other; see PadInput.cs for the whole layout): left stick
//   move, right stick look, A use, RT attack (hold for heavy), LT block, B dodge, Y lamp,
//   LB/RB change weapon, D-pad up (hold) weapon wheel, X potion, Start menu.
//   Aim assist and vibration are in the settings (Gameplay).
//
// Running, attacking, blocking and dodging use stamina, which recovers quickly
// when you stop.

using UnityEngine;
using UnityEngine.InputSystem;

public enum HitResult { Hit, Blocked, Parried, Dodged }

public class PlayerController : MonoBehaviour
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

    // Oklahoma Smith, the explorer seen in third person (a Blender model with
    // separately posed limbs, made by ArtSource/build_characters.py).
    Transform character, torso, head, armLeft, armRight, legLeft, legRight;
    readonly System.Collections.Generic.Dictionary<string, GameObject> handWeapons = new System.Collections.Generic.Dictionary<string, GameObject>();
    GameObject lampLightObject;
    float walkCycle;
    Vector3 lastPosition;
    static readonly Vector3 HandGrip = new Vector3(-0.007f, -0.684f, 0.069f);   // Right hand, relative to the shoulder.

    public Camera view;
    public Interactable Target { get; private set; }   // What the player is looking at.
    public bool Blocking { get; private set; }
    public float BowDraw { get; private set; }         // 0..1 while drawing the bow.

    CharacterController body;
    Light lamp, heldLamp;
    GameObject lampModel, shieldModel;
    Transform weaponPivot;
    readonly System.Collections.Generic.Dictionary<string, GameObject> weaponModels = new System.Collections.Generic.Dictionary<string, GameObject>();
    float pitch, verticalSpeed;
    float attackCooldown, swingTimer, swingLength = 0.3f, holdTime;
    bool holding, heavySwing, strikePending;
    float strikeAt;
    float blockStart, staminaPause;
    float dodgeTimer, invulnerable;
    Vector3 dodgeDirection;
    float shake;
    Interactable[] nearby = new Interactable[0];
    float nextScan, safeTimer;
    float stepDistance;    // Metres walked since the last footstep sound.
    int stepVariant;

    // Creates the player, the camera, the lamp light and the held models.
    public static PlayerController Spawn(Vector3 position)
    {
        GameObject root = new GameObject("Player");
        root.transform.position = position;
        CharacterController controller = root.AddComponent<CharacterController>();
        controller.height = 1.8f;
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

        // The lamp: a warm light held slightly to the left, casting soft shadows.
        GameObject lampObject = Shapes.Root("Lamp light", cameraObject.transform, new Vector3(-0.3f, 0.1f, -0.3f));
        player.lampLightObject = lampObject;
        player.lamp = Atmosphere.PointLight(lampObject, new Color(1f, 0.72f, 0.42f), 20f, Atmosphere.LampStrength, true);
        lampObject.AddComponent<Flicker>();
        // Version 2.7: the lamp lights only the world; this gentler copy at the same spot
        // lights the weapons in the hands, so they show their metal and wood without glare.
        Atmosphere.LightLayers(player.lamp, Atmosphere.WorldLayer);
        GameObject heldGlow = Shapes.Root("Lamp light on the hands", lampObject.transform, Vector3.zero);
        player.heldLamp = Atmosphere.PointLight(heldGlow, new Color(1f, 0.72f, 0.42f), 6f, Atmosphere.LampStrength * Atmosphere.HeldLampShare, false);
        Atmosphere.LightLayers(player.heldLamp, Atmosphere.HeldLayer);
        heldGlow.AddComponent<Flicker>();

        player.lampModel = Shapes.ItemModel("lamp", cameraObject.transform);
        player.lampModel.transform.localPosition = new Vector3(-0.42f, -0.42f, 0.8f);
        player.lampModel.transform.localScale = Vector3.one * 0.55f;

        // One model for each weapon, shown only while that weapon is in hand.
        player.weaponPivot = Shapes.Root("Weapon pivot", cameraObject.transform, new Vector3(0.42f, -0.52f, 0.7f)).transform;
        foreach (WeaponInfo weapon in Weapons.All)
        {
            if (string.IsNullOrEmpty(weapon.model) && weapon.id != "shotgun") continue;
            GameObject held = weapon.id == "shotgun" ? Shapes.ItemModel("shotgun", player.weaponPivot) : weapon.id == "khopesh" ? Shapes.ItemModel("bronze khopesh", player.weaponPivot) : Models.Spawn(weapon.model, player.weaponPivot, Vector3.zero);
            if (held == null) held = Shapes.ItemModel("bronze khopesh", player.weaponPivot);
            held.transform.localEulerAngles = new Vector3(-15, -20, 0);
            if (weapon.id == "spear") { held.transform.localPosition = new Vector3(0, -0.6f, 0.1f); held.transform.localEulerAngles = new Vector3(75, -5, 0); }
            if (weapon.id == "bow") { held.transform.localPosition = new Vector3(-0.3f, 0.15f, 0.2f); held.transform.localEulerAngles = new Vector3(0, 0, -15); held.transform.localScale = Vector3.one * 0.7f; }
            // Version 2.8: thrown weapons sit higher, inside the view (the flask was held below it).
            if (weapon.id == "flask" || weapon.id == "dynamite") { held.transform.localScale = Vector3.one * 1.2f; held.transform.localPosition = new Vector3(-0.06f, 0.24f, 0.02f); }
            if (weapon.id == "rifle") { held.transform.localPosition = new Vector3(-0.02f, 0.04f, 0.02f); held.transform.localEulerAngles = Vector3.zero; held.transform.localScale = Vector3.one; }
            if (weapon.id == "shotgun") { held.transform.localPosition = new Vector3(0, 0.05f, 0.1f); held.transform.localEulerAngles = Vector3.zero; held.transform.localScale = Vector3.one; }
            if (weapon.id == "pistol") { held.transform.localPosition = new Vector3(0, 0.08f, 0.05f); held.transform.localEulerAngles = Vector3.zero; held.transform.localScale = Vector3.one * 1.3f; }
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
        return player;
    }

    CharacterAnimation acting;     // Oklahoma's keyframed animations (anim_oklahoma.fbx).

    void BuildCharacter()
    {
        // Prefer the rigged, animated explorer.
        GameObject rigged = Models.Spawn("anim_oklahoma", transform, Vector3.zero);
        acting = CharacterAnimation.Attach(rigged);
        if (acting != null)
        {
            character = rigged.transform;
            // The rig's weapon hand is on the model's left; mirroring puts it in his right hand.
            character.localScale = new Vector3(-1f, 1f, 1f);
            Transform right = acting.Bone("hand.R"), left = acting.Bone("hand.L");
            foreach (WeaponInfo weapon in Weapons.All)
            {
                if (string.IsNullOrEmpty(weapon.model) || right == null) continue;
                Transform hand = weapon.id == "bow" && left != null ? left : right;
                GameObject held = weapon.id == "khopesh" ? Shapes.ItemModel("bronze khopesh", hand) : Models.Spawn(weapon.model, hand, Vector3.zero);
                if (held == null) continue;
                held.transform.localPosition = new Vector3(-0.04f, 0.126f, 0.01f);   // The grip point in the fist.
                held.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);       // Weapons point along the fist (bone Z).
                if (weapon.id == "spear") held.transform.localPosition += Vector3.forward * -0.5f;
                held.SetActive(false);
                handWeapons[weapon.id] = held;
            }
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
                held.transform.localEulerAngles = weapon.id == "spear" ? new Vector3(80, 0, 0) : weapon.id == "bow" ? new Vector3(0, 90, 0) : new Vector3(60, 0, 0);
                if (weapon.id == "spear") held.transform.localScale = Vector3.one * 0.8f;
                held.SetActive(false);
                handWeapons[weapon.id] = held;
            }
        SetCharacterVisible(false);
    }

    // The explorer is drawn only in third person.
    void SetCharacterVisible(bool visible)
    {
        if (character == null) return;
        foreach (Renderer part in character.GetComponentsInChildren<Renderer>(true))
            part.enabled = visible;   // Hidden entirely in first person (no shadow in the way).
    }

    public void ToggleView()
    {
        ThirdPerson = !ThirdPerson;
        SetCharacterVisible(ThirdPerson);
        // The lamp moves to the explorer's side so he is lit in third person.
        lampLightObject.transform.SetParent(ThirdPerson ? transform : view.transform, false);
        lampLightObject.transform.localPosition = ThirdPerson ? new Vector3(0.5f, 2.1f, -0.7f) : new Vector3(-0.3f, 0.1f, -0.3f);
        GameController.Instance.Say(ThirdPerson ? "Third person: you see Oklahoma Smith. Press V for first person." : "First person. Press V for third person.");
    }

    // A ray from the camera through the centre dot that ignores the explorer himself.
    bool CastFromView(float distance, out RaycastHit result)
    {
        result = default;
        RaycastHit[] hits = Physics.RaycastAll(view.transform.position, view.transform.forward, distance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<PlayerController>() == this) continue;
            result = hit;
            return true;
        }
        return false;
    }

    float ViewReach => ReachDistance + (ThirdPerson ? 3f : 0f);

    // Version 2.4.1: things lying on the floor to pick up (coins, relics, potions, ankhs)
    // never stop a shot. Bullets, arrows and flasks pass over them to what is behind.
    public static bool IsPickup(Collider collider)
    {
        Interactable thing = collider.GetComponentInParent<Interactable>();
        return thing != null && (thing.kind == InteractKind.Item || thing.kind == InteractKind.Ankh);
    }

    // Like Physics.Raycast, but passes through pickups and the explorer himself.
    public static bool ShotCast(Vector3 from, Vector3 direction, float distance, out RaycastHit result)
    {
        result = default;
        RaycastHit[] hits = Physics.RaycastAll(from, direction, distance, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (IsPickup(hit.collider) || hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            result = hit;
            return true;
        }
        return false;
    }

    // Where projectiles start, and the direction toward whatever the centre dot is on.
    void AimFrom(out Vector3 origin, out Vector3 direction)
    {
        origin = ThirdPerson ? transform.position + Vector3.up * 1.5f + transform.forward * 0.7f : view.transform.position + view.transform.forward * 0.5f;
        Vector3 target = ShotCast(view.transform.position, view.transform.forward, 80f, out RaycastHit hit) ? hit.point : view.transform.position + view.transform.forward * 80f;
        direction = (target - origin).normalized;
    }

    // How far the view looks up (negative) or down (positive), in degrees.
    public float Pitch { get => pitch; set => pitch = Mathf.Clamp(value, -80f, 80f); }

    public void TeleportTo(Vector3 position)
    {
        body.enabled = false;
        transform.position = position;
        transform.rotation = Quaternion.identity;
        pitch = 0;
        verticalSpeed = 0;
        body.enabled = true;
    }

    public void Shake(float amount)
    {
        if (Settings.Current.cameraShake) shake = Mathf.Max(shake, amount);
        PadInput.Rumble(amount * 0.7f, amount, 0.12f + amount * 0.3f);     // The controller feels it too.
    }

    void Update()
    {
        GameController game = GameController.Instance;
        UpdateHands(game.State);
        UpdateShake();
        if (game.Paused) return;
        if (Time.frameCount == game.MenuClosedFrame) return;    // B just closed a screen: not a dodge.
        GameState state = game.State;

        if (LookEnabled && !WheelOpen) Look();
        if (ViewPressed()) ToggleView();
        UpdateStamina(state);
        Dodge(state);
        Move(state);
        FindTarget();
        if (UsePressed() && Target != null) { game.Interact(Target); Act("use"); }
        else if (UsePressed()) PushWall();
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

    static Keyboard Keys => Keyboard.current;
    static Mouse Pointer => Mouse.current;
    static Gamepad Pad => Gamepad.current;

    static Vector2 MoveInput()
    {
        Vector2 input = Vector2.zero;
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
    static bool AttackHeld() => (Pointer != null && Pointer.leftButton.isPressed) || (Pad != null && Pad.rightTrigger.isPressed);
    static bool BlockHeld() => (Pointer != null && Pointer.rightButton.isPressed) || (Pad != null && Pad.leftTrigger.isPressed);
    static bool DodgePressed() => Controls.Pressed("Dodge / swim up") || (Pad != null && Pad.buttonEast.wasPressedThisFrame);
    static bool LampPressed() => Controls.Pressed("Lamp") || (Pad != null && Pad.buttonNorth.wasPressedThisFrame);
    static bool ViewPressed() => Controls.Pressed("View") || (Pad != null && Pad.rightStickButton.wasPressedThisFrame);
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
        bool up = Controls.Held("Dodge / swim up") || Pad != null && Pad.buttonSouth.isPressed;
        bool down = Controls.Held("Swim down") || Keys != null && Keys.leftCtrlKey.isPressed || Pad != null && Pad.buttonEast.isPressed;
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
        if (Controls.Held("Dodge / swim up")) move.y += speed * 0.7f;
        if (Controls.Held("Swim down") || Keys != null && Keys.leftCtrlKey.isPressed) move.y -= speed * 0.7f;
        transform.position += move * Time.deltaTime;
        verticalSpeed = 0f;
        return true;
    }

    void Move(GameState state)
    {
        if (FlyAround()) return;
        if (Swim(state)) return;
        Vector2 input = MoveInput();
        bool running = RunHeld() && state.stamina > 1f && !Blocking;
        float speed = Blocking ? WalkSpeed * 0.5f : running ? RunSpeed : WalkSpeed;
        if (BowDraw > 0f) speed *= 0.6f;
        if (running && input.sqrMagnitude > 0.01f) UseStamina(state, 7f * Time.deltaTime);

        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
        if (dodgeTimer > 0f) move = dodgeDirection * DodgeSpeed;
        verticalSpeed = body.isGrounded ? -2f : verticalSpeed + Gravity * Time.deltaTime;
        move.y = verticalSpeed;
        body.Move(move * Time.deltaTime);

        // A footstep every stride while walking on the ground.
        if (body.isGrounded && input.sqrMagnitude > 0.01f && dodgeTimer <= 0f)
        {
            stepDistance += speed * input.magnitude * Time.deltaTime;
            float stride = running ? 2.4f : 1.9f;
            if (stepDistance > stride)
            {
                stepDistance = 0f;
                stepVariant = (stepVariant + 1) % 3;
                Sound.Play("footstep" + stepVariant, 0.35f, 0.1f);
            }
        }
    }

    // A quick dash in the direction you are moving (backward if standing still).
    void Dodge(GameState state)
    {
        dodgeTimer -= Time.deltaTime;
        invulnerable -= Time.deltaTime;
        if (DevConsole.Fly || Swimming || !DodgePressed() || dodgeTimer > -0.35f) return;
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
    void FindTarget()
    {
        Target = null;
        Vector3 eye = view.transform.position;
        Vector3 look = view.transform.forward;
        if (CastFromView(ViewReach, out RaycastHit hit) && (hit.point - transform.position).magnitude < ReachDistance + 1f)
        {
            Target = hit.collider.GetComponentInParent<Interactable>();
            if (Target != null) return;
        }

        if (Time.time > nextScan) { nearby = FindObjectsByType<Interactable>(); nextScan = Time.time + 0.5f; }
        float bestAngle = AimAssistAngle;
        foreach (Interactable candidate in nearby)
        {
            if (candidate == null) continue;
            Collider shape = candidate.GetComponent<Collider>();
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
    void PushWall()
    {
        if (CastFromView(ViewReach, out RaycastHit hit) && (hit.point - transform.position).magnitude < ReachDistance)
        {
            HiddenWall wall = hit.collider.GetComponentInParent<HiddenWall>();
            if (wall != null) { wall.Open(); Act("use"); }
        }
    }

    // ----- Fighting -----

    // The keys for weapon slots 1 to 12: the number row 1 to 9, then 0, minus and equals.
    static readonly Key[] SlotKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0, Key.Minus, Key.Equals };
    static readonly string[] SlotNames = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };

    // What is shown beside a weapon slot on the screen ("" past the twelfth: use the wheel).
    public static string SlotLabel(int slot) => slot < SlotNames.Length ? SlotNames[slot] : "";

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

    void Wield(GameState state, int slot)
    {
        if (slot < 0 || slot >= state.weapons.Count || state.weapons[slot] == state.weapon) return;
        state.weapon = state.weapons[slot];
        BowDraw = 0f;
        holding = false;
        Sound.Play("weapon_pickup", 0.4f, 0.1f);
    }

    void Block(GameState state)
    {
        bool wantBlock = BlockHeld() && state.weapon != "bow" && dodgeTimer <= 0f;
        if (wantBlock && !Blocking) { blockStart = Time.time; Act("block", true); }
        if (!wantBlock && Blocking && acting != null) acting.Release("block");
        Blocking = wantBlock;
    }

    // Light attack on a tap, heavy attack on a long press. The bow draws while held.
    void Attack(GameState state)
    {
        attackCooldown -= Time.deltaTime;
        WeaponInfo weapon = Weapons.Get(state.weapon);

        if (strikePending && Time.time >= strikeAt) { strikePending = false; Strike(state, weapon, heavySwing); }

        if (weapon.id == "pistol" || weapon.id == "shotgun" || weapon.id == "rifle")
        {
            // The explorer's service revolver: one shot per click, and it never runs dry.
            bool pressed = AttackHeld() && !triggerDown;
            triggerDown = AttackHeld();
            if (pressed && attackCooldown <= 0f) FirePistol(weapon);
            return;
        }

        if (weapon.id == "bow")
        {
            if (AttackHeld() && state.arrows > 0 && attackCooldown <= 0f)
            {
                if (BowDraw == 0f) { Sound.Play("bow_draw", 0.6f, 0.05f); Act("bow_draw", true); }
                BowDraw = Mathf.Min(1f, BowDraw + Time.deltaTime / 0.8f);
            }
            else if (BowDraw > 0f)
            {
                ShootArrow(state, BowDraw);
                Act("bow_release");
                BowDraw = 0f;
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
            Act("throw");
            attackCooldown = weapon.cooldown;
            swingTimer = swingLength = 0.3f;
            if (state.dynamite == 0) { state.weapons.Remove("dynamite"); state.weapon = state.weapons[state.weapons.Count - 1]; }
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
        Act(heavy ? "attack_heavy" : weapon.id == "spear" ? "thrust" : "attack_light", false, heavy ? 1f : 1.1f);
        swingLength = heavy ? 0.55f : 0.32f;
        swingTimer = swingLength;
        strikePending = true;
        strikeAt = Time.time + (heavy ? 0.28f : 0.1f);
        attackCooldown = weapon.cooldown * (heavy ? 1.5f : 1f);
        string whoosh = weapon.id == "spear" ? "spear_thrust" : weapon.id == "axe" ? "axe_swing" : "sword_swing";
        Sound.Play(whoosh, heavy ? 0.9f : 0.6f, 0.12f);
    }

    // Everything inside the weapon's strike area in front of the player is hit.
    void Strike(GameState state, WeaponInfo weapon, bool heavy)
    {
        Vector3 strikePoint = ThirdPerson
            ? transform.position + Vector3.up * 1.3f + transform.forward * (weapon.reach + 0.2f)
            : view.transform.position + view.transform.forward * weapon.reach + Vector3.down * 0.3f;
        float damage = weapon.damage * (heavy ? weapon.heavyFactor : 1f);
        bool hitSomething = false;
        // A normal blow strikes the single nearest enemy; a heavy blow at most two.
        System.Collections.Generic.List<Breakable> struckThings = new System.Collections.Generic.List<Breakable>();
        System.Collections.Generic.List<Mummy> targets = new System.Collections.Generic.List<Mummy>();
        foreach (Collider other in Physics.OverlapSphere(strikePoint, weapon.radius, ~0, QueryTriggerInteraction.Ignore))
        {
            HiddenWall wall = other.GetComponentInParent<HiddenWall>();
            if (wall != null && weapon.id != "fists") { wall.Open(); continue; }
            Breakable thing = other.GetComponentInParent<Breakable>();
            if (thing != null && !struckThings.Contains(thing)) { struckThings.Add(thing); thing.Hit(transform.position); hitSomething = true; continue; }
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy != null && !enemy.IsDead && !targets.Contains(enemy)) targets.Add(enemy);
        }
        targets.Sort((x, y) => (x.transform.position - strikePoint).sqrMagnitude.CompareTo((y.transform.position - strikePoint).sqrMagnitude));
        int limit = heavy ? 2 : 1;
        for (int i = 0; i < targets.Count && i < limit; i++)
        {
            targets[i].TakeHit(damage, transform.position, heavy || weapon.id == "axe", weapon.id);
            hitSomething = true;
        }
        if (hitSomething)
        {
            Sound.Play(weapon.id == "fists" ? "punch_hit" : heavy ? "heavy_hit" : "sword_hit", 0.9f, 0.1f);
            GameController.Instance.HitStop(heavy ? 0.09f : 0.05f);
            Shake(heavy ? 0.25f : 0.12f);
        }
        GameController.Instance.OnPlayerAttack(hitSomething, weapon.id != "fists");
    }

    bool triggerDown;

    void FirePistol(WeaponInfo weapon)
    {
        attackCooldown = weapon.cooldown;
        bool shotgun = weapon.id == "shotgun", rifle = weapon.id == "rifle";
        swingTimer = swingLength = shotgun || rifle ? 0.3f : 0.15f;
        Sound.Play("pistol_shot", shotgun || rifle ? 1f : 0.9f, 0.06f);
        if (shotgun || rifle) Sound.Play("heavy_hit", rifle ? 0.8f : 0.5f, 0.1f);     // A deeper boom under the crack.
        Shake(rifle ? 0.3f : shotgun ? 0.18f : 0.06f);
        AimFrom(out Vector3 from, out Vector3 direction);
        if (shotgun) { FireShotgun(weapon, from, direction); return; }
        GameObject flash = new GameObject("Muzzle flash");
        flash.transform.position = from;
        Atmosphere.PointLight(flash, new Color(1f, 0.75f, 0.4f), rifle ? 12f : 8f, rifle ? 45f : 25f, false);
        Destroy(flash, rifle ? 0.09f : 0.06f);
        if (!ShotCast(from, direction, rifle ? 150f : 80f, out RaycastHit hit)) return;
        Mummy enemy = hit.collider.GetComponentInParent<Mummy>();
        Breakable jar = hit.collider.GetComponentInParent<Breakable>();
        if (enemy != null && !enemy.IsDead) enemy.TakeHit(weapon.damage, transform.position, false, weapon.id);
        else if (jar != null) jar.Hit(transform.position);
        else Sound.PlayAt("arrow_hit", hit.point, 0.5f, 0.2f);
        // A small spark where the bullet strikes.
        GameObject spark = Shapes.Part(PrimitiveType.Sphere, "Spark", null, hit.point, Vector3.one * 0.08f, Art.Glow(new Color(1f, 0.8f, 0.5f), 8f));
        Destroy(spark, 0.08f);
    }

    // The shotgun: the main charge (full damage) goes where the dot points, and four
    // pellets spread a little around it, each doing a sixth as much to whatever they hit.
    // So one enemy in the middle takes at least twice a pistol shot.
    void FireShotgun(WeaponInfo weapon, Vector3 from, Vector3 direction)
    {
        GameObject flash = new GameObject("Muzzle flash");
        flash.transform.position = from;
        Atmosphere.PointLight(flash, new Color(1f, 0.75f, 0.4f), 10f, 40f, false);
        Destroy(flash, 0.08f);
        Vector3 right = Vector3.Cross(Vector3.up, direction).normalized, up = Vector3.Cross(direction, right).normalized;
        for (int i = 0; i < 5; i++)
        {
            Vector3 aim = i == 0 ? direction : (direction + (right * Mathf.Cos(i * 1.57f) + up * Mathf.Sin(i * 1.57f)) * 0.06f).normalized;
            if (!ShotCast(from, aim, i == 0 ? 60f : 30f, out RaycastHit hit)) continue;
            float damage = i == 0 ? weapon.damage : weapon.damage / 6f;
            Mummy enemy = hit.collider.GetComponentInParent<Mummy>();
            Breakable thing = hit.collider.GetComponentInParent<Breakable>();
            if (enemy != null && !enemy.IsDead) enemy.TakeHit(damage, transform.position, i == 0, "shotgun");
            else if (thing != null) thing.Hit(transform.position);
            else if (i == 0) Sound.PlayAt("arrow_hit", hit.point, 0.6f, 0.2f);
            GameObject spark = Shapes.Part(PrimitiveType.Sphere, "Spark", null, hit.point, Vector3.one * 0.07f, Art.Glow(new Color(1f, 0.8f, 0.5f), 8f));
            Destroy(spark, 0.08f);
        }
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
        if (attacker != null && state.armorCharges > 0)
        {
            state.armorCharges--;
            Sound.Play("parry", 0.9f, 0.05f);
            Shake(0.12f);
            game.ArmourFlash = 0.35f;
            game.Say(state.armorCharges > 0 ? "Your magic armour turns the blow aside. (" + state.armorCharges + " left)" : "Your magic armour turns the blow aside, and its glow fades.", true);
            return HitResult.Blocked;
        }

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
                game.DamagePlayer(damage * kept);
                return HitResult.Blocked;
            }
            game.Say("Your guard breaks!");
        }
        Shake(0.3f);
        game.DamagePlayer(damage);
        if (state.health > 0f) Act("hit");
        return HitResult.Hit;
    }

    // ----- Held models and camera -----

    void UpdateHands(GameState state)
    {
        bool hasLamp = state.Has("lamp");
        lampModel.SetActive(hasLamp && !Blocking && !ThirdPerson);
        lamp.enabled = hasLamp && state.lampOn;
        heldLamp.enabled = lamp.enabled;
        foreach (var pair in weaponModels) pair.Value.SetActive(pair.Key == state.weapon && !ThirdPerson);
        foreach (var pair in handWeapons) pair.Value.SetActive(pair.Key == state.weapon && ThirdPerson);
        if (shieldModel != null) shieldModel.SetActive(state.hasShield && Blocking && !ThirdPerson);
        AnimateCharacter();

        swingTimer -= Time.deltaTime;
        float t = swingTimer > 0f ? 1f - swingTimer / swingLength : 0f;
        float swing = swingTimer > 0f ? Mathf.Sin(t * Mathf.PI) : 0f;
        Vector3 rest = new Vector3(0.42f, -0.52f, 0.7f);
        if (state.weapon == "spear")
            weaponPivot.localPosition = rest + new Vector3(-0.15f * swing, 0.1f * swing, 0.6f * swing);
        else
        {
            weaponPivot.localPosition = Blocking ? new Vector3(0.1f, -0.25f, 0.6f) : rest;
            float power = heavySwing ? 1.4f : 1f;
            weaponPivot.localEulerAngles = Blocking ? new Vector3(-10, -60, -70) : new Vector3(swing * 70f * power, -swing * 40f, -swing * 30f * power);
        }
        if (state.weapon == "bow") weaponPivot.localPosition = rest + new Vector3(-0.25f, 0.25f, -0.1f * BowDraw);
        if (state.weapon == "pistol" || state.weapon == "shotgun" || state.weapon == "rifle")
        {
            weaponPivot.localPosition = new Vector3(0.3f, -0.32f, 0.62f) + Vector3.back * swing * 0.06f;
            weaponPivot.localEulerAngles = new Vector3(-swing * 18f, 0, 0);
        }
    }

    void UpdateShake()
    {
        shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 1.2f);
        Vector3 jitter = shake > 0f ? Random.insideUnitSphere * shake * 0.08f : Vector3.zero;
        float dodgeTilt = dodgeTimer > 0f ? 6f : 0f;
        Vector3 local = new Vector3(0, 1.65f, 0);
        if (ThirdPerson)
        {
            // Over the right shoulder, pulled in if a wall is in the way.
            Vector3 pivot = new Vector3(0, 1.6f, 0);
            Vector3 offset = Quaternion.Euler(pitch, 0, 0) * new Vector3(0.6f, 0.25f, -3f);
            Vector3 worldPivot = transform.TransformPoint(pivot);
            Vector3 worldWanted = transform.TransformPoint(pivot + offset);
            float distance = offset.magnitude;
            if (Physics.SphereCast(worldPivot, 0.2f, (worldWanted - worldPivot).normalized, out RaycastHit wall, distance, ~0, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(0.4f, wall.distance - 0.1f);
            local = pivot + offset.normalized * distance;
        }
        view.transform.localPosition = local + jitter;
        view.transform.localEulerAngles = new Vector3(pitch, 0, dodgeTilt);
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
        if (dead) Act("death", true); else acting.Release("death");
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
            else acting.Loop("idle", 0.3f);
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
