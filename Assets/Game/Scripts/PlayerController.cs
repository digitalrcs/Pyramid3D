// PlayerController.cs
// First-person explorer: walking, looking, using objects, swinging the
// khopesh and carrying the lamp. Works with keyboard and mouse or a gamepad.
//
// Keyboard: W A S D move, Shift run, mouse look, E use, left click attack,
//           L lamp, J journal, H hint, Esc pause.
// Gamepad:  left stick move, right stick look, A use, right trigger attack,
//           Y lamp, Start pause.

using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    const float WalkSpeed = 4.5f;
    const float RunSpeed = 7f;
    const float MouseSensitivity = 0.1f;   // Degrees per pixel of mouse movement.
    const float StickSensitivity = 140f;   // Degrees per second at full stick.
    const float Gravity = -20f;
    const float ReachDistance = 3.5f;      // How far away the player can use things.
    const float AimAssistAngle = 12f;      // Degrees off the centre dot that still count as aiming at something.
    const float SwordDamage = 34f;         // Three blows defeat a Mummy.
    const float FistDamage = 12f;

    public static bool LookEnabled = true; // Turned off by the screenshot tour.

    public Camera view;
    public Interactable Target { get; private set; }   // What the player is looking at.

    CharacterController body;
    Light lamp;
    GameObject lampModel, swordModel;
    Transform swordPivot;
    float pitch;
    float verticalSpeed;
    float attackCooldown;
    float swingTimer;
    Interactable[] nearby = new Interactable[0];
    float nextScan;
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

        PlayerController player = root.AddComponent<PlayerController>();
        player.body = controller;
        player.view = camera;

        // The lamp: a warm light held slightly to the left, casting soft shadows.
        GameObject lampObject = Shapes.Root("Lamp light", cameraObject.transform, new Vector3(-0.3f, 0.1f, -0.3f));
        player.lamp = lampObject.AddComponent<Light>();
        player.lamp.type = LightType.Point;
        player.lamp.color = new Color(1f, 0.72f, 0.42f);
        player.lamp.range = 20f;
        player.lamp.intensity = 11f;
        player.lamp.shadows = LightShadows.Soft;
        lampObject.AddComponent<Flicker>();

        player.lampModel = Shapes.ItemModel("lamp", cameraObject.transform);
        player.lampModel.transform.localPosition = new Vector3(-0.42f, -0.42f, 0.8f);
        player.lampModel.transform.localScale = Vector3.one * 0.55f;
        player.swordPivot = Shapes.Root("Sword pivot", cameraObject.transform, new Vector3(0.42f, -0.52f, 0.7f)).transform;
        player.swordModel = Shapes.ItemModel("bronze khopesh", player.swordPivot);
        player.swordModel.transform.localEulerAngles = new Vector3(-15, -20, 0);
        player.swordModel.transform.localScale = Vector3.one * 1.1f;

        // The lamp is so close to the held models that it would glare off them,
        // so they use self-lit copies of their materials instead.
        foreach (Renderer part in cameraObject.GetComponentsInChildren<Renderer>(true))
        {
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            part.sharedMaterial = Art.Held(part.sharedMaterial);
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

    void Update()
    {
        GameController game = GameController.Instance;
        UpdateHands(game.State);
        if (game.Paused) return;

        if (LookEnabled) Look();
        Move();
        FindTarget();
        if (UsePressed() && Target != null) game.Interact(Target);
        if (AttackPressed()) Attack(game.State);
        if (LampPressed()) game.ToggleLamp();
        if (transform.position.y < -4f) game.PlayerFell();
    }

    // ----- Input -----

    static Vector2 MoveInput()
    {
        Vector2 input = Vector2.zero;
        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.wKey.isPressed || keys.upArrowKey.isPressed) input.y += 1;
            if (keys.sKey.isPressed || keys.downArrowKey.isPressed) input.y -= 1;
            if (keys.dKey.isPressed || keys.rightArrowKey.isPressed) input.x += 1;
            if (keys.aKey.isPressed || keys.leftArrowKey.isPressed) input.x -= 1;
        }
        if (Gamepad.current != null) input += Gamepad.current.leftStick.ReadValue();
        return Vector2.ClampMagnitude(input, 1f);
    }

    static bool Running() =>
        (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
        (Gamepad.current != null && Gamepad.current.leftStickButton.isPressed);

    static bool UsePressed() =>
        (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

    static bool AttackPressed() =>
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.rightTrigger.wasPressedThisFrame);

    static bool LampPressed() =>
        (Keyboard.current != null && Keyboard.current.lKey.wasPressedThisFrame) ||
        (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);

    // ----- Actions -----

    void Look()
    {
        Vector2 turn = Vector2.zero;
        if (Mouse.current != null) turn += Mouse.current.delta.ReadValue() * MouseSensitivity;
        if (Gamepad.current != null) turn += Gamepad.current.rightStick.ReadValue() * StickSensitivity * Time.deltaTime;
        transform.Rotate(0f, turn.x, 0f);
        pitch = Mathf.Clamp(pitch - turn.y, -80f, 80f);
        view.transform.localEulerAngles = new Vector3(pitch, 0, 0);
    }

    void Move()
    {
        Vector2 input = MoveInput();
        float speed = Running() ? RunSpeed : WalkSpeed;
        Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;
        verticalSpeed = body.isGrounded ? -2f : verticalSpeed + Gravity * Time.deltaTime;
        move.y = verticalSpeed;
        body.Move(move * Time.deltaTime);

        // A footstep every stride while walking on the ground.
        if (body.isGrounded && input.sqrMagnitude > 0.01f)
        {
            stepDistance += speed * input.magnitude * Time.deltaTime;
            float stride = Running() ? 2.4f : 1.9f;
            if (stepDistance > stride)
            {
                stepDistance = 0f;
                stepVariant = (stepVariant + 1) % 3;
                Sound.Play("footstep" + stepVariant, 0.35f, 0.1f);
            }
        }
    }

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
            Vector3 centre = shape.bounds.center;
            Vector3 toCentre = centre - eye;
            if (toCentre.magnitude > ReachDistance + 0.5f) continue;
            float angle = Vector3.Angle(look, toCentre);
            if (angle >= bestAngle) continue;
            // Only if nothing solid stands in between.
            if (Physics.Raycast(eye, toCentre.normalized, out RaycastHit blocker, toCentre.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && blocker.collider.GetComponentInParent<Interactable>() != candidate) continue;
            bestAngle = angle;
            Target = candidate;
        }
    }

    void Attack(GameState state)
    {
        if (attackCooldown > 0f) return;
        bool armed = state.Has("bronze khopesh");
        attackCooldown = armed ? 0.55f : 0.5f;
        swingTimer = 0.3f;

        // Anything with a Mummy component in front of the player is struck.
        Vector3 strikePoint = view.transform.position + view.transform.forward * 1.3f + Vector3.down * 0.3f;
        bool hitSomething = false;
        foreach (Collider other in Physics.OverlapSphere(strikePoint, 1f, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy mummy = other.GetComponentInParent<Mummy>();
            if (mummy == null || mummy.IsDead) continue;
            mummy.TakeHit(armed ? SwordDamage : FistDamage, transform.position);
            hitSomething = true;
        }
        Sound.Play("sword_swing", armed ? 0.6f : 0.35f, 0.15f);
        if (hitSomething) Sound.Play(armed ? "sword_hit" : "punch_hit", 0.9f, 0.1f);
        GameController.Instance.OnPlayerAttack(hitSomething, armed);
    }

    // Shows the lamp and sword in hand, and animates the sword swing.
    void UpdateHands(GameState state)
    {
        bool hasLamp = state.Has("lamp");
        lampModel.SetActive(hasLamp);
        lamp.enabled = hasLamp && state.lampOn;
        swordModel.SetActive(state.Has("bronze khopesh"));

        attackCooldown -= Time.deltaTime;
        swingTimer -= Time.deltaTime;
        float swing = swingTimer > 0f ? Mathf.Sin((0.3f - swingTimer) / 0.3f * Mathf.PI) : 0f;
        swordPivot.localEulerAngles = new Vector3(swing * 70f, -swing * 40f, -swing * 30f);
    }
}
