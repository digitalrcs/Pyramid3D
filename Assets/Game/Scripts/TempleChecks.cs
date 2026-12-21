#if PYRAMID_QA
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class GameController
{
    IEnumerator CheckWitnesses()
    {
        Require(StartExpedition(1),"Witness expedition");
        LoadLevel(3);
        yield return new WaitForSeconds(.65f);
        WitnessHall Site()=>View.root.GetComponentInChildren<WitnessHall>();
        Require(Site() && !Site().Cache.activeSelf,"Cache concealed before alignment");
        ApplyRemoteFlag("north-open");
        yield return new WaitForSeconds(1.5f);
        Require(Site().Cache.activeInHierarchy,"Cache appears on alignment");
        int coins=State.purse;
        PickUp(Site().Cache.GetComponent<Interactable>());
        yield return null;
        Require(State.purse==coins+Shop.ChestCoins,"One chest award");
        Require(SaveNow() && ContinueGame(),"Save opened cache");
        yield return new WaitForSeconds(1.6f);
        Require(!Site().Cache && State.purse==coins+Shop.ChestCoins,"No duplicate cache after reload");
        LoadLevel(4);
        yield return new WaitForSeconds(.65f);
        Require(Site().Echo && !Site().Echo.gameObject.activeSelf,"Echo dormant");
        ApplyRemoteFlag("west-open");
        yield return null;
        yield return null;
        var echo=Site().Echo;
        Require(echo && echo.gameObject.activeInHierarchy,"Bell releases echo");
        echo.TakeHit(100000,echo.transform.position+Vector3.forward,true);
        Require(echo.IsDead,"Echo can be defeated");
        Require(SaveNow() && ContinueGame(),"Save echo defeat");
        yield return new WaitForSeconds(.85f);
        Require(!Site().Echo || !Site().Echo.gameObject.activeSelf,"Echo remains gone");
        LoadLevel(5);
        yield return new WaitForSeconds(.75f);
        Mummy Judge()=>Mummy.All.Find(e=>e && e.DisplayName=="Stone Judge");
        var judge=Judge();
        Require(judge && !judge.IsHunting,"Seated judge");
        var seats=Site().transform;
        Require(seats.childCount==3 && Mummy.All.FindAll(e=>e && e.DisplayName=="Stone Judge").Count==1,
            "Three thrones and a single living witness");
        Require(seats.GetChild(0).Find("Model witness_blue") && seats.GetChild(2).Find("Model witness_atef"),
            "Crowned stone witnesses flank the judge");
        var seat=seats.GetChild(1);
        var shrine=Array.Find(View.root.GetComponentsInChildren<Shrine>(),
            a=>(a.transform.position-seats.position).sqrMagnitude<100);
        Require(shrine && shrine.transform.position.x < seats.position.x - 2 &&
            Vector3.Distance(shrine.transform.position,seat.position)>7, "Shrine is across the aisle from the court");
        Physics.SyncTransforms();
        var pedestal = Physics.OverlapBox(shrine.transform.position+Vector3.up*.36f, new Vector3(.625f,.325f,.625f),
            Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Require(Array.TrueForAll(pedestal, c => c.transform.IsChildOf(shrine.transform) || c is CharacterController),
            "Checkpoint base clears coffins and supplies");
        var arrival = shrine.RevivalPoint;
        Require(!Physics.CheckCapsule(arrival+Vector3.up*.2f,arrival+Vector3.up*1.45f,.39f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Full standing room after revival");
        var body=judge.GetComponentInChildren<CharacterAnimation>();
        Require(body && body.Has("concede") && body.Has("withdraw") && body.Has("sit"),"Judge has a bow and a return pose");
        bool StoneAt(Transform chair)
        {
            var statue=chair.Find("Model anim_judge");
            return statue && statue.gameObject.activeInHierarchy && statue.GetComponent<BoxCollider>() &&
                !statue.GetComponentInChildren<Animation>().enabled && !statue.GetComponentInParent<Mummy>();
        }
        if(RunOptions.Has("-filmjudge"))
        {
            int rate=Time.captureFramerate;
            var start=judge.transform.position;
            var forward=judge.transform.forward;
            var right=judge.transform.right;
            try
            {
                Time.captureFramerate=30;
                Hud.Hidden=true;
                PlayerController.LookEnabled=false;
                Mummy.Frozen=true;
                State.lampOn=true;
                DevConsole.God=true;
                // Keep this inspection clear of passing enemies and a full-screen codex tip.
                foreach (var other in Mummy.All.ToArray())
                    if (other && other != judge) other.gameObject.SetActive(false);
                Player.TeleportTo(start+forward*5.1f-right*.17f+Vector3.up*.08f);
                State.purse=Shop.ChestCoins;
                int reserve=State.ammo.shotgun;
                Shop.Buy(this,"shotgun");
                Shop.Buy(this,"shells");
                Require(State.weapon=="shotgun" && State.ammo.shotgun==reserve+4 && State.purse==0, "One chest buys the loadout");
                int wonAt=0;
                bool bowed=false, withdrew=false;
                for(int i=-24;i<720;i++)
                {
                    if(i==48)Mummy.Frozen=false;
                    if(i==168) Require(!judge.OnSeat && judge.IsHunting,"Judge film includes the completed rise");
                    if(i>=190 && wonAt==0 && (i-190)%32==0)
                    {
                        Require(Player.TryFireGun(State),"Fire the purchased weapon");
                        if(judge.IsDead) wonAt=i;
                    }
                    withdrew |= body && body.Current=="withdraw";
                    bowed |= body && body.Current=="concede";
                    float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(84,143,i));
                    if (wonAt>0) t*=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(wonAt+86,wonAt+159,i));
                    var aim=start+Vector3.up*(1.54f+.34f*t)-Player.transform.position-Vector3.up*1.65f;
                    Player.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(aim,Vector3.up));
                    Player.Pitch=-Mathf.Asin(aim.normalized.y)*Mathf.Rad2Deg;
                    if(i>=0)ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(RunOptions.DataRoot,$"judge-{i:000}.png"));
                    yield return null;
                    if(wonAt>0 && i>wonAt+292)break;
                }
                Debug.Log($"[Witness] Defeat frame {wonAt}. Stepped back {withdrew}. Bowed {bowed}.");
                Require(wonAt>0 && bowed && !Judge() && StoneAt(seat),"Judge film ends with a seated statue");
            }
            finally
            {
                Time.captureFramerate=rate;
                Hud.Hidden=false;
                Mummy.Frozen=false;
                DevConsole.God=false;
            }
            yield break;
        }
        Player.TeleportTo(judge.transform.position+judge.transform.forward*3.4f);
        yield return new WaitForSeconds(.7f);
        Require(judge.IsHunting && judge.OnSeat,"Warning before pursuit");
        yield return new WaitForSeconds(3.2f);
        Require(!judge.OnSeat,"Stands before attacking");
        Require(seats.GetChild(0).Find("Model witness_blue").gameObject.activeInHierarchy &&
            seats.GetChild(2).Find("Model witness_atef").gameObject.activeInHierarchy,"Flanking judges remain seated");
        int score=State.score;
        judge.TakeHit(100000,Player.transform.position,true,"shotgun");
        float deadline=Time.time+2.5f;
        while (body.Current!="concede" && Time.time<deadline) yield return null;
        yield return new WaitForSeconds(.22f);
        Require(judge.IsDead && !judge.GetComponent<CharacterController>().enabled &&
            body.Current=="concede","Judge stops fighting and bows");
        judge.TakeHit(100000,Player.transform.position,true,"shotgun");
        Require(State.score==score+40,"Judge awards credit exactly once");
        Require(SaveNow() && ContinueGame(),"Save mid-bow and reload");
        yield return new WaitForSeconds(.8f);
        Require(!Judge() && StoneAt(Site().transform.GetChild(1)) && State.score==score+40,
            "Interrupted return restores a harmless statue without awarding credit again");
        LoadLevel(5);
        yield return new WaitForSeconds(.8f);
        judge=Judge();
        Require(judge && judge.OnSeat,"Fresh court for uninterrupted return");
        seat=Site().transform.GetChild(1);
        body=judge.GetComponentInChildren<CharacterAnimation>();
        DevConsole.God=true;
        Player.TeleportTo(seat.position+seat.forward*4.8f);
        yield return new WaitForSeconds(5.1f);
        Require(!judge.OnSeat && Vector3.Distance(seat.position,judge.transform.position)>.5f,"Judge gives chase");
        judge.TakeHit(100000,Player.transform.position,true,"shotgun");
        bool walking=false,sitting=false;
        float end=Time.time+12;
        while(judge && Time.time<end)
        {
            walking |= body.Current=="walk";
            sitting |= body.Current=="sit";
            yield return null;
        }
        Require(walking && sitting && !Judge() && StoneAt(seat),"Judge walks home, sits and returns to stone");
        Require(SaveNow() && ContinueGame(),"Save and reload the quiet court");
        yield return new WaitForSeconds(.8f);
        Require(!Judge() && StoneAt(Site().transform.GetChild(1)), "The statue stays seated");
        DevConsole.God=false;
        Require(StartExpedition(1,true),"Peaceful court");
        LoadLevel(5);
        yield return new WaitForSeconds(.8f);
        Require(!Judge() && StoneAt(Site().transform.GetChild(1)), "Peaceful mode has three inert judges");
    }


    IEnumerator CheckTemple()
    {
        Require(Profiles.Create("Malachite") && StartExpedition(1,true),"Start a temple inspection");
        PlayerController.LookEnabled = false;
        yield return new WaitForSeconds(.65f);
        string chapter = RunOptions.Value("-section");
        Require(chapter is "" or "art" or "lighting" or "water" or "grotto" or "summit" or "witnesses" or "combat" or "shop","Temple inspection section");
        if (chapter is "" or "art") yield return CheckWorks();
        if (chapter is "" or "lighting") { CheckStoreLayout(); yield return CheckLighting(); }
        if (chapter is "" or "water") yield return CheckShallows();
        if (chapter is "" or "grotto") yield return CheckGrotto();
        if (chapter is "" or "summit") yield return CheckSummit();
        if (chapter is "" or "shop") yield return CheckCopper();
        // These scenarios travel between floors. The layout checks above
        // require the original, untouched Level 1 expedition.
        if (chapter is "" or "combat") yield return CheckCombatArt();
        if (chapter is "" or "witnesses") yield return CheckWitnesses();
    }

    IEnumerator Observe(string shot, float settle=.65f)
    {
        if (!RunOptions.Has("-capturechecks")) yield break;
        yield return new WaitForSecondsRealtime(settle);
        ReviewFrame(shot);
        yield return new WaitForSecondsRealtime(RunOptions.Has("-tour") ? 4.2f : .28f);
    }

    // A test-only alcove for close inspection of the imported meshes in the
    // Windows renderer. All furnishings and pickups keep their real scale.
    IEnumerator CheckWorks()
    {
        var oldMask = Player.view.cullingMask;
        var oldFov = Player.view.fieldOfView;
        var oldHud = Hud.Hidden;
        Player.view.cullingMask &= ~(1<<PlayerController.CarriedLayer);
        Player.view.fieldOfView = 43f;
        Hud.Hidden = true;
        var centre = new Vector3(482,0,0);
        var stage = Shapes.Root("Inspection alcove", null, centre).transform;
        var display = Shapes.Root("Platform",stage,Vector3.zero).transform;
        void Slab(Transform holder, Vector3 pos, Vector3 size, Material mat, bool collision=false)
        {
            Shapes.Part(PrimitiveType.Cube,"Stone",holder,pos,size,mat,collision);
        }
        void Lit(Vector3 pos, Color colour, float power, bool shadow=false)
        {
            Atmosphere.PointLight(Shapes.Root("Light",stage,pos),colour,11,power,shadow);
        }
        void Stand(float h, float w, float d)
        {
            Slab(display,new Vector3(0,h*.5f-.04f,0),new Vector3(w-.08f,h-.08f,d-.06f),Art.DarkStone());
            Slab(display,new Vector3(0,h-.06f,0),new Vector3(w,.025f,d),Art.Gold());
            Slab(display,new Vector3(0,h-.025f,0),new Vector3(w+.032f,.05f,d+.03f),Art.Named("royal_basalt"));
        }
        void Place(string name, float x=0, float z=0, float yaw=0, float h=0, bool pickup=false)
        {
            GameObject obj = pickup ? Shapes.ItemModel(name,display) : Models.Spawn(name,display,Vector3.zero);
            Require(obj,"Loaded "+name);
            // Spinning coins use a central pivot. The rest stand on their base.
            float pivot = name.StartsWith("gold coin ") ? .145f : 0;
            obj.transform.localPosition = new Vector3(x,h+pivot,z);
            obj.transform.localEulerAngles = Vector3.up*yaw;
            var parts = obj.GetComponentsInChildren<MeshFilter>();
            Require(parts.Length==1 && parts[0].sharedMesh && parts[0].sharedMesh.vertexCount>200,"Sculpted "+name);
            var piece=parts[0].GetComponent<Renderer>();
            var mats=piece.sharedMaterials;
            var b=piece.bounds;
            Require(mats.Length>=3 && mats.Length<=15 && Array.TrueForAll(mats,m=>m && m.shader.isSupported),
                "Working HDRP slots for "+name);
            Require(Mathf.Abs(b.min.y-h)<.023f && b.size.y>.25f && b.size.y<3.2f,"Base and height of "+name+" "+b);
            Debug.Log("[Sculpture] "+name+" "+(b.center-centre).ToString("F3")+" "+b.size.ToString("F3")+" "+mats.Length+" slots");
        }
        void Frame(float range,float target, float orbit=0)
        {
            Physics.SyncTransforms();
            WatchFrom(centre+new Vector3(orbit,0,range),centre+Vector3.up*target);
        }
        void Clear()
        {
            display.gameObject.SetActive(false);
            Destroy(display.gameObject);
            display = Shapes.Root("Platform",stage,Vector3.zero).transform;
        }
        Slab(stage,Vector3.down*.17f,new Vector3(24,.34f,24),Art.Floor(Vector2.one*6),true);
        Slab(stage,new Vector3(0,3,-2.79f),new Vector3(18,6,.4f),Art.Carving("RoughBlocks",new Vector2(4,1.7f)));
        for (int i=-4; i<=4; ++i)
            if (i!=0)
            {
                Slab(stage,new Vector3(i*2.42f,3,-2.46f),new Vector3(.68f,6,.56f),Art.Carving("Ashlar",new Vector2(.37f,1.81f)));
                Slab(stage,new Vector3(i*2.42f,.36f,-2.42f),new Vector3(.79f,.72f,.7f),Art.DarkStone());
                Slab(stage,new Vector3(i*2.42f,.73f,-2.42f),new Vector3(.8f,.04f,.72f),Art.Gold());
            }
        Lit(new Vector3(-2.4f,3.2f,1.85f),new Color(1,.846f,.698f),5.75f,true);
        Lit(new Vector3(2.74f,2.72f,2.15f),new Color(.68f,.85f,1f),3.87f);
        Lit(new Vector3(1.1f,2.64f,-1.58f),new Color(1,.63f,.29f),1.1f,true);
        Lit(new Vector3(.3f,1.75f,2.13f),new Color(1,.93f,.85f),1.56f);
        Frame(3.89f,.94f,.64f);
        Place("decor_bastet",-.12f,.05f,23);
        Place("decor_papyrus",-1.31f,-.66f,29);
        Place("decor_chest",1.22f,-.068f,-20);
        yield return Observe("bronze-guardian",1.3f);
        Clear();
        Stand(.57f,1.79f,.88f);
        Place("decor_canopic",0,0,0,.57f);
        Frame(1.8f,1.035f,.18f);
        yield return Observe("four-sons");
        Clear();
        Place("decor_offering");
        Frame(2.68f,.686f,-.89f);
        yield return Observe("offerings");
        Clear();
        Place("decor_boat");
        Frame(3.07f,.75f,.48f);
        yield return Observe("solar-barque");
        Clear();
        Place("decor_ruin",0,0,-12);
        Frame(3.13f,.58f,-.46f);
        yield return Observe("fallen-column");
        Clear();
        Place("Sanctum/Drum",-1.48f,.23f);
        Place("Sanctum/Stump",1.86f,-.65f);
        Frame(5.51f,1.34f);
        yield return Observe("column-cover");
        Clear();
        Stand(.745f,1.98f,.86f);
        Place("magic armor",.18f,0,-11,.745f,true);
        Place("golden idol",-.546f,0,32,.745f,true);
        Frame(1.60f,1.095f,-.25f);
        yield return Observe("corselet");
        Clear();
        Stand(.81f,1.68f,1.21f);
        Place("decor_treasure",0,0,0,.81f);
        Frame(1.59f,.968f,.43f);
        yield return Observe("hoard");
        Clear();
        Stand(.87f,1.96f,.91f);
        for(int i=1;i<=5;i++) Place("gold coin "+i,(i-3)*.349f,0,(3-i)*7,.87f,true);
        Frame(1.57f,.996f);
        yield return Observe("coin-strikes");
        Clear();
        Stand(.8f,1.58f,.85f);
        Place("canopic_jar",-.29f,0,20,.8f);
        Place("sun disk",.26f,0,-11,.8f,true);
        Frame(1.22f,1.132f);
        yield return Observe("sun-and-jar");
        Player.view.cullingMask=oldMask;
        Player.view.fieldOfView=oldFov;
        Hud.Hidden=oldHud;
        Player.TeleportTo(View.playerStart);
        Destroy(stage.gameObject);
        yield return null;
    }

    IEnumerator CheckCopper()
    {
        Require(StartExpedition(1,true),"Trader expedition");
        yield return new WaitForSeconds(.18f);
        var coin=Pickup("gold coin 1");
        Require(coin && PromptFor(coin).Contains("+10 copper") && State.purse==0 && State.coins==0,
            "Rate at the pickup");
        int key=NetIds.IdOf(coin.gameObject);
        Interact(coin);
        Require(State.coins==1 && State.purse==10,"Gold coin credits copper");
        TakeItem("silver deben");
        Require(State.coins==1 && State.purse==13 && Shop.CoinsFound(State)==13,"Gold plus silver");
        for(int i=0;i<6;i++) TakeItem("copper deben");
        GiveWeapon("bow");
        int arrows=State.arrows;
        Shop.Buy(this,"arrows");
        Require(State.purse==19 && State.arrows==arrows && State.coins==1 && Shop.LastSale.Contains("1 more"),"One copper short keeps full purse");
        TakeItem("copper deben");
        Shop.Buy(this,"arrows");
        Require(State.purse==0 && State.arrows==arrows+10 && State.coins==1,"Exact copper buys ten arrows");
        Require(SaveNow() && ContinueGame(),"Save spent purse");
        yield return new WaitForSeconds(.33f);
        Require(State.coins==1 && State.purse==0 && NetIds.Taken.Count+SaveGame.Personal.Count>0 &&
            (!NetIds.Find(key)||!NetIds.Find(key).activeSelf),"No second payout or gold respawn");
        Take("gold coin 2");
        Require(State.purse==10 && State.coins==2,"A different gold coin remains collectible");
        for (int i=3;i<=5;i++) Take("gold coin "+i);
        Take("coin chest");
        var trader=Interactable.Active.Find(o=>o.kind==InteractKind.Shop);
        Require(trader && State.purse==100,"Trader stock and change");
        Interact(trader);
        yield return Observe("copper-prices",.24f);
        Require(!ShoppingForWeapons && Stock==Shop.Goods,"Supplies shelf");
        ChangeShelf();
        yield return Observe("copper-armoury",.24f);
        Require(ShoppingForWeapons && Stock==Shop.Armoury,"Weapons shelf");
        Shop.Buy(this,"khopesh");
        Require(State.purse==55 && State.coins==5 && State.weapons.Contains("khopesh"),"Gold count survives a purchase");
        ShopOpen=false;
        Debug.Log("[Temple] Copper paid exactly, spent balance and five gold discoveries retained");
    }

    void PreviewTravel(string destination,Vector3 point)
    {
        var console=GetComponent<DevConsole>();
        bool unlocked=DevConsole.Unlocked;
        DevConsole.Unlocked=true;
        console.StageCheck("tp "+destination);
        console.SubmitCheck();
        DevConsole.Unlocked=unlocked;
        Require(State.cheated && (Player.transform.position-point).magnitude<.22f,"Developer travel to "+destination);
    }

    IEnumerator CheckSummit()
    {
        Require(StartExpedition(1,true),"Quiet climb");
        int preferred=0;
        var level=LevelLoader.Load(6);
        for(int i=0; i<64; i++)
        {
            int seed=Layout.FloorSeed(level,i*6199);
            Layout.Plan(level,seed);
            var plans=Secrets.Plan(level,seed);
            var p=plans.Find(v=>v.kind=="summit");
            Require(p!=null && !p.Hidden && !p.inCorridor && plans.Exists(v=>v.kind=="dungeon") &&
                plans.FindAll(v=>v.Hidden).Count==4,"Summit retains existing vaults seed "+seed);
            if(p.room=="x-chamber") preferred++;
        }
        Debug.Log("[Temple] Chamber of the Rising Sun leads to summit "+preferred+"/64 layouts");
        Take("lamp");
        LoadLevel(6);
        PlayerController.LookEnabled=false;
        Hud.Hidden=true;
        State.lampOn=true;
        yield return new WaitForSeconds(.6f);
        var hill=View.summit;
        Require(hill && hill.Vista && !hill.Vista.gameObject.activeSelf,"Summit does not render at camp");
        var body=Player.GetComponent<CharacterController>();
        var camera=Player.view;
        float oldClip=camera.farClipPlane;
        var room=hill.Room;
        var centre=hill.Centre;
        var forward=room.forward;
        var right=room.right;
        var frame=hill.transform;
        Debug.Log("[Temple] Summit from "+hill.Approach+" to "+centre);
        void Walk(float sign)
        {
            Vector3 start=sign>0 ? hill.Start-forward : centre;
            Player.TeleportTo(start+Vector3.up*.09f);
            body.Move(Vector3.down*.22f);
            int count=0;
            Vector3 to=sign>0 ? centre : hill.Start-forward;
            float remaining=(to-Player.transform.position).magnitude;
            while(remaining>.1f && count++<1080)
            {
                body.Move(forward*(sign*.079f)+Vector3.down*.046f);
                remaining=(to-Player.transform.position).magnitude;
            }
            Require(remaining<.3f,"Unobstructed climb "+sign+" at "+frame.InverseTransformPoint(Player.transform.position)+" remaining "+remaining);
        }
        for(float z=1.244f; z<GoldenSummit.Threshold; z+=.9f)
        {
            var at=frame.TransformPoint(new Vector3(0,GoldenSummit.Tread(z),z));
            Require(Physics.Raycast(at+Vector3.up*.9f,Vector3.down,out var floor,1.4f,~0,QueryTriggerInteraction.Ignore)
                && Mathf.Abs(floor.point.y-at.y)<.31f,"Continuous summit stair "+z);
        }
        Walk(1);
        yield return null;
        yield return null;
        Require(hill.Revealed && hill.Vista.gameObject.activeSelf && camera.farClipPlane>600,"Reach the open sky");
        var score = GetComponent<Music>();
        if (!Sound.Muted)
        {
            for (int i = 0; i < 60 && !(score.Summit && score.Summit.isPlaying && score.Summit.volume > 0); ++i)
                yield return new WaitForSecondsRealtime(.1f);
            Require(score.Summit && score.Summit.isPlaying && score.Summit.loop &&
                score.Summit.clip.name == "pyramid_summit_loop" && score.Summit.volume > 0,
                "Summit plays the dedicated loop at the top");
        }
        var dunes=hill.Vista.transform.Find("Model intro_dunes");
        float sand=dunes.GetComponentInChildren<Renderer>().bounds.min.y;
        // Walking alone cannot detect decorative sand hiding the stairs.
        foreach(var surface in dunes.GetComponentsInChildren<MeshFilter>())
        {
            var probe=surface.gameObject.AddComponent<MeshCollider>();
            probe.sharedMesh=surface.sharedMesh;
            Physics.SyncTransforms();
            try
            {
                foreach(float x in new[]{-1.35f,0,1.35f})
                for(int flight=0;flight<GoldenSummit.Flights;flight++)
                for(int step=-1;step<GoldenSummit.Steps;step++)
                {
                    float z=GoldenSummit.First+flight*(GoldenSummit.Steps*GoldenSummit.Run+GoldenSummit.Landing)
                        +(step<0 ? -.5f*GoldenSummit.Landing : (step+.5f)*GoldenSummit.Run);
                    var foot=frame.TransformPoint(new Vector3(x,GoldenSummit.Tread(z),z));
                    Require(!probe.Raycast(new Ray(foot+Vector3.up*4.8f,Vector3.down),out _,4.9f),
                        $"Clear descent at flight {flight}, step {step}, x {x}");
                }
            }
            finally { probe.enabled=false; Destroy(probe); }
        }
        foreach(var chamber in Level.rooms)
            Require(sand>chamber.floor+chamber.height+.5f,"Dunes clear "+chamber.id+" at "+sand);
        var pivot=camera.transform.Find("Weapon pivot");
        foreach (var target in Interactable.Active)
            Require(!hill.Contains(target.transform.position)||target.kind==InteractKind.Torch,"No items at the summit "+target);
        Require(View.root.GetComponent<ScarabRoaming>().Sanctuary(centre),"No wandering enemies");
        var flames=new List<WallTorch>();
        foreach(var fire in View.torches) if(fire.Flag.StartsWith("torch-summit-"))
        {
            Require(!fire.Lit && AimFromFloor(fire.GetComponent<Interactable>()),"Unlit, reachable "+fire.Flag);
            if(fire.transform.IsChildOf(room)) flames.Add(fire);
        }
        Require(flames.Count==8, "Full set of summit torches");
        foreach(var dir in new[]{forward,right,-right})
        {
            Player.TeleportTo(centre+Vector3.up*.12f);
            for(int i=0;i<109;i++) body.Move(dir*.1f-Vector3.up*.036f);
            float reach=Vector3.Dot(Player.transform.position-centre,dir);
            Require(reach>5.4f && reach<6.5f,"Approach sill safely "+reach);
        }
        State.lampOn=false;
        WatchFrom(centre-forward*5.24f,centre+Vector3.up*3.65f);
        yield return Observe("summit-arrival",1.2f);
        PreviewTravel("summit",centre+forward*5.94f);
        Require(LocationName=="Golden Summit","Location at the sill");
        yield return Observe("summit-camp",.82f);
        yield return new WaitForSeconds(.52f);
        yield return new WaitForEndOfFrame();
        Require(hill.LookingOutside(camera.transform) && pivot.localPosition.y<-.9f,"Lower hands over the camp");
        WatchFrom(centre+forward*6f-right*1.15f,centre+forward*34f-Vector3.up*10.4f);
        yield return Observe("summit-dunes");
        var mouse = InputSystem.AddDevice<Mouse>();
        string weapon = State.weapon;
        try
        {
            State.weapon="pistol";
            yield return new WaitForSeconds(.25f);
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));
            yield return new WaitForSeconds(.47f);
            yield return new WaitForEndOfFrame();
            Require(Player.Aiming && pivot.localPosition.y>-.72f,"Raise weapon at a window");
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return new WaitForSeconds(.59f);
            yield return new WaitForEndOfFrame();
            Require(!Player.Aiming && pivot.localPosition.y<-.9f,"Lower gun for a clear view");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            State.weapon=weapon;
        }
        WatchFrom(centre+right*5.34f,centre+right*31f+forward*7f-Vector3.up*.86f);
        yield return Observe("summit-east");
        WatchFrom(centre-right*4.75f,centre-right*31f+forward*2f+Vector3.up*3.66f);
        yield return Observe("summit-west");
        State.lampOn=true;
        foreach(var fire in flames)
        {
            var use=fire.GetComponent<Interactable>();
            Require(AimFromFloor(use),"Line of sight to sconce");
            Interact(use);
            Require(fire.Lit,"Lamp lights "+fire.Flag);
        }
        State.lampOn=false;
        WatchFrom(centre+right*3.77f-forward*3.92f,centre+forward*3f-right*1.24f+Vector3.up*3.5f);
        yield return Observe("summit-gold",.98f);
        yield return new WaitForSeconds(.27f);
        yield return new WaitForEndOfFrame();
        Require(!hill.LookingOutside(camera.transform) && pivot.localPosition.y>-.9f,"Arms return quickly in the chamber");
        if (RunOptions.Has("-outlook")) yield return RecordOutlook(hill);
        WatchFrom(centre+forward*3.14f,centre-forward*5f+Vector3.up*4.39f);
        yield return Observe("summit-return");
        if(RunOptions.Has("-capturechecks"))
        {
            foreach(float below in new[]{4f,12f,16f,19.2f,24f,44f})
            {
                float z=GoldenSummit.Threshold-below;
                var foot=frame.TransformPoint(new Vector3(0,GoldenSummit.Tread(z),z));
                WatchFrom(foot,foot-forward*4f-Vector3.up*1.7f);
                yield return Observe("summit-down-"+Mathf.RoundToInt(below));
            }
        }
        if (!Sound.Muted)
        {
            var z = GoldenSummit.Threshold - 2f;
            Player.TeleportTo(frame.TransformPoint(new Vector3(0, GoldenSummit.Tread(z) + .08f, z)));
            yield return null;
            yield return null;
            Require(hill.Contains(Player.transform.position) && !score.Summit.isPlaying,
                "Summit loop stops on the stair");
        }
        Walk(-1);
        yield return null;
        yield return null;
        Require(!score.Summit || !score.Summit.isPlaying,"No summit music below");
        Require(!hill.Vista.gameObject.activeSelf && camera.farClipPlane==oldClip,"Outdoor view shuts down on return");
        Require(SaveNow() && ContinueGame(),"Summit round trip saves");
        yield return new WaitForSeconds(.47f);
        Require(View.summit.Revealed,"Remember summit visit");
        int restored=0;
        foreach(var fire in View.torches) if (fire.transform.IsChildOf(View.summit.Room)&&fire.Lit) restored++;
        Require(restored==8,"Restore summit torches");
        Hud.Hidden=false;
    }

    // A repeatable, real player-camera walk across the room and up to the sill.
    IEnumerator RecordOutlook(GoldenSummit summit)
    {
        int rate=Time.captureFramerate;
        var floor=summit.Centre;
        var walk=summit.Room.forward;
        var body=Player.GetComponent<CharacterController>();
        float location=-4.84f;
        void Look(float t)
        {
            float Ease(float a, float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float yaw=-20f+20f*Ease(.75f,6f)-8f*Ease(5.4f,7.65f)+17f*Ease(7.85f,11.34f)-9f*Ease(11.7f,15.51f);
            Player.transform.rotation=Quaternion.LookRotation(walk)*Quaternion.Euler(0,yaw,0);
            Player.Pitch=-17f+15f*Ease(1.3f,6.4f)+14.4f*Ease(8.1f,12.6f)-4.3f*Ease(13.1f,15.8f);
        }
        try
        {
            Time.captureFramerate=30;
            Player.TeleportTo(floor+location*walk+Vector3.up*.1f);
            Look(0);
            summit.Vista.StartFilm();
            yield return new WaitForSeconds(.8f);
            for(int i=0;i<480;i++)
            {
                float t=i/30f;
                float z=Mathf.SmoothStep(-4.84f,5.95f,Mathf.InverseLerp(.45f,7.35f,t));
                body.Move(walk*(z-location)-.024f*Vector3.up);
                location=z;
                Look(t);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(RunOptions.DataRoot, $"outlook-{i:000}.png"));
                yield return null;
            }
            Require(summit.LookingOutside(Player.view.transform),"Reach the sill for the outlook film");
        }
        finally { Time.captureFramerate=rate; }
    }

    IEnumerator CheckGrotto()
    {
        if (Level.number != 1) LoadLevel(1);
        yield return null;
        var treasury = View.treasury;
        Require(treasury != null && !treasury.Guarded && !treasury.Eels[0] && !treasury.Eels[1],"Peaceful pool");
        var seal = treasury.Seal;
        int found = SecretsFound;
        seal.Open();
        Require(SecretsFound == found + 1,"Peaceful players can open the treasury");
        Require(StartExpedition(1),"Swimming in Adventurer");
        PlayerController.LookEnabled = false;
        Hud.Hidden = true;
        yield return new WaitForSeconds(.55f);
        Take("lamp");
        State.lampOn = true;
        for(int floor=1;floor<=5;floor+=2)
        {
            if (floor>1) LoadLevel(floor);
            yield return new WaitForSeconds(.25f);
            treasury=View.treasury;
            seal=treasury.Seal;
            var pair=treasury.Eels;
            Require(pair[0] && pair[1] && treasury.Guarded && Mummy.All.FindAll(m=>m.Eel!=null).Count==2,
                "Just two eels on floor "+floor);
            var pool=treasury.Pool;
            Transform frame=treasury.Frame;
            var right=frame.right;
            var away=frame.forward;
            var ledge=pool.center-away*3.75f+Vector3.up*2.2f;
            var enemy=pair[0].Eel;
            PreviewTravel("pool",ledge);
            Require(LocationName=="Flooded Grotto","Location on the ledge");
            yield return new WaitForSeconds(.12f);
            Require(!Player.Swimming && !Player.HeadUnderwater,"Dry pool ledge");
            var start=enemy.Head;
            var axis=enemy.Head-enemy.Tail;
            float hp=State.health;
            if(floor==1) yield return Observe("eel-pool");
            yield return new WaitForSeconds(.82f);
            Require(Vector3.Distance(start,enemy.Head)>.24f && (axis-(enemy.Head-enemy.Tail)).magnitude>.055f,
                "Independent head and tail movement");
            Require(pool.Contains(enemy.Head)&&pool.Contains(enemy.Tail)&&State.health>=hp,"Eels stay in water");
            var swimmer=Player.GetComponent<CharacterController>();
            foreach (var eel in pair)
            {
                var hits=eel.GetComponentsInChildren<Collider>();
                Require(hits.Length==8 && Array.TrueForAll(hits,c=>c.enabled &&
                    Physics.GetIgnoreCollision(swimmer,c)), "Eel hit tests never pin a swimmer");
                var bones=eel.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                Require(bones.Length==EelForm.Joints,"Eel rig imported");
                Require(bones[0].GetComponent<CapsuleCollider>().bounds.Contains(eel.Eel.Head),
                    "Skull stays inside the moving head collider");
                for(int j=1;j<bones.Length;j++)
                    Require(pool.Contains(bones[j].position) &&
                        Mathf.Abs(Vector3.Distance(bones[j].position,bones[j-1].position)-EelForm.Link)<.005f,
                        "Swimming link "+j);
            }
            found=SecretsFound;
            seal.Open();
            Require(SecretsFound==found,"Blocked seal, even if hit from distance");
            if(floor==1)
            {
                foreach(var torch in View.torches)
                {
                    if(!torch.Flag.StartsWith("torch-pool-") && !torch.Flag.StartsWith("torch-grotto-")) continue;
                    var target=torch.GetComponent<Interactable>();
                    var centre=target.Shape.bounds.center;
                    var spot=centre-away*1.3f; spot.y=-1.81f;
                    WatchFrom(spot,centre);
                    yield return new WaitForSeconds(.11f);
                    Physics.SyncTransforms();
                    Player.FindTarget();
                    Require(Player.Swimming && Player.Target==target && !torch.Lit,
                        "Surface reach "+torch.Flag+" actual "+Player.Target+" at "+Player.transform.position);
                    Interact(target);
                    Require(torch.Lit,"Light pool lamp");
                }
                State.breath = 15f;
                WatchFrom(pool.center-1.45f*right-.97f*Vector3.up,enemy.Head);
                yield return new WaitForSeconds(.22f);
                Require(Player.Swimming && Player.HeadUnderwater, "Swimmer in the entry pool");
                float until=Time.time+10.5f;
                hp=State.health;
                bool shot=false;
                while (State.health>=hp && Time.time<until)
                {
                    var head=enemy.Head;
                    var tail=enemy.Tail;
                    if(!pool.Contains(head)||!pool.Contains(tail)) Require(false,"Eel left pool");
                    if (!shot && RunOptions.Has("-capturechecks") && Vector3.Distance(head,Player.transform.position+Vector3.up*1.3f) > 1.67f)
                    {
                        Vector3 look=Vector3.Lerp(head,tail,.33f);
                        WatchFrom(Player.transform.position,look);
                        yield return new WaitForSeconds(.10f);
                        ReviewFrame("eel-dive");
                        shot=true;
                    }
                    yield return null;
                }
                Debug.Log("[Temple] Pool patrol HP "+hp+" to "+State.health+", breath "+State.breath);
                Require(State.health<hp && State.breath>1,"An eel bites a submerged explorer before breath runs out");
            }
            pair[0].TakeHit(500,Player.transform.position,false,"fists");
            seal.Open();
            Require(treasury.Guarded && SecretsFound==found,"Only one eel defeated");
            if(floor==1)
            {
                Require(SaveNow() && ContinueGame(),"Saved after first eel");
                yield return new WaitForSeconds(.47f);
                treasury=View.treasury;
                seal=treasury.Seal;
                pair=treasury.Eels;
                Require(treasury.Guarded && !pair[0] && pair[1], "Only the surviving eel is restored");
            }
            {
                // Isolate the line of fire on floor 1, then repeat the shots
                // against the moving eel in both later grottos.
                Mummy.Frozen = floor==1;
                try
                {
                    var head=pair[1].Eel.Head;
                    State.breath=15;
                    Vector3 gunner=pool.center+right*(Vector3.Dot(head-pool.center,right)<0 ? 1.7f : -1.7f);
                    gunner.y=pool.center.y-1.52f;
                    WatchFrom(gunner,head);
                    GiveWeapon("pistol");
                    yield return new WaitForSeconds(.4f);
                    int rounds=State.ammo.pistol;
                    float initial=pair[1].health;
                    for(int shot=1;shot<=2;shot++)
                    {
                        // A diver sinks between shots. Sight through the actual
                        // camera again, wait for an unobstructed shot and fire.
                        bool aligned=false;
                        float limit=Time.time+2.25f;
                        while(Time.time<limit && !pair[1].IsDead)
                        {
                            var dir=pair[1].Eel.Head-Player.view.transform.position;
                            var flat=Vector3.ProjectOnPlane(dir, Vector3.up);
                            if(flat.sqrMagnitude>.001f) Player.transform.rotation=Quaternion.LookRotation(flat);
                            Player.Pitch=-Mathf.Atan2(dir.y,flat.magnitude)*Mathf.Rad2Deg;
                            // UpdateShake applies pitch on the next player update.
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            Physics.SyncTransforms();
                            var from=Player.view.transform.position;
                            if(!PlayerController.ShotCast(from,Player.AimDirection,80f,out var contact) ||
                                contact.collider.GetComponentInParent<Mummy>()!=pair[1]) continue;
                            Debug.Log($"[Temple] Floor {floor} shot {shot} at {contact.collider} from {contact.distance:F2} m, submerged {Player.HeadUnderwater}, health {pair[1].health}, {State.ammo.pistol} rounds");
                            aligned=true;
                            break;
                        }
                        Require(aligned,"Aim at remaining eel on floor "+floor);
                        Require(Player.HeadUnderwater && Player.TryFireGun(State),"Fire underwater");
                        Require(State.ammo.pistol==rounds-shot,"Spend one round per shot");
                        if(shot==1)
                        {
                            Require(pair[1].health<initial && !pair[1].IsDead,"First underwater pistol hit");
                            yield return new WaitForSeconds(.82f);
                        }
                    }
                    Require(pair[1].IsDead,"Pistol finishes the second eel without a scripted kill");
                }
                finally { Mummy.Frozen=false; State.weapon="fists"; }
            }
            Require(!treasury.Guarded,"Seal unguarded");
            State.breath=15;
            var depth = pool.center - Vector3.up*1.72f;
            WatchFrom(depth-away*.86f,seal.transform.position);
            yield return new WaitForSeconds(.29f);
            Player.FindTarget();
            Require(Player.Target && Player.Target.kind==InteractKind.FloodSeal,"Aim at tablet from water "+Player.Target);
            if (floor==1) yield return Observe("submerged-seal",.35f);
            Interact(Player.Target);
            Require(SecretsFound==found+1,"Open submerged seal with Use");
            yield return new WaitForSeconds(2.45f);
            Require(!seal.gameObject.activeSelf, "Open swim-through");
            State.breath=15;
            var body=Player.GetComponent<CharacterController>();
            void SwimTo(Vector3 point)
            {
                int count=0;
                while (Vector3.Distance(point,Player.transform.position)>.11f && ++count<110)
                    body.Move(Vector3.ClampMagnitude(point-Player.transform.position,.079f));
                Require(Vector3.Distance(point,Player.transform.position)<.14f,"Swim to "+point+" from "+Player.transform.position);
            }
            if(floor==1) yield return Observe("treasury-open",.12f);
            var inside=depth-away*4.42f;
            SwimTo(inside);
            yield return null;
            Require(Player.Swimming && Player.HeadUnderwater && Secrets.InsideAChamber(Player.transform.position),"Underwater chamber");
            var chest=treasury.Chest.GetComponent<Interactable>();
            WatchFrom(inside,chest.Shape.bounds.center);
            yield return new WaitForSeconds(.14f);
            if(floor==1) yield return Observe("treasury-gold",.22f);
            Require(LocationName=="Sunken Treasury","Location inside the submerged vault");
            Player.FindTarget();
            Require(Player.Target==chest,"Reach submerged chest "+Player.Target);
            int coins=State.purse;
            Interact(chest);
            Require(State.purse==coins+Shop.ChestCoins,"Chest pays exactly once");
            SwimTo(depth);
            SwimTo(pool.center+Vector3.up*.56f);
            yield return null;
            Require(!Player.HeadUnderwater && State.breath>1,"Return to air");
            Require(SaveNow() && ContinueGame(),"Reload submerged chamber");
            yield return new WaitForSeconds(.28f);
            Require(!View.treasury.Guarded && SecretsFound==found+1 &&
                (!View.treasury.Chest || !View.treasury.Chest.activeSelf) && State.purse==coins+Shop.ChestCoins,
                "Wall, kills and loot persist");
            Debug.Log("[Temple] Floor "+floor+" underwater treasury persisted");
        }
        Hud.Hidden=false;
    }

    IEnumerator CheckShallows()
    {
        if (Level.number!=1) LoadLevel(1);
        if (!State.Has("lamp")) Take("lamp");
        Hud.Hidden = true;
        State.lampOn = true;
        PlayerController.LookEnabled = false;
        yield return new WaitForSeconds(.5f);
        var route = Layout.Routes.Find(t => t.DeepStair);
        var store = LevelLoader.FindRoom(Level,"x-store");
        var low = WorldBuilder.Center(store);
        var water = View.shallows;
        Require(water && water.GetComponent<MeshRenderer>() &&
            water.GetComponent<MeshRenderer>().sharedMaterial.shader.isSupported,"Water shader built");
        Require(water.Wet(low) && !Underworld.InWater(low+.1f*Vector3.up) && !water.Wet(View.playerStart),"Walkable flooded store");
        PreviewTravel("descent",route.a.face-route.a.outward*.68f);
        yield return Observe("stair-entry",.66f);
        var way = new List<Vector3> { route.a.face-route.a.outward };
        foreach (var cell in route.line) way.Add(Layout.CellCentre(cell,route.floor[cell]));
        way.Add(route.b.face-route.b.outward);
        var body=Player.GetComponent<CharacterController>();
        for(int i=0;i<2;i++)
        {
            Player.TeleportTo(way[0]+Vector3.up*.12f);
            body.Move(.24f*Vector3.down);
            int splashes=0;
            foreach (var point in way)
            {
                for(int k=0;k<25;k++)
                {
                    Vector3 shift=Vector3.ProjectOnPlane(point-Player.transform.position,Vector3.up);
                    if(shift.sqrMagnitude<.003f) break;
                    body.Move(Vector3.ClampMagnitude(shift,.088f)+Vector3.down*.042f);
                }
                Require(Vector3.Distance(Player.transform.position,point)<.38f,"Climb between "+point+" and "+Player.transform.position);
                if(water.Wet(Player.transform.position)) splashes++;
            }
            Require(splashes>4,"Descending and returning through wet treads");
            way.Reverse();
        }
        int start=way.FindIndex(pt=>pt.y< -4.6f);
        WatchFrom(way[start],way[Mathf.Min(way.Count-1,start+6)]+Vector3.up*.93f);
        yield return Observe("wet-stair");
        Require(LocationName=="Sunken Store stairs","Location on the descent");
        foreach (var wick in View.torches)
            if (wick.Flag.StartsWith("torch-x-store-") || wick.Flag.StartsWith("torch-passage-hub-x-store-"))
                wick.Ignite(this,false);
        WatchFrom(way[start],way[Mathf.Min(way.Count-1,start+6)]+Vector3.up*.93f);
        yield return Observe("stair-light",1.18f);
        Require(water.StairJets==3,"Three damp stair jets above flooded treads");
        if(RunOptions.Has("-capturechecks"))
        {
            Vector3 spot=water.StairSpot;
            var foot=spot+water.StairInward*1.22f+Vector3.right*1.32f;
            if(route.floor.TryGetValue(Layout.Cell(foot),out float height))
            {
                foot.y=height;
                WatchFrom(foot,spot+Vector3.up*1.03f);
                yield return Observe("stair-spring");
            }
        }
        WatchFrom(route.b.face-route.b.outward*.55f,low+Vector3.up*.56f);
        yield return Observe("store-entry",1.17f);
        var near=low+new Vector3(1.5f,0,1.5f);
        WatchFrom(near,low+new Vector3(-1.6f,.4f,4.7f));
        yield return new WaitForSeconds(.5f);
        for (int j=0;j<4;j++)
        {
            Require(Resources.Load<AudioClip>("Sounds/wade"+j),"Water sound "+j);
            Sound.Step(j,false,near+Player.transform.forward*1.26f);
            yield return new WaitForSeconds(.48f);
        }
        yield return Observe("store-ripples",.12f);
        Debug.Log("[Temple] Room springs "+water.DripCount);
        Require(water.DripCount>=2 && water.SpringReady,"At least two 3D wall leaks clear of doors");
        var leak = water.DripSpot;
        var inward = Vector3.forward*Mathf.Sign(low.z-leak.z);
        PreviewTravel("spring",leak+inward*2.02f+Vector3.right*1.68f);
        Require(State.room==store.id,"Spring preview enters the flooded store");
        Require(LocationName=="Sunken Store","Location below the stairs");
        yield return Observe("water-leak",.98f);
        WatchFrom(leak+inward*1.47f-Vector3.right*1.11f,leak+Vector3.up*1.15f-inward*.44f);
        yield return Observe("water-origin");
        yield return new WaitForSeconds(.23f);
        Require(Sound.Muted || Settings.Current.ambience<=0 || water.SpringAudible,"Hear nearby water");
        Require(Sound.Clip("spring") && Mathf.Abs(Sound.Clip("spring").length-12)<.02f,"Twelve-second water loop");
        WatchFrom(leak+inward*.55f+Vector3.right*1.15f,leak+Vector3.up*.16f);
        yield return Observe("water-splash");
        if(RunOptions.Has("-springfilm")) yield return FollowSpring(leak,inward,true);
        if(RunOptions.Has("-springmix")) yield return FollowSpring(leak,inward,false);
        float ambience=Settings.Current.ambience;
        try
        {
            Settings.Current.ambience=0;
            yield return null;
            Require(!water.SpringAudible,"Muted ambience stops the nearby stream");
        }
        finally { Settings.Current.ambience=ambience; }
        Require(!Player.HeadUnderwater && !Player.Swimming && State.breath>14,"Dry head and free movement");
        Hud.Hidden=false;
    }

    // Fixed-rate images for the review clip. The audio pass uses wall time
    // because the listener keeps mixing while screenshots are written.
    IEnumerator FollowSpring(Vector3 impact, Vector3 inward, bool capture)
    {
        int rate=Time.captureFramerate;
        var body=Player.GetComponent<CharacterController>();
        var start=impact+inward*2.04f+Vector3.right*1.6f;
        WatchFrom(start,impact+Vector3.up*.96f-inward*.47f);
        yield return new WaitForSeconds(.94f);
        MixProbe probe=null;
        if(!capture)
        {
            probe=Player.view.gameObject.AddComponent<MixProbe>();
            probe.Begin();
        }
        try
        {
            if(capture) Time.captureFramerate=30;
            int frame=0, step=0;
            float t0=Time.realtimeSinceStartup;
            while(true)
            {
                float t=capture ? frame/30f : Time.realtimeSinceStartup-t0;
                if(t>=10) break;
                float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
                float u=Ease(.31f,5.36f), pan=Ease(3.93f,7.61f);
                var foot=impact+inward*Mathf.Lerp(2.04f,1.14f,u)+Vector3.right*Mathf.Lerp(1.6f,-.91f,u);
                body.Move(Vector3.ProjectOnPlane(foot-Player.transform.position,Vector3.up)-Vector3.up*.024f);
                float h=.96f+.31f*Ease(.14f,2.61f)-1.18f*pan+.61f*Ease(8,9.98f);
                var aim=impact-inward*(.1f+.53f*h)+Vector3.up*h;
                var d=aim-Player.transform.position-Vector3.up*1.65f;
                var flat=Vector3.ProjectOnPlane(d,Vector3.up);
                Player.transform.rotation=Quaternion.LookRotation(flat);
                Player.Pitch=-Mathf.Atan2(d.y,flat.magnitude)*Mathf.Rad2Deg;
                if(step<5 && u>.073f+step*.197f)
                {
                    Sound.Step(step,false,Player.transform.position+Player.transform.forward*.28f);
                    step++;
                }
                if(capture)
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(RunOptions.DataRoot, $"spring-{frame:000}.png"));
                frame++;
                yield return null;
            }
            if(probe)
            {
                float peak=probe.Save();
                Require(peak>.002f && peak<1,"Water mix in range "+peak);
            }
        }
        finally
        {
            if(probe) Destroy(probe);
            Time.captureFramerate=rate;
        }
    }

    void CheckStoreLayout()
    {
        var prior = LevelLoader.Load(1,true,false);
        Require(LevelLoader.FindRoom(prior,"x-store").floor == 0,"Flat store for old level-one saves");
        int shortest = 1000, worst = 0;
        for (int i=1; i<=32; ++i)
        {
            var route = Layout.Preview(Level,i*7919).Find(t => t.DeepStair);
            Require(route != null && route.b.face.y < -8f,"Deep store stair");
            shortest = Mathf.Min(shortest,route.line.Count);
            float h = route.a.face.y;
            foreach(var cell in route.line)
            {
                float next = route.floor[cell];
                worst = Mathf.Max(worst, Mathf.Abs(Mathf.RoundToInt(100*next)-Mathf.RoundToInt(100*h)));
                h=next;
            }
            Require(Mathf.Abs(h-route.b.face.y)<.01f && worst<=34,"Stair joins both landings, riser "+worst+" cm");
        }
        Debug.Log("[Temple] 32 stair layouts, shortest "+shortest+" m, maximum riser "+worst+" cm");
    }

    IEnumerator CheckLighting()
    {
        Take("lamp");
        for (int floor=1; floor<=6; ++floor)
        {
            if (floor>1) LoadLevel(floor);
            yield return null;
            State.lampOn=true;
            Physics.SyncTransforms();
            var keys = new HashSet<string>();
            var chambers = new HashSet<Light>();
            int hanging = 0;
            int cold = 0;
            var scenes = new HashSet<string>();
            foreach (Transform t in View.root)
            {
                if (!t.name.StartsWith("Mural ")) continue;
                Require(scenes.Add(t.name) && t.up.y>.999f,"Upright and unique scene on floor "+floor);
            }
            if (floor==1 && RunOptions.Has("-capturechecks"))
            {
                Hud.Hidden=true;
                foreach(Transform t in View.root)
                {
                    if(!t.name.StartsWith("Mural ")) continue;
                    var foot=t.position-t.forward*3.08f;
                    foot.y-=2.05f;
                    WatchFrom(foot,t.position);
                    yield return Observe(t.name.Replace("Mural ","mural-").ToLowerInvariant());
                }
                Hud.Hidden=false;
            }
            foreach(var room in Level.rooms) if (!WallTorch.Prelit(Level,room)) ++cold;
            foreach(var torch in View.torches)
            {
                Require(!torch.Lit && keys.Add(torch.Flag) && !torch.GetComponentInChildren<Light>(),
                    "Dark on arrival and unique key "+torch.Flag);
                if (torch.Hanging) hanging++;
                if (torch.Reflected) chambers.Add(torch.Reflected);
                if (!torch.Reflected && !torch.Hanging) continue; // Pool torches have no standing floor.
                var target = torch.GetComponent<Interactable>();
                Require(AimFromFloor(target),"Reach "+torch.Flag+" on floor "+floor+" at "+torch.transform.position);
            }
            Debug.Log("[Temple] Floor "+floor+" lit on request "+chambers.Count+"/"+cold+
                ", hanging "+hanging+", total "+keys.Count+", paintings "+scenes.Count);
            Require(chambers.Count == cold && hanging>0,"Reach a wall torch in every ordinary room on "+floor);
            Require(scenes.Count>=2 && scenes.Count<=5,"Distributed scenes on "+floor);
            var sample = Array.Find(View.torches,t => t.Reflected);
            var ceiling = sample.Reflected;
            float start = ceiling.intensity;
            Require(AimFromFloor(sample.GetComponent<Interactable>()),"Aim lit lamp");
            Interact(Player.Target);
            var bowl = Array.Find(View.torches,t => t.Hanging);
            Require(AimFromFloor(bowl.GetComponent<Interactable>()),"Aim at a hanging bowl");
            Interact(Player.Target);
            yield return new WaitForSeconds(.58f);
            Require(sample.Lit && bowl.Lit && ceiling.intensity>start*2,"Bounced light, floor "+floor);
            float after = ceiling.intensity;
            ApplyRemoteFlag(sample.Flag);
            Require(ceiling.intensity==after,"Repeated co-op flag leaves intensity unchanged");
            if (floor == 1)
            {
                string wallKey = sample.Flag, bowlKey=bowl.Flag;
                Player.TeleportTo(View.playerStart);
                Require(SaveNow() && ContinueGame(),"Continue first floor");
                var wall=Array.Find(View.torches,t => t.Flag==wallKey);
                Require(wall.Lit && Mathf.Abs(wall.Reflected.intensity-after)<.001f &&
                    Array.Find(View.torches,t=>t.Flag==bowlKey).Lit,"Both light sources restored exactly once");
            }
        }
    }
}
#endif
