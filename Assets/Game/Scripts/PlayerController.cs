// PlayerController.cs
// First-person explorer: walking, looking, using objects, fighting and the lamp.
//
// Keyboard and mouse:
//   W A S D move, Shift run, mouse look, E use, L lamp, J journal, H hint, Esc menu
//   Left click: quick attack.  Hold left click and release: heavy attack.
//   Bow: hold left click to draw, release to shoot.  Fire flask: click to throw.
//   Right click (hold): block.  Blocking just before a blow lands is a parry,
//   which stuns the attacker.  Space: dodge (a quick dash; blows miss you).
//   1-6 or mouse wheel: change weapon.  R: drink a healing potion.
// Gamepad: left stick move, right stick look, A use, RT attack (hold for heavy),
//   LT block, B dodge, Y lamp, LB/RB change weapon, X potion, Start menu.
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

    public Camera view;
    public Interactable Target { get; private set; }   // What the player is looking at.
    public bool Blocking { get; private set; }
    public float BowDraw { get; private set; }         // 0..1 while drawing the bow.

    CharacterController body;
    Light lamp;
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
        camera.fieldOfView = 70f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        cameraObject.AddComponent<AudioListener>();
        Atmosphere.SetUpCamera(camera);

        PlayerController player = root.AddComponent<PlayerController>();
        player.body = controller;
        player.view = camera;

        // The lamp: a warm light held slightly to the left, casting soft shadows.
        GameObject lampObject = Shapes.Root("Lamp light", cameraObject.transform, new Vector3(-0.3f, 0.1f, -0.3f));
        player.lamp = Atmosphere.PointLight(lampObject, new Color(1f, 0.72f, 0.42f), 20f, Atmosphere.LampStrength, true);
        lampObject.AddComponent<Flicker>();

        player.lampModel = Shapes.ItemModel("lamp", cameraObject.transform);
        player.lampModel.transform.localPosition = new Vector3(-0.42f, -0.42f, 0.8f);
        player.lampModel.transform.localScale = Vector3.one * 0.55f;

        // One model for each weapon, shown only while that weapon is in hand.
        player.weaponPivot = Shapes.Root("Weapon pivot", cameraObject.transform, new Vector3(0.42f, -0.52f, 0.7f)).transform;
        foreach (WeaponInfo weapon in Weapons.All)
        {
            if (string.IsNullOrEmpty(weapon.model)) continue;
            GameObject held = weapon.id == "khopesh" ? Shapes.ItemModel("bronze khopesh", player.weaponPivot) : Models.Spawn(weapon.model, player.weaponPivot, Vector3.zero);
            if (held == null) held = Shapes.ItemModel("bronze khopesh", player.weaponPivot);
            held.transform.localEulerAngles = new Vector3(-15, -20, 0);
            if (weapon.id == "spear") { held.transform.localPosition = new Vector3(0, -0.6f, 0.1f); held.transform.localEulerAngles = new Vector3(75, -5, 0); }
            if (weapon.id == "bow") { held.transform.localPosition = new Vector3(-0.3f, 0.15f, 0.2f); held.transform.localEulerAngles = new Vector3(0, 0, -15); held.transform.localScale = Vector3.one * 0.7f; }
            if (weapon.id == "flask") held.transform.localScale = Vector3.one * 1.2f;
            held.SetActive(false);
            player.weaponModels[weapon.id] = held;
        }
        player.shieldModel = Models.Spawn("weapon_shield", cameraObject.transform, new Vector3(-0.55f, -0.6f, 0.75f), 0.8f, 10f);
        if (player.shieldModel != null) player.shieldModel.SetActive(false);

        // The lamp is so close to the held models that it would glare off them,
        // so they use unlit copies of their materials instead.
        foreach (Renderer part in cameraObject.GetComponentsInChildren<Renderer>(true))
        {
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Material[] materials = part.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = Art.Held(materials[i]);
            part.sharedMaterials = materials;
        }
        return player;
    }

    public void TeleportTo(Vector3 position)
    {
        body.enabled = false;
        transform.position = position;
        transform.rotation = Quaternion.identity;
        pitch = 0;
        verticalSpeed = 0;
        body.enabled = true;
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    void Update()
    {
        GameController game = GameController.Instance;
        UpdateHands(game.State);
        UpdateShake();
        if (game.Paused) return;
        GameState state = game.State;

        if (LookEnabled) Look();
        UpdateStamina(state);
        Dodge(state);
        Move(state);
        FindTarget();
        if (UsePressed() && Target != null) game.Interact(Target);
        SwitchWeapons(state);
        Block(state);
        Attack(state);
        if (PotionPressed()) game.DrinkPotion();
        if (LampPressed()) game.ToggleLamp();
        RememberSafeSpot(game);
        if (transform.position.y < -4f) game.PlayerFell();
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
            if (Keys.wKey.isPressed || Keys.upArrowKey.isPressed) input.y += 1;
            if (Keys.sKey.isPressed || Keys.downArrowKey.isPressed) input.y -= 1;
            if (Keys.dKey.isPressed || Keys.rightArrowKey.isPressed) input.x += 1;
            if (Keys.aKey.isPressed || Keys.leftArrowKey.isPressed) input.x -= 1;
        }
        if (Pad != null) input += Pad.leftStick.ReadValue();
        return Vector2.ClampMagnitude(input, 1f);
    }

    static bool RunHeld() => (Keys != null && Keys.leftShiftKey.isPressed) || (Pad != null && Pad.leftStickButton.isPressed);
    static bool UsePressed() => (Keys != null && Keys.eKey.wasPressedThisFrame) || (Pad != null && Pad.buttonSouth.wasPressedThisFrame);
    static bool AttackHeld() => (Pointer != null && Pointer.leftButton.isPressed) || (Pad != null && Pad.rightTrigger.isPressed);
    static bool BlockHeld() => (Pointer != null && Pointer.rightButton.isPressed) || (Pad != null && Pad.leftTrigger.isPressed);
    static bool DodgePressed() => (Keys != null && Keys.spaceKey.wasPressedThisFrame) || (Pad != null && Pad.buttonEast.wasPressedThisFrame);
    static bool LampPressed() => (Keys != null && Keys.lKey.wasPressedThisFrame) || (Pad != null && Pad.buttonNorth.wasPressedThisFrame);
    static bool PotionPressed() => (Keys != null && Keys.rKey.wasPressedThisFrame) || (Pad != null && Pad.buttonWest.wasPressedThisFrame);

    // ----- Movement -----

    void Look()
    {
        Vector2 turn = Vector2.zero;
        if (Pointer != null) turn += Pointer.delta.ReadValue() * MouseSensitivity;
        if (Pad != null) turn += Pad.rightStick.ReadValue() * StickSensitivity * Time.deltaTime;
        transform.Rotate(0f, turn.x, 0f);
        pitch = Mathf.Clamp(pitch - turn.y, -80f, 80f);
    }

    void Move(GameState state)
    {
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
        if (!DodgePressed() || dodgeTimer > -0.35f) return;
        if (state.stamina < DodgeCost * 0.5f) { Sound.Play("stamina_empty", 0.6f); return; }
        UseStamina(state, DodgeCost);
        Vector2 input = MoveInput();
        dodgeDirection = input.sqrMagnitude > 0.01f ? (transform.right * input.x + transform.forward * input.y).normalized : -transform.forward;
        dodgeTimer = DodgeTime;
        invulnerable = DodgeTime + 0.08f;
        Sound.Play("dodge", 0.7f, 0.1f);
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
            && ground.collider.GetComponentInParent<Trap>() == null && transform.position.y > -0.5f)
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
        if (Physics.Raycast(eye, look, out RaycastHit hit, ReachDistance, ~0, QueryTriggerInteraction.Ignore))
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
            if (toCentre.magnitude > ReachDistance + 0.5f) continue;
            float angle = Vector3.Angle(look, toCentre);
            if (angle >= bestAngle) continue;
            if (Physics.Raycast(eye, toCentre.normalized, out RaycastHit blocker, toCentre.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && blocker.collider.GetComponentInParent<Interactable>() != candidate) continue;
            bestAngle = angle;
            Target = candidate;
        }
    }

    // ----- Fighting -----

    void SwitchWeapons(GameState state)
    {
        int chosen = -1;
        if (Keys != null)
            for (int i = 0; i < 6; i++)
                if (Keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) chosen = i;
        int step = 0;
        if (Pointer != null) { float wheel = Pointer.scroll.ReadValue().y; step = wheel > 0.1f ? -1 : wheel < -0.1f ? 1 : 0; }
        if (Pad != null) { if (Pad.rightShoulder.wasPressedThisFrame) step = 1; if (Pad.leftShoulder.wasPressedThisFrame) step = -1; }
        if (chosen < 0 && step == 0) return;

        int current = state.weapons.IndexOf(state.weapon);
        int next = chosen >= 0 ? chosen : (current + step + state.weapons.Count) % state.weapons.Count;
        if (next < 0 || next >= state.weapons.Count || state.weapons[next] == state.weapon) return;
        state.weapon = state.weapons[next];
        BowDraw = 0f;
        holding = false;
        Sound.Play("weapon_pickup", 0.4f, 0.1f);
    }

    void Block(GameState state)
    {
        bool wantBlock = BlockHeld() && state.weapon != "bow" && dodgeTimer <= 0f;
        if (wantBlock && !Blocking) blockStart = Time.time;
        Blocking = wantBlock;
    }

    // Light attack on a tap, heavy attack on a long press. The bow draws while held.
    void Attack(GameState state)
    {
        attackCooldown -= Time.deltaTime;
        WeaponInfo weapon = Weapons.Get(state.weapon);

        if (strikePending && Time.time >= strikeAt) { strikePending = false; Strike(state, weapon, heavySwing); }

        if (weapon.id == "bow")
        {
            if (AttackHeld() && state.arrows > 0 && attackCooldown <= 0f)
            {
                if (BowDraw == 0f) Sound.Play("bow_draw", 0.6f, 0.05f);
                BowDraw = Mathf.Min(1f, BowDraw + Time.deltaTime / 0.8f);
            }
            else if (BowDraw > 0f)
            {
                ShootArrow(state, BowDraw);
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

        if (weapon.id == "flask")
        {
            if (state.flasks <= 0) { GameController.Instance.Say("No fire flasks left."); return; }
            state.flasks--;
            Vector3 throwFrom = view.transform.position + view.transform.forward * 0.6f;
            Projectile.Launch(Projectile.Kind.Flask, throwFrom, view.transform.forward * 14f + Vector3.up * 3f, weapon.damage, true);
            Sound.Play("flask_throw", 0.7f, 0.1f);
            attackCooldown = weapon.cooldown;
            swingTimer = swingLength = 0.3f;
            if (state.flasks == 0) { state.weapons.Remove("flask"); state.weapon = state.weapons[state.weapons.Count - 1]; }
            return;
        }

        // Swing now, strike a moment later (longer for a heavy blow).
        heavySwing = heavy;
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
        Vector3 strikePoint = view.transform.position + view.transform.forward * weapon.reach + Vector3.down * 0.3f;
        float damage = weapon.damage * (heavy ? weapon.heavyFactor : 1f);
        bool hitSomething = false;
        System.Collections.Generic.HashSet<Mummy> struck = new System.Collections.Generic.HashSet<Mummy>();
        foreach (Collider other in Physics.OverlapSphere(strikePoint, weapon.radius, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy enemy = other.GetComponentInParent<Mummy>();
            if (enemy == null || enemy.IsDead || !struck.Add(enemy)) continue;
            enemy.TakeHit(damage, transform.position, heavy || weapon.id == "axe");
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

    void ShootArrow(GameState state, float draw)
    {
        if (state.arrows <= 0) return;
        state.arrows--;
        Vector3 from = view.transform.position + view.transform.forward * 0.5f;
        float power = Mathf.Lerp(0.35f, 1f, draw);
        Projectile.Launch(Projectile.Kind.Arrow, from, view.transform.forward * 38f * power, Weapons.Get("bow").damage * power, true);
        Sound.Play("bow_release", 0.8f, 0.05f);
    }

    // Called by enemies, traps and darts. Works out dodges, blocks and parries.
    public HitResult ReceiveHit(float damage, Vector3 from, bool unblockable, Mummy attacker)
    {
        GameController game = GameController.Instance;
        GameState state = game.State;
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
                game.DamagePlayer(damage * kept);
                return HitResult.Blocked;
            }
            game.Say("Your guard breaks!");
        }
        Shake(0.3f);
        game.DamagePlayer(damage);
        return HitResult.Hit;
    }

    // ----- Held models and camera -----

    void UpdateHands(GameState state)
    {
        bool hasLamp = state.Has("lamp");
        lampModel.SetActive(hasLamp && !Blocking);
        lamp.enabled = hasLamp && state.lampOn;
        foreach (var pair in weaponModels) pair.Value.SetActive(pair.Key == state.weapon);
        if (shieldModel != null) shieldModel.SetActive(state.hasShield && Blocking);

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
    }

    void UpdateShake()
    {
        shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 1.2f);
        Vector3 jitter = shake > 0f ? Random.insideUnitSphere * shake * 0.08f : Vector3.zero;
        float dodgeTilt = dodgeTimer > 0f ? 6f : 0f;
        view.transform.localPosition = new Vector3(0, 1.65f, 0) + jitter;
        view.transform.localEulerAngles = new Vector3(pitch, 0, dodgeTilt);
    }
}
