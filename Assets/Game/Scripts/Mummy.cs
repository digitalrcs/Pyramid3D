// Mummy.cs
// Every enemy in the pyramid. One class handles four kinds:
//   Mummy     - the wrapped dead: slow, steady, strikes with both arms.
//   Guardian  - an armoured Mummy with a blade: tough, hits hard, slow wind-up.
//   Scarab    - small beetles that come in swarms: fast, weak, nip at you.
//   Skeleton  - bone warriors with sword and shield: quick and aggressive.
//               They are never placed in a room with Mummies.
//   Boss      - the Anubis-headed guardian of each level's gate: a slam that
//               hits everything around it, and calls scarabs when wounded.
// New in version 1.7, one more on each level from Level 2:
//   Cobra     - rears and lunges, and spits venom from a distance (Level 2 on).
//   Bat       - flies above head height and swoops down to bite (Level 3 on).
//   Scorpion  - armoured, with snapping claws and a stinging tail (Level 4 on).
//   Wraith    - a spectral Mummy that vanishes and reappears beside you (Level 5 on).
//   Priest    - a burning skeleton priest who hurls fireballs (Level 6).
//
// Only a few enemies attack at once (see Difficulty.MaxAttackers); the rest
// circle at a distance and wait their turn. Wounds stay: an enemy you hurt is
// still hurt when you come back, and looks it.
//
// Each attack has a visible wind-up (arms rise, the beast rears) so the
// player can block, parry or dodge. A parried enemy is stunned for a moment.

using UnityEngine;

public enum EnemyKind { Mummy, Guardian, Scarab, Boss, Skeleton, Cobra, Bat, Scorpion, Wraith, Priest, RubberDuck, HotDog, Eel, Mikhail }

public partial class Mummy : MonoBehaviour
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
            case EnemyKind.Mikhail: return new Stats { health = 145, damage = 11, speed = 1.69f, wake = 14f,
                range = 1.63f, windUp = Mikhail.ReachTime, rest = Mikhail.Recovery, height = 2.01f, radius = .365f, scale = 1 };
            case EnemyKind.Eel: return new Stats { health = 36, damage = 7, speed = 1.84f, range = 1.18f, windUp = .42f, rest = 3.1f, height = .44f, radius = .2f, scale = 1 };
            case EnemyKind.HotDog:
            case EnemyKind.RubberDuck: return new Stats { health = 55, damage = 6, speed = 3.3f, wake = 6, range = 1.65f, windUp = .48f, rest = 1.15f, height = kind == EnemyKind.HotDog ? 1.13f : 1.33f, radius = .51f, scale = 1f };
            case EnemyKind.Guardian: return new Stats { health = 220, damage = 22, speed = 1.6f, wake = 11, range = 2.2f, windUp = 0.75f, rest = 1.6f, height = 2.1f, radius = 0.45f, scale = 1f, model = "enemy_guardian" };
            case EnemyKind.Skeleton: return new Stats { health = 70, damage = 14, speed = 2.7f, wake = 11, range = 1.9f, windUp = 0.45f, rest = 1.1f, height = 1.8f, radius = 0.35f, scale = 1f, model = "enemy_skeleton" };
            case EnemyKind.Scarab: return new Stats { health = 22, damage = 2, speed = 4.6f, wake = 9, range = 1.0f, windUp = 0.4f, rest = 0.8f, height = 0.4f, radius = 0.22f, scale = 1.2f, model = "enemy_scarab" };
            case EnemyKind.Cobra: return new Stats { health = 60, damage = 10, speed = 3.0f, wake = 10, range = 2.1f, windUp = 0.5f, rest = 1.2f, height = 1.0f, radius = 0.4f, scale = 1f, model = "enemy_cobra" };
            case EnemyKind.Bat: return new Stats { health = 30, damage = 7, speed = 4.6f, wake = 12, range = 1.5f, windUp = 0.4f, rest = 1.0f, height = 0.6f, radius = 0.35f, scale = 1f, model = "enemy_bat" };
            case EnemyKind.Scorpion: return new Stats { health = 180, damage = 18, speed = 2.3f, wake = 10, range = 2.4f, windUp = 0.7f, rest = 1.5f, height = 0.9f, radius = 0.6f, scale = 1.3f, model = "enemy_scorpion" };
            case EnemyKind.Wraith: return new Stats { health = 110, damage = 15, speed = 2.4f, wake = 12, range = 1.9f, windUp = 0.6f, rest = 1.4f, height = 1.9f, radius = 0.35f, scale = 1f, model = "mummy" };
            case EnemyKind.Priest: return new Stats { health = 90, damage = 12, speed = 2.2f, wake = 13, range = 1.9f, windUp = 0.55f, rest = 1.3f, height = 1.8f, radius = 0.35f, scale = 1f, model = "enemy_skeleton" };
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
    ToyMotion toy;
    internal RiverEel Eel { get; private set; }
    internal void EnterPool(Bounds pool, Transform frame, bool pale)
    {
        Eel = new RiverEel(this, model, pool, frame, pale);
        attackTimer = pale ? 3.4f : 1.25f;
    }

    internal void EmergeFromStone(Vector3 point) => toy.EmergeFrom(point);
    float attackTimer = 0.8f;
    float windUpTimer, stunTimer, strikeTimer, hurtTimer, deathTimer, walkCycle;
    float groanTimer = 3f;
    float slamTimer = 6f;          // Boss only: time until the next ground slam.
    bool slamming, calledSwarm;
    Vector3 knockback;

    public static readonly System.Collections.Generic.List<Mummy> All = new System.Collections.Generic.List<Mummy>();
    public bool Flying => kind == EnemyKind.Bat;
    public float Height => stats.height;
    public static bool Frozen;
    float rangedTimer = 3f;        // Cobras spit and priests throw fire every few seconds.
    float phaseTimer = 7f;         // Wraiths vanish and reappear.
    float hiddenTimer;
    float floorY;                  // Bats fly at a fixed height above this.
    int circleSide = 1;
    Renderer[] skin;               // For showing wounds.
    Color[][] skinColours;
    float shownWear = -1f;

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public bool IsDead => state == State.Dead || Burrowing;
    internal bool Roaming { get; private set; }
    ExtraEncounters patrol;

    internal void AssignPatrol(ExtraEncounters sentry)
    {
        patrol = sentry;
        // Generated stair risers reach 34 cm. Keep the normal movement and
        // collision controller, including while pursuing an explorer.
        if (!Flying) body.stepOffset = .36f;
    }
    internal bool Burrowing { get; private set; }
    ScarabRoaming grounds;
    internal Vector3[] approach;
    int footprint;
    float roamingAge;
    float emerging;
    Vector3 shellScale;

    void LeaveDrain()
    {
        const float duration = .37f;
        emerging = Mathf.Min(duration, emerging + Time.deltaTime);
        float t = emerging / duration;
        Animate(true, 0);
        model.localPosition += Vector3.back * (.89f * (1 - t));
        model.localScale = shellScale * Mathf.Lerp(.61f, 1, Mathf.SmoothStep(0, 1, t));
        if (emerging >= duration) emerging = 0;
    }

    // ----- Version 2.13: Anubis waits sealed in his hall -----
    // A sealed enemy is not drawn, cannot be hit and does nothing. GameController.CheckAnubis
    // calls Emerge when every relic rests on the altar, the riddle is in the journal (level 6:
    // the final word is spoken) and an explorer stands in the hall. He forms in a vortex of
    // red and black smoke. In co-op the host decides; the joining PC sees the
    // enemy's state change and calls Emerge too (ApplyNetState).
    public bool Sealed;
    float riseTimer;
    bool revealed;
    const float RiseTime = 2.2f;
    bool departing;

    Vector3 dais;
    Quaternion waitingRotation;
    AnubisReturn procession;
    float lastReturnSample;

    internal void ReturnToDais()
    {
        if (!IsBoss || Sealed || IsDead) return;
        global::Voice.EndAnubis();
        state = State.Dormant;
        body.enabled = false;
        transform.SetPositionAndRotation(dais,waitingRotation);
        health = maxHealth;
        ShowWear();
        riseTimer = windUpTimer = stunTimer = strikeTimer = hurtTimer = peaceTimer = 0;
        sidestepTimer = stuckTime = sightTimer = 0;
        attackTimer = .8f;
        slamTimer = 6;
        groanTimer = 3;
        slamming = lastWalking = false;
        hunted = null;
        knockback = Vector3.zero;
        // Already summoned scarabs remain. Repeated retries cannot spawn
        // another group on top of them.
        Seal();
    }

    public void Seal()
    {
        dais = transform.position;
        waitingRotation = transform.rotation;
        procession = new AnubisReturn(transform, acting, body, stats.scale);
        Sealed = true;
        foreach (Renderer part in GetComponentsInChildren<Renderer>(true)) part.enabled = false;
        if (body != null) body.enabled = false;
    }

    public void Emerge()
    {
        if (!Sealed) return;
        Sealed = false;
        // Keep his real position fixed at the dais, including on the network.
        // Conceal the mesh until the smoke closes, then part the front bank.
        riseTimer = RiseTime;
        revealed = !AnubisStorm.Begin(transform.parent, transform.position, stats.height, RiseTime);
        if (revealed) ShowAnubis();
        if (GameController.Instance != null) GameController.Instance.OnAnubisEmerges(this);
        Wake();
    }

    void ShowAnubis()
    {
        foreach (Renderer part in skin) if (part) part.enabled = true;
        revealed = true;
    }

    void UpdateRise()
    {
        riseTimer -= Time.deltaTime;
        if (!revealed && riseTimer <= RiseTime * .51f) ShowAnubis();
        Animate(false, 0f);
        if (riseTimer <= 0f && body != null && !(Coop.IsClient && Coop.Active)) body.enabled = true;
    }

    // ----- Version 2.14: Peaceful expeditions (chosen, or locked by parental controls) -----
    // No enemy stays in the pyramid (a key-carrying guardian leaves its key behind), and
    // Anubis, once revealed, salutes the explorers and returns to the afterlife.
    static bool IsPeaceful => GameController.Instance != null && GameController.Instance.State != null && GameController.Instance.State.peaceful;
    float peaceTimer;

    void UpdatePeaceful()
    {
        GameController game = GameController.Instance;
        if (!IsBoss)
        {
            if (carriesKey && !(Coop.IsClient && Coop.Active)) game.Drop("bronze key", transform.position + Vector3.up * 0.2f);
            carriesKey = false;
            Destroy(gameObject);
            return;
        }
        peaceTimer += Time.deltaTime;
        Animate(false, 0f);
        Transform me = game.Player != null ? game.Player.transform : null;
        if (me != null && peaceTimer < 3f)
        {
            Vector3 look = me.position - transform.position; look.y = 0f;
            if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), Time.deltaTime * 2f);
        }
        if (peaceTimer > 3f) StartCoroutine(Depart(true));
    }

    // Combat is already over. The door, drops and save state must never
    // depend on how long it takes to walk back to the medallion.
    System.Collections.IEnumerator Depart(bool peaceful)
    {
        departing = true;
        if (body) body.enabled = false;
        lastWalking = false;
        if (!peaceful && procession != null)
        {
            procession.Begin();
            // In a dead guardian's snapshots the walking bit stays set
            // through the final turn. The host chooses the route for both.
            lastWalking = true;
            lastReturnSample = Time.time;
            // If the final snapshots go missing, finish on our own trail
            // instead of keeping a defeated guardian in the hall forever.
            while (Coop.IsClient && Coop.Active && netWalking && Time.time - lastReturnSample < 1.5f)
            {
                procession.Follow(netPosition, netYaw);
                procession.Record();
                yield return null;
            }
            yield return procession.Walk();
            lastWalking = false;
        }
        if (acting) acting.Play("depart", .2f, 1f, true);
        float veil = AnubisStorm.Depart(transform.parent, procession != null ? dais : transform.position, stats.height);
        yield return new WaitForSeconds(veil);
        if (peaceful)
        {
            SaveGame.NoteDefeated(netId);
            GameController.Instance.OnAnubisYields(this);
        }
        // Only the freestanding storm remains for its last curl of smoke.
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // ----- Co-op (see Coop.cs) -----
    public bool carriesKey;                         // Version 2.4: the guard post's guardian drops the bronze key.
    public int netId;                               // The same number on both PCs (0: only on this PC).
    public static int NextNet;
    Transform hunted;                               // The explorer this enemy is after.
    Vector3 netPosition; float netYaw, netPitch; bool netWalking, hasNet;
    const int WaitingOnDais = -1;
    public int NetState => Sealed ? WaitingOnDais : (int)state;
    public bool NetWalking => lastWalking;
    internal bool Cleansed { get; private set; }
    bool lastWalking;

    public static Mummy FindNet(int id)
    {
        foreach (Mummy enemy in All) if (enemy.netId == id) return enemy;
        return null;
    }

    // The host's view of this enemy, applied on the joining PC.
    public void ApplyNetState(Vector3 position, float yaw, float hp, int netState, bool walking, bool cleansed = false, float pitch = 0)
    {
        if (departing)
        {
            if (lastWalking && netState == (int)State.Dead)
            {
                netPosition = position;
                netYaw = yaw;
                netWalking = walking;
                lastReturnSample = Time.time;
            }
            return;
        }
        if (netState == WaitingOnDais)
        {
            if (IsBoss && !Sealed && !IsDead)
            {
                ReturnToDais();
                GameController.Instance.View.arena?.Open();
            }
            return;
        }
        netPosition = position; netYaw = yaw; netPitch = Eel == null ? 0 : pitch; netWalking = walking; hasNet = true;
        health = hp;
        ShowWear();
        State wanted = (State)netState;
        if (Sealed && wanted != State.Dormant && wanted != State.Dead) Emerge();       // The host's Anubis has risen.
        if (wanted == State.Dead && state != State.Dead)
        {
            // Use the host's final position, not the last interpolated pose.
            if (IsBoss) transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            Cleansed = cleansed && kind == EnemyKind.Scarab;
            Die();
            return;
        }
        if (state == State.Dead) return;
        if (wanted != State.Dormant && state == State.Dormant) Wake();
        if (wanted == State.WindUp && state != State.WindUp) Act("attack");
        state = wanted;
    }

    // On the joining PC: follow the host's positions smoothly and animate.
    void Puppet()
    {
        Eel?.BindSwimmer();
        if (!hasNet) { if (Eel == null) Animate(false, 0f); return; }
        // Imported models have no colliders. Keep the capsule available for the
        // guest's hit tests while the host alone advances the enemy AI.
        if (body && !body.enabled) body.enabled = true;
        transform.position = Vector3.Lerp(transform.position, netPosition, Mathf.Clamp01(Time.deltaTime * 10f));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(netPitch, netYaw, 0), Mathf.Clamp01(Time.deltaTime * 10f));
        procession?.Record();
        hurtTimer -= Time.deltaTime;
        if (Eel != null) { Eel.Pose(state == State.WindUp); return; }
        Animate(netWalking, state == State.WindUp ? 0.8f : state == State.Stunned ? -0.6f : 0f);
    }
    public bool IsHunting => state != State.Dormant && !IsDead;
    public bool IsBoss => kind == EnemyKind.Boss;
    public string DisplayName => IsJudge?"Stone Judge":NameOf(kind);

    public static string NameOf(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.RubberDuck: return "The Quackaraoh";
            case EnemyKind.HotDog: return "The Royal Frank";
            case EnemyKind.Boss: return "Anubis, Guardian of the Stair";
            case EnemyKind.Guardian: return "Tomb guardian";
            case EnemyKind.Scarab: return "Scarab";
            case EnemyKind.Skeleton: return "Skeleton warrior";
            case EnemyKind.Cobra: return "Cobra";
            case EnemyKind.Eel: return "Nile eel";
            case EnemyKind.Mikhail: return "Mikhail, the Drunken Pharaoh";
            case EnemyKind.Bat: return "Tomb bat";
            case EnemyKind.Scorpion: return "Giant scorpion";
            case EnemyKind.Wraith: return "Sand wraith";
            case EnemyKind.Priest: return "Fire priest";
            default: return "Mummy";
        }
    }

    // Builds an enemy and places it in the level.
    public static Mummy Spawn(Vector3 position, Transform parent, string roomId, float strength = 1f, EnemyKind kind = EnemyKind.Mummy, bool roaming = false, int replicatedId = 0, Transform throne = null)
    {
        // Fixed nests reserve their existing save/network IDs during construction.
        // Restore removes them before a rendered frame. Runtime swarms never spawn.
        if (kind == EnemyKind.Scarab && !NetIds.Building && GameController.Instance?.View?.natron?.Repels(position) == true)
            return null;
        Stats stats = StatsFor(kind);
        bool judge = throne != null;
        if(judge)
        {
            stats.scale=1.54f;stats.radius=.57f;stats.height=3.45f;
            stats.speed=1.18f;stats.range=2.62f;stats.windUp=1.14f;
        }
        if (kind == EnemyKind.Boss)
        {
            float scale = GameController.Instance.Level.number == 6 ? 2.5f : 2f;
            stats.scale *= scale;
            stats.height *= scale;
            stats.radius = Mathf.Min(1.28f, stats.radius * scale);
            stats.wake = 48f;
            stats.range = 3.65f;
        }
        roaming &= kind == EnemyKind.Scarab;
        if (roaming)
        {
            // Strays are a nuisance. The placed nests and Anubis's guards keep their stats.
            stats.damage = .8f;
            stats.health = 10f;
            stats.rest = 2f;
            stats.speed = 5.6f;  // Faster than a walk but easy to outrun.
            stats.wake = 10f;
        }
        GameObject root = Shapes.Root(kind.ToString(), parent, position);
        // The swimming rig supplies its own query capsules. An upright
        // walking controller would turn off-axis when the skull dives.
        CharacterController controller = null;
        if (kind != EnemyKind.Eel)
        {
            controller = root.AddComponent<CharacterController>();
            controller.height = stats.height;
            controller.radius = stats.radius;
            controller.center = new Vector3(0, kind == EnemyKind.Bat ? 1.7f : stats.height / 2f, 0);
            controller.stepOffset = roaming ? .35f : Mathf.Min(0.3f, stats.height * 0.45f);
        }

        Transform model, legLeft = null, legRight = null, armLeft = null, armRight = null;
        // Prefer the rigged, animated model (anim_*.fbx); fall back to the posed parts.
        bool playful = kind is EnemyKind.RubberDuck or EnemyKind.HotDog;
        GameObject blender = kind switch
        {
            EnemyKind.RubberDuck => RubberDuckArt.Build(root.transform).gameObject,
            EnemyKind.Mikhail => Shapes.Root("Mikhail", root.transform, Vector3.zero),
            EnemyKind.Eel => Shapes.Root("Nile eel", root.transform, Vector3.zero),
            EnemyKind.HotDog => HotDogArt.Build(root.transform).gameObject,
            _ => Models.Spawn(judge ? "anim_judge" : RiggedModel(kind), root.transform, Vector3.zero, stats.scale, 0f)
        };
        bool procedural = playful || kind is EnemyKind.Eel or EnemyKind.Mikhail;
        CharacterAnimation acting = procedural ? null : CharacterAnimation.Attach(blender);
        if (!procedural && blender != null && acting == null) { Object.Destroy(blender); blender = null; }
        // Version 2.8: the sand wraith (a ghostly green mummy) and the fire priest (a scorched
        // red skeleton) keep every texture and detail of the face, only tinted; they used to be
        // painted over in one flat colour.
        if (blender != null && (kind == EnemyKind.Wraith || kind == EnemyKind.Priest))
        {
            Color tint = kind == EnemyKind.Wraith ? new Color(0.5f, 0.95f, 0.85f) : new Color(1f, 0.42f, 0.26f);
            foreach (Renderer part in blender.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = part.sharedMaterials;
                for (int m = 0; m < materials.Length; m++) materials[m] = Art.Tinted(materials[m], tint, kind.ToString());
                part.sharedMaterials = materials;
            }
        }
        // Alternate on the shared spawn sequence without consuming gameplay RNG.
        if (kind == EnemyKind.Scarab)
        {
            int variant = replicatedId != 0 ? replicatedId :
                NetIds.Building || roaming || (Coop.IsHost && Coop.Active) ? NextNet + 1 : All.Count;
            if ((variant & 1) == 0) stats.model = "enemy_scarab_jewel";
        }
        if (blender == null) blender = Models.Spawn(stats.model, root.transform, Vector3.zero, stats.scale);
        if (blender == null && kind != EnemyKind.Scarab && kind != EnemyKind.Bat && kind != EnemyKind.Cobra && kind != EnemyKind.Scorpion) blender = Models.Spawn("mummy", root.transform, Vector3.zero, stats.height / 1.9f);
        if (blender == null && kind == EnemyKind.Bat) blender = Shapes.Part(PrimitiveType.Sphere, "Bat", root.transform, Vector3.zero, new Vector3(0.5f, 0.3f, 0.4f), Art.Black());
        if (blender == null && (kind == EnemyKind.Cobra || kind == EnemyKind.Scorpion)) blender = Shapes.Part(PrimitiveType.Capsule, kind.ToString(), root.transform, new Vector3(0, 0.4f, 0), new Vector3(0.5f, 0.4f, 0.5f), Art.Named("obsidian"));
        if (kind == EnemyKind.Bat && blender != null) blender.transform.localPosition = new Vector3(0, 1.7f, 0);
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
        enemy.Roaming = roaming;
        if (roaming) enemy.grounds = parent.GetComponent<ScarabRoaming>();
        enemy.stats = stats;
        enemy.roomId = roomId;
        enemy.strength = strength;
        enemy.maxHealth = enemy.health = stats.health * strength * Difficulty.EnemyHealth;
        enemy.floorY = position.y;
        enemy.circleSide = Random.value < 0.5f ? -1 : 1;
        if(judge && acting && acting.Has("awaken"))
        {
            enemy.judgment = new JudgeMotion(throne, root.transform, acting);
            enemy.seated=true;
            WitnessHall.Finish(blender);
            enemy.JudgeHeight(2.66f);
        }
        if (kind == EnemyKind.Mikhail)
        {
            enemy.Festival = new Mikhail(root.transform,model);
            enemy.rangedTimer = .66f;
        }
        enemy.skin = root.GetComponentsInChildren<Renderer>();
        enemy.skinColours = new Color[enemy.skin.Length][];
        for (int r = 0; r < enemy.skin.Length; r++)
        {
            Material[] materials = enemy.skin[r].sharedMaterials;
            enemy.skinColours[r] = new Color[materials.Length];
            for (int m = 0; m < materials.Length; m++)
                enemy.skinColours[r][m] = materials[m] != null && materials[m].HasProperty("_BaseColor") ? materials[m].GetColor("_BaseColor") : Color.white;
        }
        enemy.body = controller;
        enemy.model = model;
        if (roaming && enemy.grounds && enemy.grounds.Mouth(position) is ScarabBurrow mouth)
        {
            root.transform.rotation = mouth.transform.rotation;
            enemy.shellScale = model.localScale;
            enemy.emerging = .0001f;
            model.localPosition = Vector3.back * .89f;
            model.localScale *= .61f;
            Sound.PlayAt("scarab_skitter", position + Vector3.up * .13f, .52f, .1f);
        }
        if (playful) enemy.toy = new ToyMotion(model, kind);
        enemy.legLeft = legLeft;
        enemy.legRight = legRight;
        enemy.armLeft = armLeft;
        enemy.armRight = armRight;
        enemy.acting = acting;
        if (acting && !judge && kind is EnemyKind.Mummy or EnemyKind.Guardian)
            enemy.clearance = new ArmClearance(acting, kind == EnemyKind.Guardian);
        enemy.hunted = GameController.Instance != null && GameController.Instance.Player != null ? GameController.Instance.Player.transform : null;
        if (NetIds.Building)
        {
            enemy.netId = ++NextNet;
            WorldKeys.Enemy(enemy.netId, kind);
        }
        else if ((enemy.Roaming && !Coop.IsClient) || (Coop.IsHost && Coop.Active))
        {
            enemy.netId = ++NextNet;      // Allocated after the fixed enemies, including before a late join.
            if (Coop.IsHost && Coop.Active) enemy.SendSpawn();
        }
        if (acting != null) acting.Loop(enemy.seated?"seated":"idle",enemy.seated?0:.25f);
        else if (kind == EnemyKind.Mummy) model.localEulerAngles = new Vector3(8, 0, 0); // Resting, slightly slumped.
        return enemy;
    }

    internal void SendSpawn()
    {
        Vector3 p = transform.position;
        Coop.Send("SPAWN", netId, (int)kind, p.x, p.y, p.z, strength, Roaming ? 1 : 0);
    }

    static string RiggedModel(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Guardian: return "anim_guardian";
            case EnemyKind.Wraith: return "anim_mummy";
            case EnemyKind.Priest: return "anim_skeleton";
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

    ArmClearance clearance;

    void LateUpdate()
    {
        if (clearance == null || IsDead || !model.gameObject.activeInHierarchy) return;
        var player = GameController.Instance?.Player;
        if (player && (player.transform.position - transform.position).sqrMagnitude < 24f * 24f)
            clearance.Pose();
    }

    void Update()
    {
        if (Burrowing)
        {
            model.localPosition += Vector3.down * Time.deltaTime;
            if (model.localPosition.y <= -.5f) Destroy(gameObject);
            return;
        }
        if (departing) return;
        if (state == State.Dead) { UpdateDeath(); return; }
        if (Sealed) return;
        if (riseTimer > 0f) { UpdateRise(); return; }
        if (IsPeaceful) { UpdatePeaceful(); return; }
        if (Frozen) return;      // Developer console "freeze": every enemy stands still (for close-up checks).
        GameController game = GameController.Instance;
        if (game == null || game.Player == null || (game.Paused && !Coop.Active)) return;
        if(seated && OnThrone())return;
        judgment?.RecordStep();
        if (emerging > 0)
        {
            // Sanctuary and natron apply during the first crawl, too.
            if (!(Coop.IsClient && Coop.Active) &&
                (!grounds || game.LevelFinished || grounds.OffLimits(transform.position) ||
                 grounds.OffLimits(Coop.TargetFor(transform.position).position))) Burrow();
            else LeaveDrain();
            return;
        }
        if (Coop.IsClient && Coop.Active && netId != 0) { Puppet(); return; }     // The host runs this enemy.
        if (toy != null && toy.Emerging) { toy.Animate(false, 0); return; }
        hunted = IsBoss && game.View.arena && game.View.arena.Shut
            ? game.View.arena.Opponent(game) : Coop.TargetFor(transform.position);
        if (!hunted) return;
        if (Eel != null) { Swim(game); return; }
        if (Tour!=null && Coop.Active && Coop.Partner && !Coop.Partner.Fallen &&
            Coop.Partner.gameObject.activeSelf && !Tour.MayHunt(hunted.position))
        {
            // An explorer across a wall in camp must not distract Mikhail
            // from a second explorer standing in his path.
            var other=hunted==game.Player.transform?Coop.Partner.transform:game.Player.transform;
            if (Tour.MayHunt(other.position)) hunted=other;
        }

        Vector3 toPlayer = hunted.position - transform.position;
        toPlayer.y = 0;
        float distance = toPlayer.magnitude;
        if (Festival != null && FestivalStep(distance,toPlayer)) return;
        if (Roaming && Roam(game, distance)) return;
        if (kind == EnemyKind.Scarab && game.View.natron.Repels(hunted.position))
        {
            // A wind-up started at the threshold cannot bite into the safe side.
            state = State.Dormant;
            knockback = Vector3.zero;
            Animate(false, 0);
            return;
        }

        if (patrol && (!patrol.Contains(hunted.position) || distance > 26f ||
            (state == State.Chasing && !SeesHunted())))
        {
            if (state != State.Dormant)
            {
                state = State.Dormant;
                patrol.ReturnToBeat();
                knockback = Vector3.zero;
                sidestepTimer = stuckTime = sightTimer = 0;
            }
            PatrolPassage();
            return;
        }
        if (state == State.Dormant)
        {
            if (distance < stats.wake && CanSee(hunted)) Wake();
            else if (patrol) { PatrolPassage(); return; }
            Animate(false, 0f);
            return;
        }
        if (distance > (IsBoss ? 55f : 26f)) { state = State.Dormant; return; }

        hurtTimer -= Time.deltaTime;
        knockback = Vector3.MoveTowards(knockback, Vector3.zero, 14f * Time.deltaTime);

        if (state == State.Stunned)
        {
            stunTimer -= Time.deltaTime;
            Walk(knockback);
            Animate(false, -0.6f);
            if (stunTimer <= 0f) state = State.Chasing;
            return;
        }

        if (state == State.WindUp)
        {
            // Rearing back before the blow: the moment to block, parry or dodge.
            windUpTimer -= Time.deltaTime;
            Walk(knockback);
            if (Festival != null && Festival.casting)
            {
                RaiseBottle();
                return;
            }
            FaceToward(toPlayer, 2f);
            float raise = 1f - Mathf.Clamp01(windUpTimer / (slamming ? 1.1f : stats.windUp));
            Animate(false, raise);
            if (windUpTimer <= 0f) Strike(game, distance);
            return;
        }

        // Wraiths fade away and step out of the air beside the player.
        if (kind == EnemyKind.Wraith && Phase(game)) return;

        // Chasing. Only a few enemies close in at once; the rest circle and wait.
        FaceToward(toPlayer, kind == EnemyKind.Scarab || kind == EnemyKind.Bat ? 10f : 4f);
        Vector3 move = knockback;
        float pace = stats.speed * (1f + (strength - 1f) * 0.4f);
        bool screened = ChecksCover && distance < stats.range && CoverBetween(false);
        if (IsBoss && (screened || !SeesHunted())) pace *= .6f;
        // At arm's length the guardian would normally stand and attack.
        // A carved wall between the two feet means he must circle instead.
        if (screened && sidestepTimer <= 0) sidestepTimer = .55f;
        if (sidestepTimer > 0f) { sidestepTimer -= Time.deltaTime; move += Vector3.Cross(Vector3.up, toPlayer.normalized) * circleSide * pace; }
        bool engaged = IsBoss || CanEngage(distance);
        bool clearShot = Festival != null && engaged && distance > stats.range && distance < 14f && SeesHunted();
        if (Festival != null && StartThrow(clearShot, distance)) return;
        bool keepAway = (kind == EnemyKind.Priest || clearShot) && distance < 6f && distance > stats.range;   // Priests prefer to throw.
        float wanted = clearShot && distance >= 6f ? 8.75f : engaged ? stats.range * 0.75f : 5.5f;
        bool walking = distance > wanted || keepAway;
        if (keepAway) move -= toPlayer.normalized * pace * 0.6f;
        else if (distance > wanted) move += toPlayer.normalized * pace;
        if (!engaged)
        {
            if (distance < wanted - 0.8f) move -= toPlayer.normalized * pace * 0.6f;
            move += Vector3.Cross(Vector3.up, toPlayer.normalized) * circleSide * pace * 0.35f;
            walking = true;
        }
        if (kind == EnemyKind.Scarab) move += Spread();
        lastWalking = walking;
        Walk(move);
        CheckStuck(move);
        strikeTimer -= Time.deltaTime;
        Animate(walking, strikeTimer > 0f ? Mathf.Clamp01(strikeTimer / 0.3f) : 0f);
        Voice();

        attackTimer -= Time.deltaTime;
        if (IsBoss)
        {
            slamTimer -= Time.deltaTime;
            if (!calledSwarm && health < maxHealth * 0.5f && !Coop.IsClient) CallSwarm();
            if (slamTimer <= 0f && distance < 7f && !CoverBetween(true))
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
        if (engaged && (kind == EnemyKind.Cobra || kind == EnemyKind.Priest))
        {
            rangedTimer -= Time.deltaTime;
            if (rangedTimer <= 0f && distance > 3.5f && distance < 14f && CanSee(hunted))
            {
                rangedTimer = kind == EnemyKind.Cobra ? Random.Range(3.5f, 5.5f) : Random.Range(2.5f, 4f);
                Shoot(game);
            }
        }
        if (!engaged) return;
        if (!screened && distance < stats.range && attackTimer <= 0f)
        {
            slamming = false;
            state = State.WindUp;
            windUpTimer = stats.windUp;
            Act("attack");
            if (kind == EnemyKind.Guardian) Sound.PlayAt("guardian_roar", transform.position + Vector3.up * 1.8f, 0.7f, 0.1f);
            if (kind == EnemyKind.Scorpion) Sound.PlayAt("scorpion_click", transform.position + Vector3.up, 0.9f, 0.1f);
            if (kind == EnemyKind.Bat) Sound.PlayAt("bat_screech", transform.position + Vector3.up * 1.7f, 0.8f, 0.15f);
        }
    }

    // Separate attack passes. The companion keeps circling during a bite.
    void Swim(GameController game)
    {
        // A partner watching from the bank must not draw aggro away from
        // the diver. When both swim the ordinary nearest-target rule applies.
        if (Coop.Active && Coop.Partner && Coop.Partner.gameObject.activeSelf &&
            !Coop.Partner.Fallen && !Eel.InPool(hunted))
        {
            var other = hunted == game.Player.transform ? Coop.Partner.transform : game.Player.transform;
            if (Eel.InPool(other)) hunted = other;
        }
        if (!Eel.Near(hunted)) return;
        float dt = Time.deltaTime;
        attackTimer -= dt;
        hurtTimer -= dt;
        if (state == State.Stunned)
        {
            Eel.Glide(dt, .47f);
            if ((stunTimer -= dt) <= 0f) { state = State.Chasing; attackTimer = 1.2f; }
            return;
        }
        Vector3 aim = hunted.position + Vector3.up * 1.15f;
        if (!Eel.InPool(hunted))
        {
            state = State.Dormant;
            Eel.Glide(dt, 1.1f);
            return;
        }
        if (state == State.Dormant) Wake();
        float distance = Vector3.Distance(Eel.Head, aim);
        if (state == State.WindUp)
        {
            windUpTimer -= dt;
            Eel.Lunge(dt, windUpTimer, aim);
            if (windUpTimer > 0) return;
            state = State.Chasing;
            attackTimer = stats.rest;
            Sound.PlayAt("wade1", Eel.Head, .28f, .11f);
            Vector3 delta = aim - Eel.Head;
            if (delta.magnitude > stats.range || Vector3.Dot(delta.normalized, Eel.Course) < -.06f) return;
            if (Coop.Partner && hunted == Coop.Partner.transform)
                Coop.Send("HURT", stats.damage * strength, transform.position.x, transform.position.y, transform.position.z, 0);
            else if (game.Player.ReceiveHit(stats.damage * strength, transform.position, false, this) == HitResult.Parried)
                Stun(1.4f);
            return;
        }
        if (attackTimer > 1.15f || !CanEngage(distance) ||
            (Eel.Mate && !Eel.Mate.IsDead && Eel.Mate.state == State.WindUp))
        {
            Eel.Glide(dt, stats.speed);
            return;
        }
        Eel.Pursue(dt, aim, stats.speed);
        if (attackTimer <= 0 && distance < 1.65f &&
            Vector3.Dot(Eel.Course, (aim-Eel.Head).normalized) > .4f)
        {
            state = State.WindUp;
            windUpTimer = stats.windUp;
        }
    }

    void PatrolPassage()
    {
        Vector3 stride = patrol.PatrolStep();
        lastWalking = stride.sqrMagnitude > .01f;
        if (lastWalking) FaceToward(stride, 8f);
        Walk(stride);
        Animate(lastWalking, 0f);
    }

    // The wanderer walks a short trail before switching to ordinary combat.
    bool Roam(GameController game, float distance)
    {
        if (game.Paused) return true;
        roamingAge += Time.deltaTime;
        if (roamingAge > 22f || distance > 22f || game.LevelFinished || !grounds ||
            grounds.OffLimits(hunted.position) || grounds.OffLimits(transform.position))
        {
            Burrow();
            return true;
        }
        if (state != State.Dormant || approach == null) return false;
        if (distance < stats.wake && CanSee(hunted)) { Wake(); return true; }
        while (footprint < approach.Length)
        {
            Vector3 toward = approach[footprint] - transform.position;
            toward.y = 0f;
            if (toward.sqrMagnitude < .32f) { footprint++; continue; }
            FaceToward(toward, 10f);
            lastWalking = true;
            Walk(toward.normalized * 4.5f);
            Animate(true, 0f);
            Voice();
            return true;
        }
        lastWalking = false;
        return false;
    }

    // Leaving a chase is not a kill. The guest mirrors the same retreat.
    internal void Burrow()
    {
        if (IsDead || !Roaming) return;
        Burrowing = true;
        body.enabled = false;
        if (Coop.IsHost && Coop.Active) Coop.Send("DEFEATED", netId);
    }

    // ----- Version 2.13: cover in the great halls -----
    float sightTimer, stuckTime, sidestepTimer;
    bool seesHunted = true;

    // True when nothing solid stands between this enemy and the explorer it hunts (checked a
    // few times a second).
    bool SeesHunted()
    {
        sightTimer -= Time.deltaTime;
        if (sightTimer > 0f) return seesHunted;
        sightTimer = 0.3f;
        Vector3 eye = transform.position + Vector3.up * stats.height * 0.85f;
        Vector3 aim = hunted.position + Vector3.up * 1.2f;
        seesHunted = !Physics.Raycast(eye, aim - eye, out RaycastHit hit, (aim - eye).magnitude, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.root == hunted.root;
        return seesHunted;
    }

    // An enemy walking into a column or wall barely moves: after a moment it steps sideways
    // (the way it circles) until it is round the obstacle.
    void CheckStuck(Vector3 move)
    {
        if (Flying || !body.enabled) return;
        Vector3 wanted = new Vector3(move.x, 0, move.z), moved = body.velocity;
        moved.y = 0;
        if (wanted.magnitude > 0.5f && moved.magnitude < wanted.magnitude * 0.25f) stuckTime += Time.deltaTime;
        else stuckTime = 0f;
        if (stuckTime > 0.4f) { stuckTime = 0f; sidestepTimer = 1.1f; if (Random.value < 0.3f) circleSide = -circleSide; }
    }

    // Moves on the ground with gravity, or (bats) flies at a steady height.
    void Walk(Vector3 move)
    {
        if (!body.enabled) return;
        if (patrol && !patrol.Contains(transform.position + move * Time.deltaTime)) move = Vector3.zero;
        if (Tour!=null && state!=State.Dormant && !Tour.MayHunt(transform.position+move*Time.deltaTime))
            move=Vector3.zero;
        if (kind == EnemyKind.Scarab)
        {
            var repellent = GameController.Instance.View.natron;
            // Keep the leading edge of the shell outside the fog, including
            // lunges and knockback. Slide back if collisions deflect the step.
            var before = transform.position;
            var step = move * Time.deltaTime;
            if (repellent.Repels(before + step) || repellent.Repels(before + step + move.normalized * body.radius))
                move = Vector3.zero;
            body.SimpleMove(move);
            if (repellent.Repels(transform.position)) body.Move(before - transform.position);
            return;
        }
        if (!Flying)
        {
            body.SimpleMove(move);
            procession?.Record();
            return;
        }
        move.y = (floorY - transform.position.y) * 4f;
        body.Move(move * Time.deltaTime);
    }

    // True when fewer than the allowed number of enemies are already closer to the player.
    bool CanEngage(float myDistance)
    {
        Vector3 player = hunted != null ? hunted.position : GameController.Instance.Player.transform.position;
        float closer = 0f;
        foreach (Mummy other in All)
        {
            if (other == this || other.IsDead || !other.IsHunting) continue;
            Vector3 offset = other.transform.position - player;
            offset.y = 0;
            if (offset.magnitude < myDistance) closer += other.kind == EnemyKind.Scarab ? 0.5f : 1f;
        }
        return closer < Difficulty.MaxAttackers;
    }

    // Cobra venom or a priest's fireball, aimed at the player.
    void Shoot(GameController game)
    {
        Vector3 from = transform.position + Vector3.up * (kind == EnemyKind.Cobra ? 0.9f : 1.5f) + transform.forward * 0.6f;
        Vector3 target = hunted.position + Vector3.up * 1.2f;
        Vector3 direction = (target - from).normalized;
        bool venom = kind == EnemyKind.Cobra;
        Projectile.Launch(venom ? Projectile.Kind.Venom : Projectile.Kind.Fireball, from, direction * (venom ? 14f : 11f), (venom ? 8f : 14f) * strength, false);
        Sound.PlayAt(venom ? "cobra_spit" : "fireball", from, 0.9f, 0.1f);
        Act("attack");
    }

    // Wraith only: every few seconds, vanish and reappear beside the player.
    bool Phase(GameController game)
    {
        if (hiddenTimer > 0f)
        {
            hiddenTimer -= Time.deltaTime;
            if (hiddenTimer > 0f) return true;
            Vector3 side = Quaternion.Euler(0, Random.Range(-120f, 120f), 0) * hunted.forward;
            Vector3 spot = hunted.position + side * 3f;
            if (!Physics.Raycast(hunted.position + Vector3.up, side, 3.2f, ~0, QueryTriggerInteraction.Ignore))
            {
                body.enabled = false;
                transform.position = new Vector3(spot.x, transform.position.y, spot.z);
            }
            body.enabled = true;
            model.gameObject.SetActive(true);
            Sound.PlayAt("wraith_wail", transform.position + Vector3.up * 1.6f, 0.9f, 0.1f);
            attackTimer = 0.6f;
            return false;
        }
        phaseTimer -= Time.deltaTime;
        if (phaseTimer > 0f) return false;
        phaseTimer = Random.Range(7f, 10f);
        hiddenTimer = 1.3f;
        Sound.PlayAt("wraith_vanish", transform.position + Vector3.up * 1.4f, 0.9f, 0.1f);
        model.gameObject.SetActive(false);
        return true;
    }

    // Wounds show: the enemy darkens and reddens as its health falls.
    void ShowWear()
    {
        if (IsJudge || toy != null || Eel != null) return;
        float wear = 1f - Mathf.Clamp01(health / maxHealth);
        if (Mathf.Abs(wear - shownWear) < 0.02f || skin == null) return;
        shownWear = wear;
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        for (int r = 0; r < skin.Length; r++)
        {
            if (skin[r] == null) continue;
            for (int m = 0; m < skinColours[r].Length; m++)
            {
                Color original = skinColours[r][m];
                Color hurt = new Color(original.r * 0.55f, original.g * 0.3f, original.b * 0.28f, original.a);
                skin[r].GetPropertyBlock(block, m);
                block.SetColor("_BaseColor", Color.Lerp(original, hurt, wear * 0.9f));
                skin[r].SetPropertyBlock(block, m);
            }
        }
    }

    // Scarabs edge away from each other so a swarm spreads out around the player.
    Vector3 Spread()
    {
        Vector3 push = Vector3.zero;
        foreach (Mummy beetle in All)
        {
            if (beetle == null || beetle == this || beetle.kind != EnemyKind.Scarab || beetle.IsDead) continue;
            Vector3 away = transform.position - beetle.transform.position;
            if (away.sqrMagnitude >= 1.21f) continue;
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

    bool ChecksCover => kind is EnemyKind.Mummy or EnemyKind.Guardian or EnemyKind.Boss or EnemyKind.Mikhail;

    // Seeing an explorer over a wall does not let a hand or a ground shock pass through it.
    // Recheck at impact so it is possible to dodge behind cover mid-swing.
    bool CoverBetween(bool shock)
    {
        Vector3 start = transform.position + Vector3.up * (shock ? .43f : 1.18f);
        var target = hunted.GetComponent<Collider>();
        Vector3 end = !shock && target ? target.bounds.center :
            hunted.position + Vector3.up * (shock ? .43f : .88f);
        Vector3 path = end - start;
        return path.sqrMagnitude > .01f &&
            PlayerController.ShotCast(start,path.normalized,path.magnitude,out var stop,true)
            && !stop.collider.transform.IsChildOf(hunted);
    }

#if PYRAMID_QA
    // Drive a repeatable pursuit through the same controller and pose as combat.
    internal void TestGuardianStep(Vector3 velocity)
    {
        FaceToward(velocity, 8f);
        Animate(true, 0);
        Walk(velocity);
    }

    internal void TestGuardianBlow(GameController game, bool shock)
    {
        hunted = game.Player.transform;
        slamming = shock;
        Vector3 delta = hunted.position - transform.position;
        delta.y = 0;
        FaceToward(delta,10000);
        Strike(game,delta.magnitude);
    }
#endif

    // The blow lands if the player is still close (and in front, unless it is a slam).
    void Strike(GameController game, float distance)
    {
        if (toy != null) Sound.PlayAt(toy.call, transform.position + Vector3.up, .4f, .19f);
        state = State.Chasing;
        attackTimer = stats.rest;
        strikeTimer = 0.3f;
        PlayerController player = game.Player;
        bool partner = Coop.Partner != null && hunted == Coop.Partner.transform;   // The other explorer (on the other PC).
        if (slamming)
        {
            slamming = false;
            game.Shake(0.5f);
            Sound.PlayAt("boss_hit", transform.position, 1f, 0.05f);
            if (distance < 4f && !CoverBetween(true))
            {
                if (partner) Coop.Send("HURT", stats.damage * 1.3f * strength, transform.position.x, transform.position.y, transform.position.z, 1);
                else player.ReceiveHit(stats.damage * 1.3f * strength, transform.position, true, this);
            }
            return;
        }
        // The blow only lands if the player is actually where it strikes: in front of
        // the enemy, inside its reach, at the moment of impact. Being near is not enough.
        Vector3 toPlayer = hunted.position - transform.position;
        toPlayer.y = 0;
        Vector3 impact = transform.position + transform.forward * stats.range * 0.65f;
        Vector3 offset = hunted.position - impact;
        offset.y = 0;
        if (ChecksCover && CoverBetween(false)) return;
        if ((Roaming || patrol) && (Mathf.Abs(hunted.position.y - transform.position.y) > .65f || !CanSee(hunted))) return;
        if (kind == EnemyKind.Scarab) knockback = transform.forward * 4f;   // The scarab pounces.
        if (distance < stats.range && Vector3.Angle(transform.forward, toPlayer) < 45f && offset.magnitude < stats.range * 0.55f + 0.35f)
        {
            if (partner) { Coop.Send("HURT", stats.damage * strength, transform.position.x, transform.position.y, transform.position.z, 0); return; }
            HitResult result = player.ReceiveHit(stats.damage * strength, transform.position, false, this);
            if (result == HitResult.Parried) Stun(1.4f);
        }
    }

    public void Stun(float seconds)
    {
        if (state == State.Dead) return;
        state = State.Stunned;
        stunTimer = seconds;
        if (Festival != null) { Festival.casting=false; Festival.Flinch(); rangedTimer=1.48f; }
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
            if (scarab) scarab.Wake();
        }
    }

    void Voice()
    {
        if (toy != null) return;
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
            case EnemyKind.Cobra: Sound.PlayAt("cobra_hiss", mouth, 0.8f, 0.1f); break;
            case EnemyKind.Bat: Sound.PlayAt("bat_flap", transform.position + Vector3.up * 1.7f, 0.7f, 0.2f); groanTimer = Random.Range(0.8f, 1.6f); break;
            case EnemyKind.Scorpion: Sound.PlayAt("scorpion_click", mouth, 0.8f, 0.15f); groanTimer = Random.Range(2f, 4f); break;
            case EnemyKind.Wraith: Sound.PlayAt("wraith_wail", mouth, 0.6f, 0.15f); groanTimer = Random.Range(6f, 10f); break;
            case EnemyKind.Priest: Sound.PlayAt("priest_chant", mouth, 0.7f, 0.05f); groanTimer = Random.Range(6f, 9f); break;
            default: Sound.PlayAt("mummy_groan" + Random.Range(1, 4), mouth, 0.9f, 0.08f); break;
        }
    }

    JudgeMotion judgment;
    internal bool IsJudge => judgment != null;
    bool seated;
    float standing;
#if PYRAMID_QA
    internal bool OnSeat=>seated;
#endif
    void JudgeHeight(float h)
    {
        var capsule=GetComponent<CharacterController>();
        capsule.height=h;
        capsule.center=Vector3.up*(h*.5f);
    }

    bool OnThrone()
    {
        if(!seated)return false;
        if(standing==0)
        {
            if(Coop.IsClient && Coop.Active)
            {
                if(state==State.Dormant)return true;
            }
            else
            {
                var visitor=Coop.TargetFor(transform.position);
                if(!visitor || (state==State.Dormant &&
                    ((visitor.position-transform.position).sqrMagnitude>35 || !CanSee(visitor))))return true;
                state=State.Chasing;
            }
            standing=acting.Length("awaken");
            acting.Play("awaken",.05f);
            Sound.PlayAt("door_grind",transform.position+Vector3.up,.74f,.03f);
            Debug.Log("[Witness] The judge stirs");
        }
        float before=standing;
        standing-=Time.deltaTime;
        if(before>2.25f && standing<=2.25f)
        {
            WitnessHall.Dust(transform);
            JudgeHeight(stats.height);
        }
        if(standing<=0)
        {
            seated=false;
            attackTimer=1.1f;
            Sound.PlayAt("blade_stone",transform.position,.76f,.04f);
            Debug.Log("[Witness] The judge stands");
        }
        return true;
    }

    public void Wake()
    {
        if (state != State.Dormant || seated) return;
        state = State.Chasing;
        if (Eel != null) return;
        if (toy != null)
        {
            Sound.PlayAt(toy.call, transform.position + Vector3.up, .5f, .08f);
            return;
        }
        if (Festival != null)
        {
            Tour?.Interrupt();
            bool drink = hunted && (hunted.position-transform.position).sqrMagnitude > 3.45f*3.45f && Festival.Toast();
            Sound.PlayAt(drink?"potion_drink":"mummy_wake", transform.position + Vector3.up * 1.6f, .76f, .06f);
            GameController.Instance.OnMummyWakes(this);
            return;
        }
        if (acting != null) Act(acting.Has("rise") ? "rise" : "idle");
        else if (kind == EnemyKind.Mummy) model.localEulerAngles = Vector3.zero;
        Vector3 mouth = transform.position + Vector3.up * stats.height * 0.9f;
        Sound.PlayAt(WakeSound(), mouth, 1f, 0.1f);
        if (IsBoss) global::Voice.Speak("anubis_wake", true);
        GameController.Instance.OnMummyWakes(this);
    }

    string WakeSound()
    {
        switch (kind)
        {
            case EnemyKind.Boss: return "boss_roar";
            case EnemyKind.Scarab: return "scarab_skitter";
            case EnemyKind.Guardian: return "guardian_roar";
            case EnemyKind.Skeleton: return "skeleton_wake";
            case EnemyKind.Priest: return "priest_chant";
            case EnemyKind.Cobra: return "cobra_hiss";
            case EnemyKind.Bat: return "bat_screech";
            case EnemyKind.Scorpion: return "scorpion_click";
            case EnemyKind.Wraith: return "wraith_wail";
            default: return "mummy_wake";
        }
    }

    bool CanSee(Transform target)
    {
        Vector3 eye = transform.position + Vector3.up * (Flying ? 1.7f : Mathf.Max(0.3f, stats.height * 0.9f));
        Vector3 aim = target.position + Vector3.up * 1.5f;
        if (Physics.Raycast(eye, aim - eye, out RaycastHit hit, stats.wake + 2f, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.transform.root == target.root;
        return false;
    }

    // Legs swing while walking; arms rise during a wind-up (raise 0..1) and drop on the strike.
    void Animate(bool walking, float raise)
    {
        if (Festival != null)
        {
            Festival.Pose(Time.deltaTime, IsHunting, state==State.WindUp ? windUpTimer : 0,
                state==State.Stunned ? stunTimer : 0);
            return;
        }
        if (toy != null) { toy.Animate(walking, raise); return; }
        if (acting != null)
        {
            if (!walking || (state == State.Dormant && !patrol)) acting.Loop("idle");
            else
            {
                // Speed the walk cycle up to match how fast this enemy actually moves
                // (the clips are authored for a slow pace), within sensible limits.
                float clipPace = kind == EnemyKind.Boss ? 0.74f : kind == EnemyKind.Guardian ? 0.62f : kind == EnemyKind.Mummy ? 0.38f : 1.2f;
                float pace = patrol && state == State.Dormant ? patrol.Pace : stats.speed * (1f + (strength - 1f) * 0.4f);
                acting.Loop("walk", 0.25f, Mathf.Clamp(pace / clipPace, 0.8f, 2.2f));
            }
            return;
        }
        if (kind == EnemyKind.Cobra || kind == EnemyKind.Bat || kind == EnemyKind.Scorpion)
        {
            AnimateCreature(walking, raise);
            return;
        }
        if (kind == EnemyKind.Scarab)
        {
            creature ??= new CreaturePose(model, kind);
            creature.Animate(walking, walkCycle, raise, state == State.WindUp);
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

    CreaturePose creature;
    Transform[] parts;
    void AnimateCreature(bool walking, float raise)
    {
        walkCycle += Time.deltaTime * (walking ? 9f : 2.5f);
        if (kind == EnemyKind.Bat)
        {
            if (parts == null) parts = model.GetComponentsInChildren<Transform>();
            foreach (Transform part in parts)
            {
                string name = part.name;
                if (name == "WingL" || name == "WingR")
                    part.localEulerAngles = new Vector3(0, 0, Mathf.Sin(walkCycle * 2.6f) * 55f * (name == "WingL" ? 1f : -1f));
            }
            float swoop = raise > 0f ? raise * 0.7f : 0f;
            model.localPosition = new Vector3(0, 1.7f + Mathf.Sin(walkCycle * 1.3f) * 0.15f - swoop, 0);
            return;
        }

        creature ??= new CreaturePose(model, kind);
        creature.Animate(walking, walkCycle, raise, state == State.WindUp);
        model.localEulerAngles = new Vector3(hurtTimer > 0f ? -7f : 0f, 0, 0);
    }

    // Called when the player's weapon, arrow or fire hits. "heavy" blows stagger.
    // "weapon" is the weapon's id, for how well it works against this enemy.
    public void TakeHit(float damage, Vector3 attackerPosition, bool heavy, string weapon = null, bool fromNetwork = false)
    {
        if (IsDead || hiddenTimer > 0f || Sealed || riseTimer > 0f || (IsBoss && IsPeaceful)) return;
        if(seated && !(Coop.IsClient && Coop.Active))
        {
            state=State.Chasing;
            Sound.PlayAt("bullet_stone",transform.position+Vector3.up,.55f,.08f);
            return;
        }
        // The green cloud is the effect. Avoid a burst of debris, damage
        // numbers and a separate slow-motion finisher for each beetle.
        bool incense = weapon == "scarabbomb" && kind == EnemyKind.Scarab;
        if (Coop.IsClient && Coop.Active && netId != 0 && !fromNetwork)
        {
            // The host decides the damage; show the blow here straight away.
            Coop.Send("HIT", netId, damage, heavy ? 1 : 0, weapon ?? "-", attackerPosition.x, attackerPosition.y, attackerPosition.z);
            if (incense) return;
            float shown = damage * (weapon != null ? Weapons.Effect(weapon, kind) : 1f);
            Popups.Add(transform.position + Vector3.up * (Flying ? 2.1f : stats.height + 0.2f), Mathf.RoundToInt(shown).ToString(), Color.white);
            Sound.PlayAt("enemy_hit", transform.position + Vector3.up, 0.6f, 0.15f);
            if (!Roaming) GameController.Instance.ComboHit();
            if (weapon != null) Feel.Hit(false);
            if (!IsBoss && !IsJudge && toy == null && Eel == null && kind != EnemyKind.Bat) Carnage.Hit(this, attackerPosition, shown);
            hurtTimer = 0.2f;
            return;
        }
        float effect = weapon != null ? Weapons.Effect(weapon, kind) : 1f;
        damage *= effect;
        health -= damage;
        if (incense && health <= 0)
        {
            Cleansed = true;
            if (!Roaming) GameController.Instance.ComboHit();
            if (!fromNetwork) Feel.Hit(true);
            Die();
            return;
        }
        Vector3 top = transform.position + Vector3.up * (Flying ? 2.1f : stats.height + 0.2f);
        Popups.Add(top, Mathf.RoundToInt(damage).ToString(), effect >= 1.4f ? new Color(1f, 0.85f, 0.2f) : effect <= 0.6f ? new Color(0.6f, 0.6f, 0.65f) : Color.white);
        if (effect >= 1.4f) Popups.Add(top + Vector3.up * 0.35f, "Effective!", new Color(1f, 0.85f, 0.2f));
        else if (effect <= 0.6f) Popups.Add(top + Vector3.up * 0.35f, "Barely scratched", new Color(0.7f, 0.7f, 0.75f));
        Sound.PlayAt("enemy_hit", transform.position + Vector3.up, 0.6f, 0.15f);
        if (!Roaming) GameController.Instance.ComboHit();
        if (weapon != null && !fromNetwork) Feel.Hit(health <= 0f);      // Version 2.17: hit marker and kill tick.
        if (!IsBoss && !IsJudge && toy == null && Eel == null && (kind != EnemyKind.Bat || health > 0)) Carnage.Hit(this, attackerPosition, damage);
        ShowWear();
        hurtTimer = 0.2f;
        if (state != State.WindUp && health > 0f) { Act("hit"); Festival?.Flinch(); }
        Vector3 away = transform.position - attackerPosition;
        away.y = 0;
        float push = kind == EnemyKind.Boss ? 1.5f : kind == EnemyKind.Guardian ? 3f : 6f;
        knockback = away.normalized * (heavy ? push * 1.6f : push);
        if (heavy && kind != EnemyKind.Boss && state == State.WindUp) Stun(0.9f); // A heavy blow breaks the wind-up.
        attackTimer = Mathf.Max(attackTimer, 0.5f);
        if (state == State.Dormant && (kind != EnemyKind.Bat || health > 0)) Wake();
        if (health <= 0f)
        {
            if (IsBoss || IsJudge || kind == EnemyKind.Bat || toy != null || Eel != null) { Die(); return; }
            if (weapon != null && !fromNetwork) GameController.Instance.FinishingBlow(this);   // Version 2.17: the finishing-move camera.
            // A finishing blow on a big foe, or any heavy kill, plays in slow motion.
            if (maxHealth >= 150f || heavy || state == State.Stunned)
            {
                GameController.Instance.SlowMotion(maxHealth >= 150f ? 0.9f : 0.45f);
                Sound.Play("finisher", 0.9f, 0.05f);
                GameController.Instance.Shake(0.3f);
            }
            Die();
        }
    }

    // An ibis strike is a host-side scarab kill. It awards normal credit
    // without player hit markers, weapon bonuses, hit stop or a finishing camera.
    internal bool Peck()
    {
        if (kind != EnemyKind.Scarab || IsDead || Sealed || !isActiveAndEnabled || Mummy.Frozen ||
            (Coop.IsClient && Coop.Active)) return false;
        health = 0;
        Die();
        return true;
    }

    void Die()
    {
        state = State.Dead;
        if (!Roaming) SaveGame.NoteDefeated(netId); // Wanderers have no persistent spawn key.
        if (body) body.enabled = false;
        if (Eel != null)
        {
            Eel.Fall();
            GameController.Instance.OnMummyDefeated(this);
            return;
        }
        if (toy != null)
        {
            Sound.PlayAt("toy_deflate", transform.position + Vector3.up, .5f, .08f);
            var game = GameController.Instance;
            game.State.score += 50;
            game.Say(kind == EnemyKind.HotDog ? "That was the wurst.  +50" : "The curse has been unquacked.  +50");
            game.SaveSoon();
            return;
        }
        if (IsBoss)
        {
            global::Voice.Speak("anubis_fall");
            GameController.Instance.OnMummyDefeated(this);
            StartCoroutine(Depart(false));
            return;
        }
        if (IsJudge || kind == EnemyKind.Bat)
        {
            // Award the kill once, at the impact site. A returning witness is
            // already defeated even if the player saves mid-bow.
            GameController.Instance.OnMummyDefeated(this);
            if (IsJudge) StartCoroutine(ReturnToStone());
            else
            {
                Carnage.BatBurst(model.position);
                model.gameObject.SetActive(false);
                // Keep the network ID briefly so the next host snapshot carries the kill.
                Destroy(gameObject, 1f);
            }
            return;
        }
        if (!Cleansed) Carnage.Death(this);
        Act("death", true);
        Vector3 mouth = transform.position + Vector3.up * stats.height * 0.6f;
        Sound.PlayAt(kind == EnemyKind.Scarab ? "scarab_die" : kind == EnemyKind.Skeleton ? "skeleton_die" : "mummy_death", mouth, 1f, 0.05f);
        if (Roaming) Codex.FoeDefeated(GameController.Instance.State, kind); // Repeat encounters give no loot or points.
        else GameController.Instance.OnMummyDefeated(this);
    }

    System.Collections.IEnumerator ReturnToStone()
    {
        yield return judgment.Return();
        RestoreDefeat();
    }

    // Shared by the live return, save restoration and a late-joining partner.
    // Never replay combat rewards when reconstructing a cleared room.
    internal void RestoreDefeat()
    {
        judgment?.Petrify();
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    // A rig may fall forward or backward. Wait for its chest to settle instead of
    // placing a pool at the feet on the first frame of the death animation.
    internal void SettlePool(Color colour, float size) => StartCoroutine(PoolAfterFall(colour, size));

    System.Collections.IEnumerator PoolAfterFall(Color colour, float size)
    {
        Transform chest = acting ? acting.Bone("chest") ?? acting.Bone("spine") ?? acting.Bone("hips") : null;
        yield return new WaitForSeconds(chest ? (IsBoss ? 2.45f : 1.88f) : .75f);
        if (!model || Settings.Current.gore <= 0) yield break;
        var spot = chest ? chest.position : model.position;
        if (!chest && !acting && !Flying && kind != EnemyKind.Scarab)
            spot += model.up * (Height * .54f);
        // Keep the contact point on this storey for a floating creature.
        spot.y = transform.position.y + .15f;
        Blood.Pool(spot, colour, size);
    }

    // Topples backward (scarabs flip over), then sinks into the floor and disappears.
    void UpdateDeath()
    {
        if (IsJudge || kind == EnemyKind.Bat) return;
        deathTimer += Time.deltaTime;
        if (Festival != null)
        {
            Festival.Fall(deathTimer);
            if (deathTimer>3f) model.localPosition += Vector3.down*Time.deltaTime*.46f;
            if (deathTimer>5.5f) Destroy(gameObject);
            return;
        }
        if (Eel != null)
        {
            Eel.Sink(deathTimer);
            if (deathTimer > 2.6f) Destroy(gameObject);
            return;
        }
        if (toy != null)
        {
            if (toy.Deflate(deathTimer)) Destroy(gameObject);
            return;
        }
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
