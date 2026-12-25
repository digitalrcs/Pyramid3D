#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckWatch()
    {
        int stranded=0;
        Require(Profiles.Create("Watch") && StartExpedition(1), "New combat expedition");
        PlayerController.LookEnabled=false;
        DevConsole.God=Mummy.Frozen=true;
        for(int mode=RunOptions.Has("-tourfast")?2:0;mode<=2;mode++)
        {
            State.difficulty=mode;
            State.ammo=GunAmmo.Start(mode);
            Settings.Current.limitedAmmo=true;
            for(int floor=1;floor<=6;floor++)
            {
                LoadLevel(floor);
                Mummy.Frozen=true;
                yield return new WaitForSeconds(.38f);
                Physics.SyncTransforms();
                string test="level "+floor+" mode "+mode;
                var patrols=View.root.GetComponentsInChildren<ExtraEncounters>();
                var watch=View.root.GetComponentsInChildren<RoomWatch>();
                int lanes=0;
                foreach(var r in Layout.Routes)
                    if(!r.straight && r.line.Count>=12 && r.a.room is not ("camp" or "gate") && r.b.room is not ("camp" or "gate"))lanes++;
                Require(patrols.Length==Mathf.Min(2*lanes,4*(mode+1)+(floor>=4?1:0)),"Patrols on "+test);
                Require(watch.Length==2*(mode+1),"Room watch "+test+" got "+watch.Length);
                foreach(var post in watch)
                {
                    var guard=post.GetComponent<Mummy>();
                    Require(guard.roomId is not ("camp" or "x-guard" or "gate" or "x-levers" or "x-treasury"),"Safe post "+test);
                    Require(!guard.carriesKey&&guard.netId>0&&guard.kind is EnemyKind.Mummy or EnemyKind.Skeleton,"Ordinary guard "+test);
                }
                Require(View.mikhail&&View.mikhail.Festival!=null&&View.mikhail.Tour!=null,"One festival tour "+test);
                Require(!View.mikhail.Tour.MayHunt(View.playerStart),"Camp is protected "+test);
                int kings=0;
                foreach(var enemy in View.root.GetComponentsInChildren<Mummy>())
                    if(enemy.kind==EnemyKind.Mikhail)kings++;
                Require(kings==1,"One Mikhail on "+test);
                if(mode==2)yield return CheckRoyalWay(test,()=>stranded++);
                int reserve=0,shells=0,added=0;
                Require(View.supplies.Chests.Count==5+mode,"New supplies "+test);
                foreach(var box in View.supplies.Chests)
                {
                    var target=box.target;
                    Require(target.isActiveAndEnabled && AimFromFloor(target),"Unreachable "+test+" "+box.room);
                    if(box.patrol)
                    {
                        Require(target.transform.Find("Patrol magazine"),"Patrol cartridge badge "+test);
                        if(added==0&&floor==1&&mode==1&&RunOptions.Has("-capturechecks"))
                        {
                            var frame=target.transform;
                            var position=Player.transform.position;
                            Hud.Hidden=true;
                            State.lampOn=true;
                            WatchFrom(frame.position+frame.forward*2.12f+frame.right*.86f,frame.position+Vector3.up*.54f);
                            yield return LookAtDetail("patrol",.74f);
                            Hud.Hidden=false;
                            Player.TeleportTo(position);
                        }
                        added++;
                        State.ammo.pistol=120;State.ammo.shotgun=40;
                        Interact(target);
                        Require(target.enabled&&((State.ammo.caches&box.bit)==0),"Full pouch kept "+test);
                    }
                    State.ammo.pistol=State.ammo.shotgun=0;
                    Interact(target);
                    Interact(target);
                    reserve+=State.ammo.pistol;
                    shells+=State.ammo.shotgun;
                    Require(!target.enabled&&((box.patrol?State.ammo.caches:State.ammo.opened)&box.bit)!=0,"Single claim "+test);
                    if(box.patrol)Require(State.ammo.pistol==12&&State.ammo.shotgun==3,"Count "+test);
                }
                Require(added==mode+1&&reserve==64+12*added&&shells==17+3*added,"Floor totals "+test);
                Settings.Current.limitedAmmo=false;
                View.supplies.Show(false,State);
                Settings.Current.limitedAmmo=true;
                View.supplies.Show(true,State);
                foreach(var box in View.supplies.Chests)Require(!box.target.enabled,"No toggle duplicates");
                Debug.Log("[Watch] "+test+" patrols="+patrols.Length+" rooms="+watch.Length+" kings="+kings+
                    " caches="+added+" pistol="+reserve+" shells="+shells);
                if(floor==6)
                {
                    Player.TeleportTo(View.playerStart);
                    SafeSpot=View.playerStart;
                    int opened=State.ammo.opened,cache=State.ammo.caches;
                    State.ammo.Remember(true);
                    Require(SaveNow()&&ContinueGame(),"Reload "+test);
                    yield return new WaitForSeconds(.35f);
                    Require(State.ammo.caches==cache&&State.ammo.opened==opened,"Both ledgers "+test);
                    foreach(var c in View.supplies.Chests)Require(!c.target.isActiveAndEnabled,"No refills on reload");
                }
            }
        }
        Require(stranded==0,"Stalled routes "+stranded);
        State.peaceful=true;
        LoadLevel(1);
        yield return new WaitForSeconds(.44f);
        Require(!View.mikhail&&!View.root.GetComponentInChildren<ExtraEncounters>()&&!View.root.GetComponentInChildren<RoomWatch>()&&
            View.supplies.Chests.Count==4,"Peaceful has no extra enemies");
        Mummy.Frozen=DevConsole.God=false;
        PlayerController.LookEnabled=true;
    }

    // Exercise the real collision world with the densest set of sentries
    // holding position. Accelerate only the king's steps for this check.
    IEnumerator CheckRoyalWay(string test,System.Action strand)
    {
        var king=View.mikhail;
        var tour=king.Tour;
        var body=king.GetComponent<CharacterController>();
        var first=tour.Road;
        var start=king.transform.position;
        const float dt=.055f;
        float travel=0;
        bool changed=false;
        for(int n=0;n<4400;n++)
        {
            var movement=tour.Step(dt);
            var before=king.transform.position;
            body.Move((movement-Vector3.up*2.5f)*dt);
            var now=king.transform.position;
            travel+=Vector3.Distance(before,now);
            if(tour.Road!=first)changed=true;
            if(!tour.MayHunt(now))Require(false,"Outside festival circuit "+test+" at "+now+" from "+before+" on "+tour.Road.a.room+"-"+tour.Road.b.room);
            if(tour.Crossings>=2&&changed&&travel>36)break;
            if(n%140==0)yield return null;
        }
        var road=tour.Road;
        Debug.Log("[Tour] "+test+" from "+start+" via "+tour.Crossings+" doors, "+travel+" metres ending on "+road.a.room+"-"+road.b.room);
        if(!changed || travel<=36 || tour.Crossings<2)
        {
            Debug.LogError("[Tour] Stalled on "+test+" at "+king.transform.position+" along "+road.a.room+"-"+road.b.room);
            strand();
        }
    }

    IEnumerator CheckMikhail()
    {
        Require(Profiles.Create("Vintage") && StartExpedition(1), "New expedition");
        PlayerController.LookEnabled=false;
        State.lampOn=true;
        Take("lamp");
        State.lampOn=true;
        DevConsole.God=true;
        yield return new WaitForSeconds(.45f);
        var king=View.mikhail;
        Require(king&&!king.IsDead&&king.Festival.Carrying,"Mikhail carries a bottle");
        Require(king.GetComponentInChildren<SkinnedMeshRenderer>().bones.Length==13,"Mikhail skin");
        foreach(var enemy in Mummy.All.ToArray())if(enemy&&enemy!=king)enemy.gameObject.SetActive(false);
        var roaming=View.root.GetComponent<ScarabRoaming>();
        roaming.enabled=false;
        var start=king.transform.position;
        yield return new WaitForSeconds(1.45f);
        Require((king.transform.position-start).sqrMagnitude>.41f,"Patrol at spawn");
        // A straight corridor offers an unobstructed view of the wind-up.
        var road=king.Tour.Road;
        int first=0,last=0;
        foreach(var r in Layout.Routes)
        {
            if(r.straight||r.DeepStair||r.a.room!="hub"||r.b.room is "camp" or "gate")continue;
            for(int i=1;i<r.line.Count-2;i++)
                for(int j=i+1;j<r.line.Count-1;j++)
                {
                    if(r.line[j].x!=r.line[i].x&&r.line[j].y!=r.line[i].y)break;
                    if(j-i>last-first){first=i;last=j;road=r;}
                }
        }
        Vector3 Pos(int i)=>Layout.CellCentre(road.line[i],road.floor[road.line[i]]);
        var at=Pos(first);
        Vector3 dir=(Pos(last)-at).normalized;
        Require(last-first>=6,"Throw lane");
        var body=king.GetComponent<CharacterController>();
        Mummy.Frozen=true;
        body.enabled=false;
        king.transform.SetPositionAndRotation(at,Quaternion.LookRotation(dir));
        body.enabled=true;
        king.Festival.Reset();
        Hud.Hidden=true;
        WatchFrom(at+dir*2.74f,at+Vector3.up*1.22f);
        yield return LookAtDetail("king",.88f);
        WatchFrom(at+dir*1.68f+Vector3.Cross(Vector3.up,dir)*.58f,at+Vector3.up*1.507f);
        yield return LookAtDetail("court",.7f);
        WatchFrom(at+dir*1.12f,at+Vector3.up*1.675f);
        yield return LookAtDetail("portrait",.77f);
        var stand=at+dir*4.34f;
        WatchFrom(stand,at+Vector3.up*1.31f);
        Physics.SyncTransforms();
        Mummy.Frozen=false;
        float until=Time.time+5;
        while(!king.Festival.Drinking && Time.time<until)yield return null;
        Require(king.Festival.Drinking,"First toast at range");
        yield return new WaitForSeconds(.58f);
        ReviewFrame("review-toast");
        while(!king.Festival.casting&&Time.time<until)yield return null;
        Require(king.Festival.casting&&king.Festival.Carrying,"Committed throw");
        var locked=king.Festival.Aim;
        DevConsole.God=false;
        State.hasArmour=false;
        State.health=100;
        yield return new WaitForSeconds(.56f);
        ReviewFrame("review-windup");
        yield return null;
        yield return null;
        WatchFrom(stand+Vector3.Cross(Vector3.up,dir)*.74f,at+Vector3.up*1.31f);
        Physics.SyncTransforms();
        until=Time.time+1.2f;
        while(!View.vintage&&Time.time<until)yield return null;
        Require(View.vintage&&!king.Festival.Carrying&&king.Festival.Aim==locked,"Locked throw leaves hand");
        yield return new WaitForSeconds(.18f);
        ReviewFrame("review-release");
        until=Time.time+2.5f;
        while(View.vintage&&Time.time<until)yield return null;
        Require(!View.vintage&&State.health==100,"Sidestep avoids the locked shot");
        WatchFrom(stand,king.transform.position+Vector3.up*1.16f);
        until=Time.time+7;
        while(!king.Festival.casting&&Time.time<until)yield return null;
        Require(king.Festival.casting,"Second throw");
        king.TakeHit(1,stand,true);
        yield return new WaitForSeconds(1.35f);
        Require(!king.Festival.casting&&!View.vintage&&king.Festival.Carrying,"Heavy strike interrupts");
        until=Time.time+7;
        while(!View.vintage&&Time.time<until)yield return null;
        Require(View.vintage,"Throw after recovery");
        var money=State.purse;
        king.TakeHit(10000,stand,true);
        Require(king.IsDead&&View.vintage&&State.purse==money+30,"Bottle outlives king and reward paid");
        yield return new WaitForSeconds(1.85f);
        Require(!View.vintage&&Codex.Has(State,"foe:Mikhail"),"Impact and codex");
        Require(State.health<100,"Remaining in the path of the released bottle costs health");
        ReviewFrame("review-defeat");
        yield return new WaitForSeconds(.57f);
        SafeSpot=View.playerStart;
        Player.TeleportTo(SafeSpot);
        Require(SaveNow()&&ContinueGame(),"Save defeated king");
        yield return new WaitForSeconds(.5f);
        Require(!View.mikhail && State.purse==money+30, "King remains defeated after reload");
        Hud.Hidden=false;
        PlayerController.LookEnabled=true;
        Mummy.Frozen=DevConsole.God=false;
    }
}
#endif
