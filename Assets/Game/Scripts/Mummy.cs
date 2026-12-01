// Mummy.cs
// Every enemy in the pyramid. One class handles four kinds:
//   Mummy     - the wrapped dead: slow, steady, strikes with both arms.
//   Guardian  - an armoured Mummy with a blade: tough, hits hard, slow wind-up.
//   Scarab    - small beetles that come in swarms: fast, weak, nip at you.
//   Skeleton  - bone warriors with sword and shield: quick and aggressive.
//               They are never placed in a room with Mummies.
//   Boss      - the Anubis-headed guardian of each level's gate: a slam that
//               hits everything around it, and calls scarabs when wounded.
//
// Each attack has a visible wind-up (arms rise, the beast rears) so the
// player can block, parry or dodge. A parried enemy is stunned for a moment.

using UnityEngine;

public enum EnemyKind { Mummy, Guardian, Scarab, Boss, Skeleton }

public class Mummy : MonoBehaviour
{
    enum State { Dormant, Chasing, WindUp, Stunned, Dead }

    class Stats
    {
        public float health, damage, speed, wake, range, windUp, rest, height, radius, scale;
        public string model;
    }

    static Stats StatsFor(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Guardian: return new Stats { health = 220, damage = 22, speed = 1.6f, wake = 11, range = 2.2f, windUp = 0.75f, rest = 1.6f, height = 2.1f, radius = 0.45f, scale = 1f, model = "enemy_guardian" };
            case EnemyKind.Skeleton: return new Stats { health = 70, damage = 14, speed = 2.7f, wake = 11, range = 1.9f, windUp = 0.45f, rest = 1.1f, height = 1.8f, radius = 0.35f, scale = 1f, model = "enemy_skeleton" };
            case EnemyKind.Scarab: return new Stats { health = 22, damage = 5, speed = 4.6f, wake = 9, range = 1.0f, windUp = 0.4f, rest = 0.8f, height = 0.4f, radius = 0.22f, scale = 1.2f, model = "enemy_scarab" };
            case EnemyKind.Boss: return new Stats { health = 650, damage = 30, speed = 2.3f, wake = 15, range = 2.8f, windUp = 0.85f, rest = 1.5f, height = 2.6f, radius = 0.6f, scale = 1f, model = "enemy_anubis" };
            default: return new Stats { health = 90, damage = 12, speed = 1.7f, wake = 9, range = 1.8f, windUp = 0.55f, rest = 1.3f, height = 1.9f, radius = 0.35f, scale = 1f, model = "mummy" };
        }
    }

    public EnemyKind kind;
    public string roomId;
    public float health, maxHealth;
    public float strength = 1f;     // Harder levels have stronger, faster enemies.

    Stats stats;
    State state = State.Dormant;
    CharacterController body;
    Transform model, legLeft, legRight, armLeft, armRight;
    float attackTimer = 0.8f;
    float windUpTimer, stunTimer, strikeTimer, hurtTimer, deathTimer, walkCycle;
    float groanTimer = 3f;
    float slamTimer = 6f;          // Boss only: time until the next ground slam.
    bool slamming, calledSwarm;
    Vector3 knockback;

    public bool IsDead => state == State.Dead;
    public bool IsHunting => state != State.Dormant && state != State.Dead;
    public bool IsBoss => kind == EnemyKind.Boss;
    public string DisplayName => kind == EnemyKind.Boss ? "Anubis, Guardian of the Stair" : kind == EnemyKind.Guardian ? "Tomb guardian" : kind == EnemyKind.Scarab ? "Scarab" : kind == EnemyKind.Skeleton ? "Skeleton warrior" : "Mummy";

    // Builds an enemy and places it in the level.
    public static Mummy Spawn(Vector3 position, Transform parent, string roomId, float strength = 1f, EnemyKind kind = EnemyKind.Mummy)
    {
        Stats stats = StatsFor(kind);
        GameObject root = Shapes.Root(kind.ToString(), parent, position);
        CharacterController controller = root.AddComponent<CharacterController>();
        controller.height = stats.height;
        controller.radius = stats.radius;
        controller.center = new Vector3(0, stats.height / 2f, 0);
        controller.stepOffset = Mathf.Min(0.3f, stats.height * 0.4f);

        Transform model, legLeft = null, legRight = null, armLeft = null, armRight = null;
        // Prefer the rigged, animated model (anim_*.fbx); fall back to the posed parts.
        GameObject blender = Models.Spawn(RiggedModel(kind), root.transform, Vector3.zero, stats.scale);
        CharacterAnimation acting = CharacterAnimation.Attach(blender);
        if (blender != null && acting == null) { Object.Destroy(blender); blender = null; }
        if (blender == null) blender = Models.Spawn(stats.model, root.transform, Vector3.zero, stats.scale);
        if (blender == null && kind != EnemyKind.Scarab) blender = Models.Spawn("mummy", root.transform, Vector3.zero, stats.height / 1.9f);
        if (acting != null) model = blender.transform;
        else if (blender != null)
        {
            model = blender.transform;
            legLeft = model.Find("LegL");
            legRight = model.Find("LegR");
            armLeft = model.Find("ArmL");
            armRight = model.Find("ArmR");
        }
        else model = Shapes.Part(PrimitiveType.Sphere, "Beetle", root.transform, new Vector3(0, 0.15f, 0), new Vector3(0.3f, 0.2f, 0.4f), Art.Named("obsidian")).transform;

        Mummy enemy = root.AddComponent<Mummy>();
        enemy.kind = kind;
        enemy.stats = stats;
        enemy.roomId = roomId;
        enemy.strength = strength;
        enemy.maxHealth = enemy.health = stats.health * strength;
        enemy.body = controller;
        enemy.model = model;
        enemy.legLeft = legLeft;
        enemy.legRight = legRight;
        enemy.armLeft = armLeft;
        enemy.armRight = armRight;
        enemy.acting = acting;
        if (acting != null) acting.Loop("idle");
        else if (kind == EnemyKind.Mummy) model.localEulerAngles = new Vector3(8, 0, 0); // Resting, slightly slumped.
        return enemy;
    }

    static string RiggedModel(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Guardian: return "anim_guardian";
            case EnemyKind.Boss: return "anim_anubis";
            case EnemyKind.Skeleton: return "anim_skeleton";
            case EnemyKind.Mummy: return "anim_mummy";
            default: return "";
        }
    }

    CharacterAnimation acting;     // Keyframed animation, when the rigged model is available.

    // Plays a one-off move on the rigged model.
    void Act(string move, bool hold = false)
    {
        if (acting == null) return;
        string clip = move == "attack" ? acting.First("attack", "attack_light") : move;
        if (clip != null) acting.Play(clip, 0.12f, 1f, hold);
    }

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
            if (distance < stats.wake && CanSee(game.Player.transform)) Wake();
            Animate(false, 0f);
            return;
        }
        if (distance > (IsBoss ? 30f : 26f)) { state = State.Dormant; return; }

        hurtTimer -= Time.deltaTime;
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, 14f * Time.deltaTime);

        if (state == State.Stunned)
        {
            stunTimer -= Time.deltaTime;
            body.SimpleMove(knockback);
            Animate(false, -0.6f);
            if (stunTimer <= 0f) state = State.Chasing;
            return;
        }

        if (state == State.WindUp)
        {
            // Rearing back before the blow: the moment to block, parry or dodge.
            windUpTimer -= Time.deltaTime;
            body.SimpleMove(knockback);
            FaceToward(toPlayer, 2f);
            float raise = 1f - Mathf.Clamp01(windUpTimer / (slamming ? 1.1f : stats.windUp));
            Animate(false, raise);
            if (windUpTimer <= 0f) Strike(game, distance);
            return;
        }

        // Chasing.
        FaceToward(toPlayer, kind == EnemyKind.Scarab ? 10f : 4f);
        Vector3 move = knockback;
        bool walking = distance > stats.range * 0.75f;
        if (walking) move += toPlayer.normalized * stats.speed * (1f + (strength - 1f) * 0.4f);
        if (kind == EnemyKind.Scarab) move += Spread();
        body.SimpleMove(move);
        strikeTimer -= Time.deltaTime;
        Animate(walking, strikeTimer > 0f ? Mathf.Clamp01(strikeTimer / 0.3f) : 0f);
        Voice();

        attackTimer -= Time.deltaTime;
        if (IsBoss)
        {
            slamTimer -= Time.deltaTime;
            if (!calledSwarm && health < maxHealth * 0.5f) CallSwarm();
            if (slamTimer <= 0f && distance < 7f)
            {
                slamTimer = Random.Range(6f, 9f);
                slamming = true;
                state = State.WindUp;
                windUpTimer = 1.1f;
                Act(acting != null && acting.Has("slam") ? "slam" : "attack");
                Sound.PlayAt("boss_roar", transform.position + Vector3.up * 2f, 1f, 0.05f);
                return;
            }
        }
        if (distance < stats.range && attackTimer <= 0f)
        {
            slamming = false;
            state = State.WindUp;
            windUpTimer = stats.windUp;
            Act("attack");
            if (kind == EnemyKind.Guardian) Sound.PlayAt("guardian_roar", transform.position + Vector3.up * 1.8f, 0.7f, 0.1f);
        }
    }

    // Scarabs edge away from each other so a swarm spreads out around the player.
    Vector3 Spread()
    {
        Vector3 push = Vector3.zero;
        foreach (Collider other in Physics.OverlapSphere(transform.position, 1.1f, ~0, QueryTriggerInteraction.Ignore))
        {
            Mummy beetle = other.GetComponent<Mummy>();
            if (beetle == null || beetle == this || beetle.kind != EnemyKind.Scarab) continue;
            Vector3 away = transform.position - beetle.transform.position;
            away.y = 0;
            if (away.sqrMagnitude > 0.0001f) push += away.normalized * (1.1f - away.magnitude) * 3f;
        }
        return push;
    }

    void FaceToward(Vector3 direction, float speed)
    {
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), speed * Time.deltaTime);
    }

    // The blow lands if the player is still close (and in front, unless it is a slam).
    void Strike(GameController game, float distance)
    {
        state = State.Chasing;
        attackTimer = stats.rest;
        strikeTimer = 0.3f;
        PlayerController player = game.Player;
        if (slamming)
        {
            slamming = false;
            game.Shake(0.5f);
            Sound.PlayAt("boss_hit", transform.position, 1f, 0.05f);
            if (distance < 4f) player.ReceiveHit(stats.damage * 1.3f * strength, transform.position, true, this);
            return;
        }
        // The blow only lands if the player is actually where it strikes: in front of
        // the enemy, inside its reach, at the moment of impact. Being near is not enough.
        Vector3 toPlayer = player.transform.position - transform.position;
        toPlayer.y = 0;
        Vector3 impact = transform.position + transform.forward * stats.range * 0.65f;
        Vector3 offset = player.transform.position - impact;
        offset.y = 0;
        if (kind == EnemyKind.Scarab) knockback = transform.forward * 4f;   // The scarab pounces.
        if (distance < stats.range && Vector3.Angle(transform.forward, toPlayer) < 45f && offset.magnitude < stats.range * 0.55f + 0.35f)
        {
            HitResult result = player.ReceiveHit(stats.damage * strength, transform.position, false, this);
            if (result == HitResult.Parried) Stun(1.4f);
        }
    }

    public void Stun(float seconds)
    {
        if (state == State.Dead) return;
        state = State.Stunned;
        stunTimer = seconds;
        Act(acting != null && acting.Has("stun") ? "stun" : "hit");
        Vector3 away = transform.position - GameController.Instance.Player.transform.position;
        away.y = 0;
        knockback = away.normalized * 3f;
    }

    void CallSwarm()
    {
        calledSwarm = true;
        Act("roar");
        Sound.PlayAt("boss_roar", transform.position + Vector3.up * 2f, 1f, 0.1f);
        GameController.Instance.Say("Anubis calls the scarabs of the deep!", true);
        for (int i = 0; i < 4; i++)
        {
            Vector3 offset = Quaternion.Euler(0, i * 90f, 0) * Vector3.forward * 2f;
            Mummy scarab = Spawn(transform.position + offset, transform.parent, roomId, strength, EnemyKind.Scarab);
            scarab.Wake();
        }
    }

    void Voice()
    {
        groanTimer -= Time.deltaTime;
        if (groanTimer > 0f) return;
        groanTimer = Random.Range(4f, 8f);
        Vector3 mouth = transform.position + Vector3.up * stats.height * 0.9f;
        switch (kind)
        {
            case EnemyKind.Scarab: Sound.PlayAt("scarab_skitter", mouth, 0.6f, 0.2f); groanTimer = Random.Range(1.5f, 3f); break;
            case EnemyKind.Guardian: Sound.PlayAt("guardian_roar", mouth, 0.7f, 0.1f); break;
            case EnemyKind.Boss: Sound.PlayAt("boss_roar", mouth, 0.8f, 0.1f); groanTimer = Random.Range(7f, 11f); break;
            case EnemyKind.Skeleton: Sound.PlayAt("skeleton_rattle", mouth, 0.8f, 0.15f); groanTimer = Random.Range(2.5f, 5f); break;
            default: Sound.PlayAt("mummy_groan" + Random.Range(1, 4), mouth, 0.9f, 0.08f); break;
        }
    }

    public void Wake()
    {
        if (state != State.Dormant) return;
        state = State.Chasing;
        if (acting != null) Act(acting.Has("rise") ? "rise" : "idle");
        else if (kind == EnemyKind.Mummy) model.localEulerAngles = Vector3.zero;
        Vector3 mouth = transform.position + Vector3.up * stats.height * 0.9f;
        Sound.PlayAt(kind == EnemyKind.Boss ? "boss_roar" : kind == EnemyKind.Scarab ? "scarab_skitter" : kind == EnemyKind.Guardian ? "guardian_roar" : kind == EnemyKind.Skeleton ? "skeleton_wake" : "mummy_wake", mouth, 1f, 0.1f);
        GameController.Instance.OnMummyWakes(this);
    }

    bool CanSee(Transform target)
    {
        Vector3 eye = transform.position + Vector3.up * Mathf.Max(0.3f, stats.height * 0.9f);
        Vector3 aim = target.position + Vector3.up * 1.5f;
        if (Physics.Raycast(eye, aim - eye, out RaycastHit hit, stats.wake + 2f, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.GetComponent<PlayerController>() != null;
        return false;
    }

    // Legs swing while walking; arms rise during a wind-up (raise 0..1) and drop on the strike.
    void Animate(bool walking, float raise)
    {
        if (acting != null)
        {
            if (state == State.Dormant || !walking) acting.Loop("idle");
            else
            {
                // Speed the walk cycle up to match how fast this enemy actually moves
                // (the clips are authored for a slow pace), within sensible limits.
                float clipPace = kind == EnemyKind.Boss ? 0.74f : kind == EnemyKind.Guardian ? 0.62f : kind == EnemyKind.Mummy ? 0.38f : 1.2f;
                float pace = stats.speed * (1f + (strength - 1f) * 0.4f);
                acting.Loop("walk", 0.25f, Mathf.Clamp(pace / clipPace, 0.8f, 2.2f));
            }
            return;
        }
        if (kind == EnemyKind.Scarab)
        {
            walkCycle += Time.deltaTime * (walking ? 30f : 2f);
            model.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(walkCycle)) * 0.03f, 0);
            model.localEulerAngles = new Vector3(-raise * 25f, 0, Mathf.Sin(walkCycle * 0.5f) * 4f);
            return;
        }
        if (walking) walkCycle += Time.deltaTime * 4f;
        float swing = walking ? Mathf.Sin(walkCycle) * 25f : 0f;
        if (legLeft != null) legLeft.localEulerAngles = new Vector3(swing, 0, 0);
        if (legRight != null) legRight.localEulerAngles = new Vector3(-swing, 0, 0);
        float lift = raise >= 0f ? raise * 70f : 0f;
        if (armLeft != null) armLeft.localEulerAngles = new Vector3(-lift + Mathf.Sin(walkCycle) * 5f, 0, 0);
        if (armRight != null) armRight.localEulerAngles = new Vector3(-lift - Mathf.Sin(walkCycle) * 5f, 0, 0);
        float jolt = hurtTimer > 0f ? -15f : 0f;
        float stagger = raise < 0f ? -20f : 0f;
        float sway = Mathf.Sin(walkCycle * 0.5f) * 6f;
        model.localEulerAngles = new Vector3(jolt + stagger - lift * 0.1f, 0, sway);
    }

    // Called when the player's weapon, arrow or fire hits. "heavy" blows stagger.
    public void TakeHit(float damage, Vector3 attackerPosition, bool heavy)
    {
        if (state == State.Dead) return;
        health -= damage;
        hurtTimer = 0.2f;
        if (state != State.WindUp && health > 0f) Act("hit");
        Vector3 away = transform.position - attackerPosition;
        away.y = 0;
        float push = kind == EnemyKind.Boss ? 1.5f : kind == EnemyKind.Guardian ? 3f : 6f;
        knockback = away.normalized * (heavy ? push * 1.6f : push);
        if (heavy && kind != EnemyKind.Boss && state == State.WindUp) Stun(0.9f); // A heavy blow breaks the wind-up.
        attackTimer = Mathf.Max(attackTimer, 0.5f);
        if (state == State.Dormant) Wake();
        if (health <= 0f) Die();
    }

    void Die()
    {
        state = State.Dead;
        body.enabled = false;
        Act("death", true);
        Vector3 mouth = transform.position + Vector3.up * stats.height * 0.6f;
        Sound.PlayAt(kind == EnemyKind.Scarab ? "scarab_die" : kind == EnemyKind.Boss ? "boss_roar" : kind == EnemyKind.Skeleton ? "skeleton_die" : "mummy_death", mouth, 1f, 0.05f);
        GameController.Instance.OnMummyDefeated(this);
    }

    // Topples backward (scarabs flip over), then sinks into the floor and disappears.
    void UpdateDeath()
    {
        deathTimer += Time.deltaTime;
        if (acting != null)
        {
            // The death animation does the falling; afterwards the body sinks away.
            if (deathTimer > 3f) model.localPosition += Vector3.down * 0.4f * Time.deltaTime;
            if (deathTimer > 6f) Destroy(gameObject);
            return;
        }
        float fall = Mathf.Clamp01(deathTimer / 0.7f);
        model.localEulerAngles = kind == EnemyKind.Scarab ? new Vector3(0, 0, 180f * fall) : new Vector3(-85f * fall * fall, 0, 0);
        if (deathTimer > 2f) model.localPosition += Vector3.down * 0.4f * Time.deltaTime;
        if (deathTimer > 5f) Destroy(gameObject);
    }
}
