// Mummy.cs
// A wrapped guardian that rests beside its sarcophagus until the player
// comes near, then shambles toward them and strikes at close range.
// The player defeats it with the khopesh (or, poorly, with bare hands).

using UnityEngine;

public class Mummy : MonoBehaviour
{
    enum State { Dormant, Chasing, Dead }

    public string roomId;
    public float health = 90f;

    const float WakeDistance = 9f;      // Notices the player inside this range (with line of sight).
    const float GiveUpDistance = 24f;   // Stops chasing beyond this range.
    const float WalkSpeed = 1.7f;       // A slow shamble; the player walks at 4.5.
    const float AttackRange = 1.8f;
    const float AttackDamage = 12f;
    const float AttackDelay = 1.4f;     // Seconds between blows.

    State state = State.Dormant;
    CharacterController body;
    Transform model, legLeft, legRight, armLeft, armRight;
    float attackTimer = 0.8f;
    float lungeTimer;
    float hurtTimer;
    float deathTimer;
    float walkCycle;
    Vector3 knockback;

    // Builds a Mummy from simple shapes and places it in the level.
    public static Mummy Spawn(Vector3 position, Transform parent, string roomId)
    {
        GameObject root = Shapes.Root("Mummy", parent, position);
        CharacterController controller = root.AddComponent<CharacterController>();
        controller.height = 1.9f;
        controller.radius = 0.35f;
        controller.center = new Vector3(0, 0.95f, 0);

        Material wraps = Art.Bandage();
        Transform model = Shapes.Root("Model", root.transform, Vector3.zero).transform;
        Transform legLeft = Shapes.Root("Leg L", model, new Vector3(-0.14f, 0.95f, 0)).transform;
        Transform legRight = Shapes.Root("Leg R", model, new Vector3(0.14f, 0.95f, 0)).transform;
        Shapes.Part(PrimitiveType.Capsule, "Shin", legLeft, new Vector3(0, -0.47f, 0), new Vector3(0.2f, 0.48f, 0.2f), wraps);
        Shapes.Part(PrimitiveType.Capsule, "Shin", legRight, new Vector3(0, -0.47f, 0), new Vector3(0.2f, 0.48f, 0.2f), wraps);
        Shapes.Part(PrimitiveType.Capsule, "Torso", model, new Vector3(0, 1.3f, 0), new Vector3(0.55f, 0.42f, 0.36f), wraps);
        Shapes.Part(PrimitiveType.Sphere, "Head", model, new Vector3(0, 1.86f, 0.02f), new Vector3(0.32f, 0.36f, 0.32f), wraps);
        Transform armLeft = Shapes.Root("Arm L", model, new Vector3(-0.33f, 1.55f, 0)).transform;
        Transform armRight = Shapes.Root("Arm R", model, new Vector3(0.33f, 1.55f, 0)).transform;
        // Arms reach forward, the classic Mummy pose.
        Shapes.Part(PrimitiveType.Capsule, "Arm", armLeft, new Vector3(0, 0, 0.32f), new Vector3(0.14f, 0.34f, 0.14f), wraps, false, new Vector3(90, 0, 0));
        Shapes.Part(PrimitiveType.Capsule, "Arm", armRight, new Vector3(0, 0, 0.32f), new Vector3(0.14f, 0.34f, 0.14f), wraps, false, new Vector3(90, 0, 0));
        Material eyes = Art.Glow(new Color(0.4f, 1f, 0.5f), 6f);
        Shapes.Part(PrimitiveType.Sphere, "Eye L", model, new Vector3(-0.07f, 1.9f, 0.16f), new Vector3(0.06f, 0.04f, 0.03f), eyes);
        Shapes.Part(PrimitiveType.Sphere, "Eye R", model, new Vector3(0.07f, 1.9f, 0.16f), new Vector3(0.06f, 0.04f, 0.03f), eyes);

        Mummy mummy = root.AddComponent<Mummy>();
        mummy.roomId = roomId;
        mummy.body = controller;
        mummy.model = model;
        mummy.legLeft = legLeft;
        mummy.legRight = legRight;
        mummy.armLeft = armLeft;
        mummy.armRight = armRight;
        // Start resting, slightly slumped.
        model.localEulerAngles = new Vector3(8, 0, 0);
        return mummy;
    }

    public bool IsDead => state == State.Dead;

    void Update()
    {
        if (state == State.Dead) { UpdateDeath(); return; }
        GameController game = GameController.Instance;
        if (game == null || game.Player == null || game.Paused) return;

        Vector3 toPlayer = game.Player.transform.position - transform.position;
        toPlayer.y = 0;
        float distance = toPlayer.magnitude;

        if (state == State.Dormant)
        {
            if (distance < WakeDistance && CanSee(game.Player.transform)) Wake();
            return;
        }

        if (distance > GiveUpDistance) { state = State.Dormant; return; }

        // Turn toward the player.
        if (distance > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), 4f * Time.deltaTime);

        // Walk until within reach.
        Vector3 move = knockback;
        bool walking = distance > AttackRange * 0.75f;
        if (walking) move += toPlayer.normalized * WalkSpeed;
        body.SimpleMove(move);
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, 12f * Time.deltaTime);
        Animate(walking);

        // Strike when close enough.
        attackTimer -= Time.deltaTime;
        if (distance < AttackRange && attackTimer <= 0f)
        {
            attackTimer = AttackDelay;
            lungeTimer = 0.35f;
            game.DamagePlayer(AttackDamage);
        }
    }

    void Wake()
    {
        if (state != State.Dormant) return;
        state = State.Chasing;
        model.localEulerAngles = Vector3.zero;
        GameController.Instance.OnMummyWakes(this);
    }

    bool CanSee(Transform target)
    {
        Vector3 eye = transform.position + Vector3.up * 1.8f;
        Vector3 aim = target.position + Vector3.up * 1.5f;
        if (Physics.Raycast(eye, aim - eye, out RaycastHit hit, WakeDistance + 2f, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponent<PlayerController>() != null;
        return false;
    }

    // Swinging legs, swaying body, and a forward lunge when striking.
    void Animate(bool walking)
    {
        if (walking) walkCycle += Time.deltaTime * 4f;
        float swing = walking ? Mathf.Sin(walkCycle) * 25f : 0f;
        legLeft.localEulerAngles = new Vector3(swing, 0, 0);
        legRight.localEulerAngles = new Vector3(-swing, 0, 0);
        float sway = Mathf.Sin(walkCycle * 0.5f) * 6f;

        lungeTimer -= Time.deltaTime;
        float lunge = lungeTimer > 0f ? Mathf.Sin(lungeTimer / 0.35f * Mathf.PI) * 40f : 0f;
        armLeft.localEulerAngles = new Vector3(-lunge + Mathf.Sin(walkCycle) * 5f, 0, 0);
        armRight.localEulerAngles = new Vector3(-lunge - Mathf.Sin(walkCycle) * 5f, 0, 0);

        hurtTimer -= Time.deltaTime;
        float jolt = hurtTimer > 0f ? -15f : 0f;
        model.localEulerAngles = new Vector3(jolt + lunge * 0.2f, 0, sway);
    }

    // Called by the player's attack.
    public void TakeHit(float damage, Vector3 attackerPosition)
    {
        if (state == State.Dead) return;
        health -= damage;
        hurtTimer = 0.2f;
        Vector3 away = transform.position - attackerPosition;
        away.y = 0;
        knockback = away.normalized * 5f;
        attackTimer = Mathf.Max(attackTimer, 0.6f); // A hit staggers it briefly.
        Wake();
        if (health <= 0f) Die();
    }

    void Die()
    {
        state = State.Dead;
        body.enabled = false;
        GameController.Instance.OnMummyDefeated(this);
    }

    // Topples backward, then sinks into the floor and disappears.
    void UpdateDeath()
    {
        deathTimer += Time.deltaTime;
        float fall = Mathf.Clamp01(deathTimer / 0.7f);
        model.localEulerAngles = new Vector3(-85f * fall * fall, 0, 0);
        if (deathTimer > 2f) model.localPosition += Vector3.down * 0.4f * Time.deltaTime;
        if (deathTimer > 5f) Destroy(gameObject);
    }
}
