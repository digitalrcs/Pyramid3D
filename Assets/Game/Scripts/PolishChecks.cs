#if PYRAMID_QA
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class GameController
{
    IEnumerator LookAtDetail(string label, float settle = .56f)
    {
        if (!RunOptions.Has("-capturechecks")) yield break;
        yield return new WaitForSecondsRealtime(settle);
        ReviewFrame("review-" + label);
        yield return new WaitForSecondsRealtime(.22f);
    }

    IEnumerator CheckPolish()
    {
        Require(Profiles.Create("Nile") && StartExpedition(1), "Start in the first chamber");
        PlayerController.LookEnabled = false;
        yield return new WaitForSeconds(.8f);
        foreach (var foe in Mummy.All.ToArray()) if (foe) foe.gameObject.SetActive(false);
        View.root.GetComponent<ScarabRoaming>().enabled = false;
        Take("lamp");
        State.lampOn = true;
        Hud.Hidden = true;
        string scene = RunOptions.Value("-detail");
        bool Run(string part) => string.IsNullOrEmpty(scene) || scene == part;
        if (Run("statues")) yield return CheckStatues();
        if (Run("pottery")) yield return CheckPottery();
        if (Run("inventory")) yield return CheckEquipmentBook();
        if (Run("levers") || scene == "treasuries") yield return CheckTreasuries();
        if (Run("movement")) yield return CheckPosture();
        if (Run("combat")) yield return CheckGunSights();
        if (Run("blades")) yield return CheckBladeMotion();
        if (Run("impacts")) yield return CheckImpacts();
        if (Run("masonry")) yield return CheckMasonry();
        if (Run("hud")) yield return CheckFieldHud();
        if (Run("offerings")) yield return CheckOfferings();
        Hud.Hidden = false;
        PlayerController.LookEnabled = true;
    }

    IEnumerator CheckPosture()
    {
        var keys = InputSystem.AddDevice<Keyboard>();
        var pad = InputSystem.AddDevice<Gamepad>();
        var bindings = new SettingsData();
        Controls.Store(bindings);
        try
        {
            Controls.ResetAll();
            Controls.Load(new SettingsData { actions = new() { "Use", "Dodge / swim up" }, keys = new() { "LeftAlt", "Q" } });
            var assigned = new HashSet<Key>();
            foreach (string name in Controls.Actions)
                Require(assigned.Add(Controls.KeyFor(name)), "Legacy bindings unique for " + name);
            Require(Controls.KeyFor("Use")==Key.LeftAlt && Controls.KeyFor("Dash")==Key.Q, "Existing custom actions retained");
            Controls.ResetAll();
            var centre = WorldBuilder.Center(Level.rooms[0]);
            WatchFrom(centre,centre+Vector3.forward*3+Vector3.up*1.5f);
            yield return new WaitForSeconds(.4f);
            var body = Player.GetComponent<CharacterController>();
            Require(body.isGrounded, "Ready to jump");
            float floor = body.transform.position.y;
            float eye = Player.view.transform.position.y;
            // Do not let a keyboard focus change reset a synthetic key in
            // the middle of the gesture. Assert the input as well as motion.
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.Space));
            yield return null;
            Require(keys.enabled && keys.spaceKey.isPressed && Keyboard.current==keys,
                $"Synthetic Space delivered, enabled {keys.enabled}, down {keys.spaceKey.isPressed}, selected {Keyboard.current==keys}");
            float peak = 0, until = Time.time + .88f;
            bool airborne = false;
            int jumps=0;
            while (Time.time<until)
            {
                if (Player.Jumping && !airborne) ++jumps;
                airborne = Player.Jumping;
                peak = Mathf.Max(peak, body.transform.position.y-floor);
                yield return null;
            }
            Require(jumps==1 && peak > .39f && peak < .6f && body.isGrounded && !Player.Jumping,
                $"Single jump from held Space, rise {peak}, jumps {jumps}, grounded {body.isGrounded}");
            Debug.Log($"[Review] Jump rose {peak:F3}m on {jumps} takeoff, foreground {Application.isFocused}");
            InputSystem.QueueStateEvent(keys, new KeyboardState(Key.LeftCtrl));
            yield return new WaitForSeconds(.48f);
            var foot = Player.Acting.Bone("foot_l");
            var hip = Player.Acting.Bone("pelvis");
            float pelvis = hip.position.y-floor;
            Require(Player.Crouching && body.height < 1.34f && eye-Player.view.transform.position.y>.43f,
                "Crouch lowers view and capsule");
            Require(pelvis > .31f && pelvis < .8f && Mathf.Abs(foot.position.y-floor)<.28f,"Bend knees and plant feet, hip " + pelvis);
            Player.ToggleView();
            yield return LookAtDetail("crouch");
            Require(Mathf.Abs(hip.position.y-floor-pelvis)<.1f, "Crouch pose stable");
            Player.ToggleView();
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.transform.position = body.transform.position + Vector3.up * 1.56f;
            ceiling.transform.localScale = new Vector3(2,.22f,2);
            Physics.SyncTransforms();
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return new WaitForSeconds(.34f);
            Require(Player.Crouching && body.height < 1.35f, "Do not stand into a low ceiling");
            Destroy(ceiling);
            yield return new WaitForSeconds(.41f);
            Require(!Player.Crouching && Mathf.Abs(body.height-1.8f)<.005f, "Stand after clearing obstruction");
            Vector3 start = body.transform.position;
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.LeftAlt));
            yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            yield return new WaitForSeconds(.36f);
            Require((start-body.transform.position).magnitude>1 && State.stamina<State.maxStamina,"Alt dash uses stamina");
            WatchFrom(centre,centre+Vector3.up*3+Vector3.forward*2);
            yield return new WaitForSeconds(.36f);
            Require(Player.Target == null, "Free space for jump");
            InputSystem.QueueStateEvent(pad,new GamepadState(GamepadButton.South));
            yield return null;
            InputSystem.QueueStateEvent(pad,new GamepadState());
            yield return new WaitForSeconds(.17f);
            Require(Player.Jumping && body.transform.position.y>floor+.12f, "Controller jump");
            yield return new WaitForSeconds(.43f);
            InputSystem.QueueStateEvent(pad,new GamepadState(GamepadButton.RightStick));
            yield return new WaitForSeconds(.58f);
            Require(Player.Crouching && !Player.ThirdPerson,"Controller crouch");
            InputSystem.QueueStateEvent(pad,new GamepadState());
            yield return new WaitForSeconds(.32f);
            Require(!Player.Crouching && !Player.ThirdPerson,"Release crouch without switching");
            var barrier = View.root.transform.GetComponentsInChildren<BoxCollider>();
            bool protectedGap=false;
            foreach(var hit in barrier)
                if(hit.name=="Shaft barrier" && hit.enabled && !hit.isTrigger && hit.bounds.size.y>3f)
                    protectedGap=true;
            Require(protectedGap,"The unbridged crossing still blocks a jumping player");
        }
        finally
        {
            Controls.Load(bindings);
            InputSystem.RemoveDevice(keys);
            InputSystem.RemoveDevice(pad);
        }
    }

    IEnumerator CheckGunSights()
    {
        var centre = WorldBuilder.Center(Level.rooms[0]);
        WatchFrom(centre,centre+Vector3.forward*3+Vector3.up*1.5f);
        var mouse = InputSystem.AddDevice<Mouse>();
        bool oldShield = State.hasShield;
        bool loan = !State.weapons.Contains("shotgun");
        if (loan) State.weapons.Add("shotgun");
        try
        {
            State.weapon = "pistol";
            State.hasShield = true;
            yield return LookAtDetail("sidearm");
            foreach(string pose in new [] { "l 90 14","l -90 12","r 90 25","r -90 17","r 0 12"})
            {
                Player.Arms.Study(pose);
                yield return LookAtDetail(pose.Replace(' ','_'));
            }
            Player.Arms.Study("off");
            float normal = Settings.Current.fieldOfView;
            var right = new MouseState().WithButton(MouseButton.Right);
            foreach(string id in new [] { "pistol","shotgun" })
            {
                State.weapon = id;
                yield return new WaitForSeconds(.22f);
                InputSystem.QueueStateEvent(mouse,right);
                yield return new WaitForSeconds(.53f);
                Require(Player.Aiming && !Player.Blocking && Player.view.fieldOfView < normal-4, "Hold to aim " + id);
                Require(Player.LampAtBelt, "Lamp frees both hands for "+id);
                var pivot = Player.view.transform.Find("Weapon pivot");
                Transform active = null;
                foreach(Transform child in pivot) if (child.gameObject.activeSelf) active=child;
                Require(active, "Gun visible " + id);
                Vector3 top = active.TransformPoint(id=="pistol"?new Vector3(0,.128f,.228f):new Vector3(0,.0885f,.62f));
                Vector3 sight = Player.view.WorldToViewportPoint(top);
                Debug.Log("[Review] "+id+" sight position "+sight.ToString("F4"));
                Hud.Hidden = false;
                yield return LookAtDetail(id+"-sights");
                Hud.Hidden = true;
                Require(Mathf.Abs(sight.x-.5f)<.01f && Mathf.Abs(sight.y-.5f)<.016f, id+" sights aligned, "+sight.ToString("F4"));
                var hammer = active.Find("HammerArm");
                var drum = active.Find("ChamberWheel");
                Quaternion initial = drum ? drum.localRotation : Quaternion.identity;
                Quaternion rest = hammer ? hammer.localRotation : Quaternion.identity;
                var trigger = right;
                InputSystem.QueueStateEvent(mouse,trigger.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse,right);
                float raised = 0, peak=0;
                float until=Time.time+1.01f;
                while (Time.time<until)
                {
                    if (hammer) raised = Mathf.Max(raised,Quaternion.Angle(rest,hammer.localRotation));
                    peak = Mathf.Max(peak,Player.ReticleLift);
                    yield return null;
                }
                Require(peak>.005f && Player.ReticleLift==0, "Aim while firing "+id);
                if (id=="pistol")
                    Require(hammer && drum && raised>12 && Quaternion.Angle(rest,hammer.localRotation)<1 &&
                        Mathf.Abs(Quaternion.Angle(initial,drum.localRotation)-60)<.5f,"Hammer returns and cylinder advances once");
                Player.ToggleView();
                yield return LookAtDetail(id+"-shoulder");
                Player.ToggleView();
                if (id=="pistol" && RunOptions.Has("-capturechecks"))
                {
                    Player.Arms.Study("r 90 12");
                    yield return LookAtDetail("pistol-brace");
                    Player.Arms.Study("off");
                }
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return new WaitForSeconds(.32f);
                Require(!Player.Aiming && Mathf.Abs(Player.view.fieldOfView-normal)<.01f,"Aim releases "+id);
            }
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            State.hasShield = oldShield;
            State.weapon = "fists";
            if (loan) State.weapons.Remove("shotgun");
            Hud.Hidden = true;
        }
    }

    IEnumerator CheckBladeMotion()
    {
        var centre = WorldBuilder.Center(Level.rooms[0]);
        WatchFrom(centre,centre+Vector3.forward*3 + Vector3.up*1.57f);
        var mouse = InputSystem.AddDevice<Mouse>();
        var loadout = new List<string>(State.weapons);
        bool shield = State.hasShield;
        float back = PlayerController.CameraBack;
        try
        {
            State.hasShield = true;
            var wrist = Player.Acting.Bone("hand_r");
            var shoulder = Player.Acting.Bone("upperarm_r");
            var elbow = Player.Acting.Bone("lowerarm_r");
            Require(wrist && shoulder && elbow, "Explorer armature");
            State.weapons.AddRange(new [] { "khopesh", "axe" });
            State.weapon = "khopesh";
            if (!Player.ThirdPerson) Player.ToggleView();
            PlayerController.CameraBack = 1.31f;
            Player.Pitch = -66;
            yield return LookAtDetail("brim",.75f);
            PlayerController.CameraBack = 2.57f;
            Player.Pitch = 6;
            foreach (bool body in new [] {true,false})
            {
                if (Player.ThirdPerson != body) Player.ToggleView();
                string suffix = body ? "-body" : "-hand";
                State.weapon = "khopesh";
                yield return new WaitForSeconds(.34f);
                Vector3 rest = wrist.position;
                yield return LookAtDetail("ready"+suffix);
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));
                yield return new WaitForSeconds(.39f);
                Require(Player.Blocking && Player.LampAtBelt && wrist.position.y > rest.y + .12f, "High guard"+suffix);
                yield return LookAtDetail("guard"+suffix);
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return new WaitForSeconds(.25f);
                Require(!Player.Blocking,"Lower guard"+suffix);
                foreach (bool heavy in new [] {false,true})
                {
                    string id = State.weapon = heavy ? "axe" : "khopesh";
                    State.stamina = 100;
                    yield return new WaitForSeconds(1.07f);
                    float reach = Vector3.Distance(shoulder.position,elbow.position) + Vector3.Distance(elbow.position,wrist.position);
                    float peak = 0, advance = 0, maxChange = 0;
                    Vector3 start = wrist.position, from = shoulder.position;
                    InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
                    if (heavy) yield return new WaitForSeconds(.46f); else yield return null;
                    InputSystem.QueueStateEvent(mouse,new MouseState());
                    yield return null;
                    float hit = Player.PunchContact;
                    Require(Player.PunchHeavy == heavy && hit > Time.time-.05f, "Start cut " +id+suffix);
                    bool captured = false;
                    while (Time.time < hit + .38f)
                    {
                        peak = Mathf.Max(peak, Vector3.Distance(start,wrist.position));
                        advance = Mathf.Max(advance,Vector3.Dot(shoulder.position-from,Player.transform.forward));
                        float span = Vector3.Distance(shoulder.position,elbow.position) + Vector3.Distance(elbow.position,wrist.position);
                        maxChange = Mathf.Max(maxChange,Mathf.Abs(span-reach));
                        if (!captured && Time.time >= hit - .006f) { ReviewFrame("review-cut-"+id+suffix); captured = true; }
                        yield return null;
                    }
                    Debug.Log($"[Review] {id}{suffix}, travel {peak:F3}, shoulder {advance:F3}, stretch {maxChange:F3}");
                    Require(peak > .28f && advance > .022f && maxChange < .012f, "Drive the blade without stretching "+id+suffix);
                }
            }
        }
        finally
        {
            if (Player.ThirdPerson) Player.ToggleView();
            PlayerController.CameraBack = back;
            Player.Pitch = 0;
            State.hasShield = shield;
            State.weapon = "fists";
            State.weapons.Clear();
            State.weapons.AddRange(loadout);
            InputSystem.RemoveDevice(mouse);
        }
    }

    IEnumerator CheckImpacts()
    {
        foreach (var kind in new [] {CombatContact.Force.Fist,CombatContact.Force.Blade,CombatContact.Force.Bullet,CombatContact.Force.Arrow})
        foreach (var material in new [] {Stuff.Wood,Stuff.Stone,Stuff.Metal,Stuff.Clay})
        {
            var clip = Sound.Clip(CombatContact.Clip(kind,material));
            Require(clip && clip.length > .25f && clip.channels==1, $"Loaded {kind} impact on {material}");
        }
        var centre = WorldBuilder.Center(Level.rooms[0]);
        WatchFrom(centre,centre+Vector3.forward*3+Vector3.up*1.6f);
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var mouse = InputSystem.AddDevice<Mouse>();
        var surface = wall.GetComponent<Renderer>();
        var pickup = new GameObject("Pickup immediately in front of the wall");
        pickup.SetActive(false);
        pickup.AddComponent<BoxCollider>().size = new Vector3(.35f,1,.02f);
        var token = pickup.AddComponent<Interactable>();
        token.kind = InteractKind.Item;
        token.itemName = "coin";
        var loadout = new List<string>(State.weapons);
        int arrows = State.arrows;
        // A heavy axe swing from the preceding camera check still has a
        // recovery period. Start a fresh input gesture once it has elapsed.
        yield return new WaitForSeconds(Weapons.Get("axe").cooldown * 1.5f);
        var mix = !Sound.Muted && RunOptions.Has("-capturechecks") ? Player.view.gameObject.AddComponent<MixProbe>() : null;
        if (mix) mix.Begin();
        try
        {
            State.weapons.AddRange(new [] { "khopesh", "shotgun", "bow" });
            State.arrows = 4;
            wall.transform.localScale = new Vector3(2.8f,2.8f,.1f);
            foreach(var example in new [] {
                ("fists","Stone","fist_stone",1.1f),
                ("fists","Expedition chest","fist_wood",1.1f),
                ("fists","Wall","fist_wood",1.1f),
                ("khopesh","Gate","blade_metal",1.22f),
                ("khopesh","Wall","blade_stone",1.35f),
                ("pistol","Wall","bullet_stone",.47f),
                ("pistol","Wooden plank","bullet_wood",2f),
                ("shotgun","Wall","bullet_stone",2f),
                ("shotgun","Iron gate","bullet_metal",2f),
                ("bow","Stone","arrow_stone",.47f),
                ("bow","Timber","arrow_wood",2.3f),
                ("bow","Iron gate","arrow_metal",2f),
                ("bow","Glazed jar","arrow_clay",2f),
                ("fists","Glazed jar","fist_clay",1.1f),
                ("khopesh","Glazed jar","blade_clay",1.27f),
                ("pistol","Glazed jar","bullet_clay",2f) })
            {
                var (id,label,clip,z) = example;
                State.weapon = id;
                wall.name = label;
                if (label=="Glazed jar" && !wall.TryGetComponent<Breakable>(out _))
                    wall.AddComponent<Breakable>().toughness = 6;
                wall.transform.position = centre + new Vector3(0,1.42f,z);
                pickup.transform.position = centre + new Vector3(0,1.55f,z-.07f);
                pickup.SetActive(clip is "arrow_stone" or "bullet_stone");
                surface.sharedMaterial = clip.EndsWith("wood") ? Art.Wood() : clip.EndsWith("metal") ? Art.Bronze() : Art.Basalt();
                Physics.SyncTransforms();
                yield return new WaitForSeconds(.25f);
                int before = CombatContact.Count;
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
                yield return null;
                if (clip == "arrow_wood")
                {
                    yield return new WaitForSeconds(.34f);
                    Require(Player.BowDraw > .2f, "Partial draw before wooden impact");
                }
                InputSystem.QueueStateEvent(mouse,new MouseState());
                yield return new WaitForSeconds(Weapons.Get(id).cooldown+.1f);
                if (!Sound.Muted) Require(CombatContact.Audible, "Positioned audio source for "+clip);
                Require(CombatContact.Count == before+1 && CombatContact.Last == clip,
                    $"One {clip} impact, heard {CombatContact.Last}, count {CombatContact.Count-before}");
                Require(Mathf.Abs(CombatContact.Point.z - wall.transform.position.z+.05f)<.03f, "Impact at wall face");
            }
            State.weapon = "fists";
            var hidden = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hidden.transform.position = centre + new Vector3(0,1.41f,1.23f);
            hidden.transform.localScale = Vector3.one*.31f;
            Breakable jar = hidden.AddComponent<Breakable>();
            jar.toughness = 2;
            wall.transform.position = centre + new Vector3(0,1.42f,.84f);
            Destroy(wall.GetComponent<Breakable>());
            yield return null;
            wall.name = "Basalt wall";
            Physics.SyncTransforms();
            int hits = CombatContact.Count;
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return new WaitForSeconds(.62f);
            Require(CombatContact.Count == hits+1 && CombatContact.Last == "fist_stone" &&
                jar.toughness == 2, "Wall blocks a blow aimed through it at pottery");
            hidden.SetActive(false);
            Destroy(hidden);
            wall.SetActive(false);
            int quiet = CombatContact.Count;
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return new WaitForSeconds(.62f);
            Require(quiet == CombatContact.Count, "No wall impact on empty air");
            if (mix)
            {
                float peak = mix.Save();
                Require(peak > .02f && peak < 1, "Wall and object sounds reach the listener without clipping");
            }
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            if (mix) Destroy(mix);
            Destroy(pickup);
            Destroy(wall);
            State.weapon = "fists";
            State.weapons = loadout;
            State.arrows = arrows;
        }
    }

    IEnumerator CheckMasonry()
    {
        var size = new Vector3(.29f,3.63f,.124f);
        var tile = new Vector2(.98f,1.96f);
        Mesh mesh = CarvedStone.Build(size,tile);
        var uv = mesh.uv;
        var normals = mesh.normals;
        var positions = mesh.vertices;
        for (int face=0; face<6; ++face)
        {
            int p = 4*face;
            var horizontal = positions[p+3]-positions[p];
            var vertical = positions[p+1]-positions[p];
            Require(Vector3.Dot(Vector3.Cross(vertical,horizontal),normals[p])>.99f, "Carving faces outward");
            Require(face>=4 || Vector3.Dot(vertical,Vector3.up)>.99f, "Upright signs");
            Require(Mathf.Abs((uv[p+3].x-uv[p].x)*tile.x - Vector3.Scale(horizontal,size).magnitude) < .0001f &&
                Mathf.Abs((uv[p+1].y-uv[p].y)*tile.y - Vector3.Scale(vertical,size).magnitude) < .0001f, "Inscription proportions");
        }
        Destroy(mesh);
        if (!RunOptions.Has("-capturechecks")) yield break;
        var centre = WorldBuilder.Center(Level.rooms[0]);
        if (Player.ThirdPerson) Player.ToggleView();
        State.weapon = "fists";
        var north = centre + Vector3.forward * (Level.rooms[0].depth * .5f);
        WatchFrom(north - Vector3.forward * 3.3f + Vector3.right*.45f, north + Vector3.up * 3.49f);
        yield return LookAtDetail("door");
        WatchFrom(north - Vector3.forward*1.04f + Vector3.right*.43f, north + Vector3.up * 2.33f + Vector3.right * 1.58f);
        yield return LookAtDetail("jamb");
        var slab = Shapes.Part(PrimitiveType.Cube,"Decal backing",null,centre+Vector3.forward*1.98f+Vector3.up*1.31f,
            new Vector3(3.4f,2.62f,.15f),Art.Sandstone(Vector2.one));
        var stain = Blood.Stain(centre+Vector3.forward*1.905f+Vector3.up*1.54f,Vector3.back,
            new Color(.32f,.021f,.016f),1.13f,"blood_drips",slab.transform);
        Require(stain && stain.GetComponent<UnityEngine.Rendering.HighDefinition.DecalProjector>().material
            .GetFloat("_MaskBlendSrc")==0,"Wetness uses splatter alpha");
        WatchFrom(centre + Vector3.forward*.51f,centre+Vector3.forward*1.92f+Vector3.up*1.54f);
        yield return LookAtDetail("wall-stain");
        Destroy(slab);
        foreach (var cache in View.caches)
        {
            if (!cache.Tomb || !cache.Stocked || !cache.Target.enabled) continue;
            var t = cache.transform;
            WatchFrom(t.position+t.forward*1.58f+t.right*1.52f,t.position+Vector3.up*.64f);
            yield return LookAtDetail("coffin");
            State.ammo.pistol = 0;
            cache.Search(this);
            yield return LookAtDetail("coffin-open",1.23f);
            Require(!cache.enabled && State.searched.Contains(cache.Key),"Sarcophagus settles and records side");
            break;
        }
        WatchFrom(centre,north+Vector3.up*1.54f);
    }

    IEnumerator CheckFieldHud()
    {
        Hud.Hidden = false;
        var centre = WorldBuilder.Center(Level.rooms[0]);
        var door = centre+Vector3.forward*4;
        WatchFrom(centre,door+Vector3.up*1.55f);
        bool oldHint = Settings.Current.autoHints;
        Settings.Current.autoHints = true;
        ResetRoomHint();
        Require(RoomHint(true,out _,_=>"Look") == null, "No permanent prompt at room entry");
        hintNext = Time.time-.1f;
        Require(RoomHint(true,out _,_=>"Follow the passage north.") != null, "A single hint after lingering");
        yield return LookAtDetail("room-hint");
        hintUntil = Time.time-.1f;
        Require(RoomHint(true,out _,_=>"Look")==null, "Gap between passive hints");
        Settings.Current.autoHints = false;
        hintNext = Time.time-.1f;
        Require(RoomHint(true,out _,_=>"Look")==null,"Disabled automatic hints");
        GiveHint();
        Require(RoomHint(false,out _,_=>"Look") != null,"A manual request still works");
        yield return LookAtDetail("manual-hint");
        Settings.Current.autoHints = oldHint;
        var shrine = View.root.GetComponentInChildren<Shrine>();
        Require(shrine && !State.heardRa, "Unvisited shrine");
        shrine.Light();
        float time = Voice.SubtitleUntil;
        string words = Voice.Subtitle;
        Require(State.heardRa && !string.IsNullOrEmpty(words) && time > Time.unscaledTime, "First greeting with caption");
        yield return LookAtDetail("voice");
        yield return new WaitForSecondsRealtime(Mathf.Max(.15f,time-Time.unscaledTime+.1f));
        State.health = 1;
        shrine.Light();
        Require(Voice.SubtitleUntil == time && State.health == State.maxHealth, "Heal without repeated speech");
        SettingsScreen.Show();
        SettingsScreen.Page = 4;
        yield return LookAtDetail("settings");
        var keys = InputSystem.AddDevice<Keyboard>();
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Escape));
        yield return null;
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return null;
        InputSystem.RemoveDevice(keys);
        Require(!SettingsScreen.Open, "Leave settings");
        Hud.Hidden = true;
    }

    IEnumerator CheckEquipmentBook()
    {
        var book = GetComponent<Hud>();
        Hud.Hidden = false;
        Take("rope"); Take("sun disk"); Take("bottle"); Take("grain");
        Require(State.Has("rope") && State.Has("sun disk") && State.Has("bottle") && State.Has("grain"),"Collect puzzle items and sun disk");
        Require(book.OpenPage(0),"Open satchel");
        yield return new WaitForSecondsRealtime(.25f);
        Require(book.NoMissingIcons() && book.Examine("rope","Puzzle item","In satchel"),"Rope and description in inventory");
        yield return LookAtDetail("satchel");
        Require(book.Examine("sun disk","Relic","In satchel"),"Sun disk has a purpose and relic status");
        yield return LookAtDetail("sun-disk");
        Require(book.OpenPage(1),"Open gear");
        yield return new WaitForSecondsRealtime(.25f);
        Require(book.NoMissingIcons(), "Gear has no missing pictures");
        yield return LookAtDetail("gear");
        foreach (var info in Collectibles.All) State.treasures.Add(info.name);
        Require(book.OpenPage(2),"Open treasure page");
        yield return new WaitForSecondsRealtime(.25f);
        Require(book.NoMissingIcons(), "All treasure pictures mapped");
        yield return LookAtDetail("treasure");
        book.ClosePage();
        DepositRelics();
        Require(book.OpenPage(0),"Reopen inventory after offering");
        yield return new WaitForSecondsRealtime(.25f);
        Require(book.Examine("sun disk","Relic","Offered") && State.Has("rope") && !State.Has("sun disk"),
            "Offered item stays listed and releases its slot");
        yield return LookAtDetail("offered");
        book.ClosePage();
        State.inventory.RemoveAll(id=> id != "lamp");
        State.banked.Clear();
        RefreshWorld();
        Hud.Hidden = true;
    }

    IEnumerator CheckHandles()
    {
        var bank = View.levers;
        var origin = bank.transform.position;
        var stand = origin + bank.transform.forward*2.63f;
        void Point(int i)
        {
            var shape = bank.handles[i].Shape;
            WatchFrom(stand,shape.bounds.center);
        }
        int At(int i) => System.Array.IndexOf(bank.Puzzle.options,bank.Puzzle.answer[i]);
        Hud.Hidden = false;
        WatchFrom(origin - bank.transform.forward*2.7f,origin+Vector3.up*.77f);
        yield return LookAtDetail("handles");
        foreach (string label in new [] {"WEST", "MIDDLE", "EAST"})
        {
            int faces = 0;
            foreach(var part in bank.GetComponentsInChildren<Transform>())
                if (part.name == "Model label_" + label && part.GetComponentInChildren<Renderer>()) ++faces;
            Require(faces == 2, label + " appears on both sides");
        }
        for(int step=0;step<3;step++)
        {
            int pick = At(step);
            Point(pick);
            yield return new WaitForSeconds(.44f);
            Require(Player.Target==bank.handles[pick],"Can target " + bank.Puzzle.options[pick]);
            if (step==0) yield return LookAtDetail("before-pull");
            Interact(Player.Target);
            yield return new WaitForSeconds(.34f);
            Require(!Paused && bank.Progress==step+1,"Handle moves during gameplay");
            if (step!=1) yield return LookAtDetail("lever-"+step);
        }
        Require(State.flags.Contains(bank.Puzzle.flag),"Lever door opens");
        Hud.Hidden = true;
    }

    IEnumerator CheckOfferings()
    {
        for(int number=1;number<=6;number++)
        {
            if (number!=1)
            {
                LoadLevel(number);
                yield return new WaitForSeconds(.28f);
                foreach (var foe in Mummy.All.ToArray()) if (foe) foe.gameObject.SetActive(false);
                View.root.GetComponent<ScarabRoaming>().enabled = false;
            }
            int jackals = 0, crocs = 0;
            foreach (var part in View.root.GetComponentsInChildren<Transform>(true))
            {
                if (!part.parent) continue;
                if (part.parent.name == "decor_anubis" && part.name == "Model Sanctum/Guardian") ++jackals;
                if (part.parent.name == "decor_ammit" && part.name == "Model decor_ammit") ++crocs;
            }
            Require(jackals<=1 && crocs<=1, "Limit free-standing animal statues on floor "+number);
            Debug.Log($"[Review] Floor {number} has {jackals} jackal and {crocs} Ammit in normal rooms");
            Require(View.offerings.Count==3 && View.offerings.TrueForAll(o=>!o.Lit), "Three unlit figures on floor "+number);
            for(int i=2;i>=0;--i)
            {
                var seal = View.offerings[i];
                Require(SatchelArt.Has(seal.Item) && seal.Item == Level.relics[i],"Relic matches the book");
                if (i==2 && number==1)
                {
                    var place = seal.Frame.position;
                    WatchFrom(new Vector3(place.x,WorldBuilder.Center(LevelLoader.FindRoom(Level,"gate")).y,place.z)
                        + seal.Frame.forward*2.15f,place);
                    yield return LookAtDetail("dormant");
                }
                Require(TakeItem(seal.Item),"Pick up "+seal.Item);
                DepositRelics();
                Require(seal.Lit && View.offerings.FindAll(o=>o.Lit).Count==3-i,"Light only the matching figure");
                if(number==1 && i==2) yield return LookAtDetail("lit");
            }
            if (number==6)
            {
                var seal = View.offerings[1];
                var stand = seal.Frame.position + seal.Frame.forward*5;
                stand.y = WorldBuilder.Center(LevelLoader.FindRoom(Level,"gate")).y;
                WatchFrom(stand,seal.Frame.position-Vector3.up*.8f);
                yield return LookAtDetail("throne");
            }
        }
        bool heard = State.heardRa;
        Require(SaveNow() && ContinueGame() && View.offerings.TrueForAll(o=>o.Lit), "Restore all three offerings");
        Require(State.heardRa == heard, "Ra greeting state survives save and continue");
    }

    IEnumerator CheckStatues()
    {
        var centre = WorldBuilder.Center(Level.rooms[0]);
        foreach (string id in new [] { "Sanctum/Guardian", "decor_ammit" })
        {
            bool guardian = id == "Sanctum/Guardian";
            var statue = Models.Spawn(id, View.root.transform, centre + Vector3.forward*.88f, 1, 151);
            Require(statue && statue.GetComponentInChildren<Renderer>(), "Museum figure " + id);
            float normal = Player.view.fieldOfView;
            Player.view.fieldOfView = 43;
            WatchFrom(centre+Vector3.back*2.18f,statue.transform.position+Vector3.up*(guardian ? 1.01f:.64f));
            yield return LookAtDetail(guardian ? "jackal":"ammit");
            var target = statue.transform.position + statue.transform.forward * (guardian ? .36f:.5f);
            WatchFrom(centre+Vector3.back*.91f,target+Vector3.up*(guardian ? 1.46f:.88f));
            yield return LookAtDetail(guardian ? "ears":"scales");
            if (guardian)
            {
                WatchFrom(centre+Vector3.back*.93f,target+Vector3.up*.14f);
                yield return LookAtDetail("inlay");
            }
            Player.view.fieldOfView = normal;
            Destroy(statue);
            yield return null;
        }
    }

    IEnumerator CheckPottery()
    {
        var jars = new Dictionary<Texture,Transform>();
        var all = new List<Transform>();
        foreach (var item in View.root.GetComponentsInChildren<Breakable>())
        {
            if (!item.jar) continue;
            var body = item.GetComponentInChildren<MeshRenderer>();
            Texture design = body ? body.sharedMaterial.GetTexture("_BaseColorMap") : null;
            Require(design && design.width >= 700 && item.GetComponent<Collider>(), "Breakable painted jar");
            foreach (Transform adjacent in all)
                if ((adjacent.position - item.transform.position).sqrMagnitude < 2.25f)
                    Require(adjacent.GetComponentInChildren<MeshRenderer>().sharedMaterial != body.sharedMaterial,
                        "Consecutive designs differ");
            all.Add(item.transform);
            jars[design] = item.transform;
        }
        Require(jars.Count == 12, "All museum designs on the floor, found " + jars.Count);
        // Line up existing breakables within the camp for a close inspection.
        var centre = WorldBuilder.Center(Level.rooms[0]);
        var gallery = new List<Transform>(jars.Values);
        var originals = new List<Vector3>();
        var turns = new List<Quaternion>();
        for (int row = 0; row < 4; ++row)
        {
            for (int i=0;i<3;++i)
            {
                var vessel = gallery[3*row+i];
                originals.Add(vessel.position);
                turns.Add(vessel.rotation);
                Quaternion face = Quaternion.Euler(0,180 + (i-1)*13,0);
                var child = vessel.GetComponentInChildren<MeshRenderer>().transform;
                vessel.SetPositionAndRotation(centre + Vector3.right * ((i-1)*1.05f) + Vector3.forward * 1.3f,
                    face * Quaternion.Inverse(child.localRotation));
            }
            WatchFrom(centre+Vector3.back*1.35f,centre+Vector3.forward*1.3f+Vector3.up*.47f);
            float normal = Player.view.fieldOfView;
            Player.view.fieldOfView = 40;
            yield return LookAtDetail("clay-" + row);
            Player.view.fieldOfView = normal;
            for(int i=3*row; i<3*row+3;++i) gallery[i].SetPositionAndRotation(originals[i],turns[i]);
        }
        var sealedJar = all.Find(x=> x.GetComponent<Breakable>().holds=="ankh");
        Require(sealedJar, "Ankh still sealed in pottery");
        sealedJar.position = centre + Vector3.forward*.88f;
        WatchFrom(centre+Vector3.back*.88f, sealedJar.position+Vector3.up*.31f);
        yield return LookAtDetail("clay-detail");
        Require(sealedJar.GetComponent<Breakable>().Hit(Player.transform.position), "Break the jar");
        yield return LookAtDetail("fragments",.18f);
        yield return null;
        Require(!sealedJar, "Spent jar disappears");
    }
}
#endif
