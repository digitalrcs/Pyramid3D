#if PYRAMID_QA
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class GameController
{
    IEnumerator CheckIbisFeed()
    {
        Require(Profiles.Create("Grain keeper") && StartExpedition(1), "Fresh ibis expedition");
        PlayerController.LookEnabled = false;
        yield return new WaitForSeconds(.5f);
        void EmptyRoom()
        {
            foreach (var enemy in Mummy.All.ToArray()) if (enemy) enemy.gameObject.SetActive(false);
            View.root.GetComponent<ScarabRoaming>().enabled = false;
            Physics.SyncTransforms();
        }
        EmptyRoom();
        var keys = InputSystem.AddDevice<Keyboard>();
        var mouse = InputSystem.AddDevice<Mouse>();
        IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            yield return null;
        }
        IEnumerator Toss()
        {
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            yield return new WaitForSeconds(.12f);
            InputSystem.QueueStateEvent(mouse,new MouseState());
            yield return null;
            yield return null;
        }

        State.purse=150;
        Shop.Buy(this,"ibisfeed");
        Require(!State.ibisFriend && !State.weapons.Contains("ibisfeed") && State.ibisFeed==0 &&
            State.purse==150 && !State.flags.Contains("east-open"), "Buying feed cannot open the first arch");
        var guardian = View.root.Find("Hotspot ibis").GetComponent<Interactable>();
        Take("lamp");
        Take("grain");
        State.lampOn = true;
        Require(AimFromFloor(guardian), "Approach the waiting guardian");
        Interact(guardian);
        Require(State.ibisFriend && State.IbisRemaining==6 && !guardian.enabled, "Grain earns the first six hunts");
        State.purse=49;
        Shop.Buy(this,"ibisfeed");
        Require(State.ibisFeed==0 && State.purse==49, "Short by one copper");
        State.purse=150;
        Interact(Interactable.Active.Find(i => i.kind == InteractKind.Shop));
        yield return null;
        Require(ShopOpen && !ShoppingForWeapons, "Trade on the supplies shelf");
        yield return Press(Key.F);
        Require(State.ibisFeed==1 && State.purse==100,"First pouch costs 50 copper");
        yield return Press(Key.Tab);
        yield return Press(Key.Digit9);
        Require(State.ibisFeed==2 && State.purse==50,"The other shelf sells the same pouch");
        yield return Press(Key.Digit9);
        Require(State.ibisFeed==3 && State.purse==0 && State.weapons.FindAll(w=>w=="ibisfeed").Count==1,
            "Exactly enough copper, all three pouches stack in one weapon slot");
        GetComponent<Hud>().ClosePage();
        yield return new WaitForSeconds(.4f);
        State.weapon="ibisfeed";
        yield return Toss();
        Require(!View.feedFlight && State.ibisFeed==3 && State.IbisRemaining==6,"No charge or reset during active duty");
        View.ibis.RecordHunt(this,6);
        Require(SaveNow() && ContinueGame(), "Save unused feed with a retired ibis");
        yield return new WaitForSeconds(.5f);
        EmptyRoom();
        Require(State.ibisFeed==3 && State.weapon=="ibisfeed" && State.IbisRemaining==0 && State.ibisFriend &&
            !View.ibis.Joined && !View.ibis.GetComponent<Collider>().enabled, "Save restores feed and open arch without a free visit");
        JumpToLevel(3);
        yield return new WaitForSeconds(.4f);
        EmptyRoom();
        var centre = WorldBuilder.Center(LevelLoader.FindRoom(Level,"x-store"));
        void Stand() => WatchFrom(centre+Vector3.back*2.6f,centre+Vector3.up*.32f);
        Stand();
        Settings.Current.limitedAmmo=false;
        foreach (var weapon in Weapons.All) GiveWeapon(weapon.id);
        State.weapons.Remove("ibisfeed");
        State.weapons.Add("ibisfeed");
        State.weapon="pistol";
        yield return Press(Key.Digit0);
        Require(State.weapon=="ibisfeed" && PlayerController.SlotLabel(9)=="0","Tenth weapon hotkey selects feed");
        IbisFeed.Land(this,centre+Vector3.up*2.5f,Vector3.up);
        Require(State.ibisFeed==3 && State.IbisRemaining==0 && !View.ibis, "No floor at the landing point keeps the pouch");
        yield return new WaitForSeconds(.7f);
        ReviewFrame("ibis-pouch");
        yield return new WaitForSeconds(.25f);
        yield return Toss();
        Require(View.feedFlight && State.ibisFeed==3 && State.IbisRemaining==0, "Live mouse releases a pouch before it is spent");
        yield return Await(() => View.ibis && View.ibis.Joined, "Ibis returns after first landing",4);
        Require(State.ibisFeed==2 && State.IbisRemaining==6 && View.ibis.Visible &&
            View.root.GetComponentInChildren<IbisGrain>() && !State.cheated, "Successful recall on unlimited gun ammo still costs one pouch");
        ReviewFrame("ibis-returns");
        yield return new WaitForSeconds(.6f);
        ReviewFrame("ibis-feeding");
        yield return new WaitForSeconds(.55f);
        for(int kill=1;kill<=6;kill++)
        {
            if (kill==4)
            {
                yield return Toss();
                Require(State.ibisFeed==2 && State.IbisRemaining==3 && !View.feedFlight, "A second call during a visit does not extend it");
                SafeSpot = Player.transform.position;
                Require(SaveNow() && ContinueGame(), "Save during the new six-kill visit");
                yield return new WaitForSeconds(.4f);
                EmptyRoom();
                Stand();
                Require(State.ibisFeed==2 && State.IbisRemaining==3 && View.ibis.Joined,
                    "Reload preserves both remaining doses and hunts");
            }
            var scarab=Mummy.Spawn(centre, View.root, "x-store",1,EnemyKind.Scarab);
            yield return Await(() => !scarab || scarab.IsDead,"Recall peck "+kill,7);
            Require(State.ibisKills==kill && View.ibis.Joined==(kill<6),"Count recalled hunts once");
            yield return new WaitForSeconds(.68f);
        }
        yield return Await(() => !View.ibis.Visible && !View.ibis.enabled,"Recalled ibis fades after six",4);
        var seventh=Mummy.Spawn(centre,View.root,"x-store",1,EnemyKind.Scarab);
        yield return new WaitForSeconds(1.5f);
        Require(seventh && !seventh.IsDead && State.IbisRemaining==0, "Seventh scarab needs a new visit");
        Player.ToggleView();
        yield return new WaitForSeconds(.5f);
        yield return Toss();
        yield return Await(() => State.ibisFeed==1 && View.ibis.Visible,"Pouch restores a faded companion",4);
        Require(Player.ThirdPerson && State.IbisRemaining>0, "Third person can recall the ibis");
        yield return new WaitForSeconds(.35f);
        ReviewFrame("ibis-third");
        yield return null;
        Player.ToggleView();
        Require(View.ibis.GetComponentInChildren<Renderer>().sharedMaterial.shader.name!="Pyramid/IbisFarewell",
            "Fresh feathers on return");
        yield return Await(() => !seventh || seventh.IsDead,"Second paid visit can hunt",7);
        Require(State.IbisRemaining==5,"Second visit has an independent six-hunt budget");
        View.ibis.RecordHunt(this,6);
        Settings.Current.hideIbis=true;
        yield return new WaitForSeconds(.8f);
        yield return Toss();
        InputSystem.QueueStateEvent(keys,new KeyboardState(Key.G));
        InputSystem.QueueStateEvent(mouse,new MouseState { delta = new Vector2(-85,120) });
        yield return null;
        yield return null;
        Require(Player.WheelOpen && Player.WheelChoice==9, "Select the last slot while its pouch is falling");
        yield return Await(() => State.IbisRemaining==6,"Call during the previous farewell",4);
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return null;
        yield return null;
        Require(State.ibisFeed==0 && !View.ibis.Visible && View.ibis.Joined &&
            !Player.WheelOpen && !State.weapons.Contains("ibisfeed") && State.weapons.Contains(State.weapon),
            "The wheel closes on a valid weapon after the last pouch and respects Hide ibis");
        Settings.Current.hideIbis=false;
        JumpToLevel(4);
        yield return new WaitForSeconds(.35f);
        Require(View.ibis.Joined && State.IbisRemaining==6 && State.ibisFeed==0, "Friend follows to the next floor");
        Require(StartExpedition(1) && State.ibisFeed==0 && !State.ibisFriend && !State.weapons.Contains("ibisfeed"),
            "New expedition starts without feed or friendship");
        EmptyRoom();
        var console=GetComponent<DevConsole>();
        DevConsole.Unlocked=true;
        console.StageCheck("ibistest");
        console.SubmitCheck();
        Require(State.cheated && State.ibisFriend && State.ibisFeed==1 && State.weapon=="ibisfeed" &&
            State.IbisRemaining==0 && State.flags.Contains("east-open"),"Explicit assisted setup equips one practice pouch");
        Player.Pitch=36;
        yield return new WaitForSeconds(.55f);
        yield return Toss();
        yield return Await(() => State.ibisFeed==0 && View.ibis.Joined, "Practice throw works at level one",4);
        InputSystem.RemoveDevice(mouse);
        InputSystem.RemoveDevice(keys);
        PlayerController.LookEnabled = true;
    }
}
#endif
