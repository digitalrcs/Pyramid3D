#if PYRAMID_QA
using System.Collections;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckTreasuries()
    {
        void ClearRoom()
        {
            foreach (var foe in Mummy.All.ToArray()) if (foe) foe.gameObject.SetActive(false);
            View.root.GetComponent<ScarabRoaming>().enabled = false;
            State.lampOn = true;
            Hud.Hidden = true;
        }
        for(int floor=1;floor<=6;floor++)
        {
            if (floor > 1) LoadLevel(floor);
            yield return new WaitForSeconds(.38f);
            ClearRoom();
            if (floor == 6)
            {
                Require(View.levers && !View.mechanism, "The sixth verse stays in place");
                yield return CheckHandles();
                break;
            }
            var cabinet = View.mechanism;
            Require(cabinet && !View.levers && !cabinet.Play.state.released, "New mechanism "+floor);
            var origin=cabinet.transform.position;
            var near = cabinet.transform.TransformPoint(0, .15f, -1.45f);
            var legacy = new SaveGame.Place { room="x-levers", position=near, checkpoint=origin };
            cabinet.ClearOldLevers(legacy);
            Require(legacy.position == cabinet.Approach && legacy.checkpoint == cabinet.Approach &&
                Mathf.Abs(Mathf.DeltaAngle(legacy.facing,cabinet.transform.eulerAngles.y)) < .1f,
                "Old lever save resumes at a clear view on "+floor);
            legacy.position = cabinet.Station(0);
            legacy.checkpoint = View.playerStart;
            cabinet.ClearOldLevers(legacy);
            Require(legacy.position == cabinet.Station(0) && legacy.checkpoint == View.playerStart,
                "Older saves clear of the panel keep their position");
            legacy.position = near;
            legacy.treasury = cabinet.Play.state;
            cabinet.ClearOldLevers(legacy);
            Require(legacy.position == near,"Current save keeps its position");
            var stand=cabinet.transform.TransformPoint(0,0,-4.44f);
            var middle=origin+Vector3.up*1.73f;
            WatchFrom(stand,middle);
            yield return LookAtDetail("vault-"+floor,.89f);
            if(RunOptions.Has("-artonly"))continue;
            int copper=State.purse;
            string error=null;
            yield return PlayTest.VisitTreasury(this,msg=>error=msg,true);
            Require(error==null,error);
            Require(State.purse==copper+(floor==3?45:0),"Bonus once");
            WatchFrom(stand,middle);
            yield return LookAtDetail("solved-"+floor);
            var coin=cabinet.buttons[TreasuryState.Prize];
            var plinth=coin.transform.parent.parent;
            WatchFrom(plinth.position+plinth.forward*1.86f,coin.transform.position);
            yield return new WaitForSeconds(.22f);
            Require(Player.Target==coin,"Sun seal in reach on "+floor+" instead of "+(Player.Target?Player.Target.label:"nothing"));
            copper=State.purse;
            Interact(coin); Interact(coin);
            Require(State.purse==copper+35&&cabinet.Play.state.claimed,"One seal per floor");
            cabinet.Restore(JsonUtility.FromJson<TreasuryState>(JsonUtility.ToJson(cabinet.Play.state)),true);
            Require(cabinet.Play.state.claimed&&!coin.isActiveAndEnabled,"Seal stays claimed");
            Debug.Log("[Treasury] Floor "+floor+" passed with physical targeting and one-time rewards");
        }
        LoadLevel(1);
        yield return new WaitForSeconds(.31f);
        ClearRoom();
    }
    // Split the first challenge across a save, a guest disconnect and a
    // reconnect. Only the host may advance the scene. Each explorer owns
    // their ammunition, while the reward from the seal is shared.
    IEnumerator CheckSharedTreasury(bool host,bool returned)
    {
        var board=View.mechanism;
        var chest=View.supplies.Chests.Find(c=>c.patrol);
        Require(board&&chest.target&&View.mikhail,"Shared treasury, patrol and king");
        Require(chest.target.isActiveAndEnabled==(!returned||host),"Patrol chest tracks its owner");
        if(host==returned)
        {
            var shots=State.ammo.pistol;
            var shells=State.ammo.shotgun;
            Interact(chest.target);
            Require(State.ammo.pistol==shots+12 && State.ammo.shotgun==shells+3 &&
                (State.ammo.caches&chest.bit)!=0,"Patrol provisions per explorer");
            State.ammo.pistol=shots; State.ammo.shotgun=shells; // keep the trade fixture unchanged
        }
        var look=PlayerController.LookEnabled;
        var frozen=Mummy.Frozen;
        Mummy.Frozen=true;
        PlayerController.LookEnabled=false;
        var station=board.transform.TransformPoint(host?-1.02f:1.02f,0,-3.92f);
        var peer=board.transform.TransformPoint(host?1.02f:-1.02f,0,-3.92f);
        WatchFrom(station,board.transform.position+Vector3.up*1.64f);
        yield return Await(()=>(Coop.Partner.transform.position-peer).sqrMagnitude<.38f,"Partner at the cabinet");
        string step=returned?"secondLamp":"firstLamp";
        // Record the revision before the peer can act. The first state
        // update may arrive in the very same frame as its ready signal.
        int start=board.Play.revision;
        Signal(step);
        yield return SignalFromPeer(step);
        Require(board.Play.state.seals==(returned?1:0),"Mirror memory across rejoin");
        if(returned)Require(!chest.target.isActiveAndEnabled,"Both patrol chests claimed");
        int[] steps=returned?new[]{0,0,2,2,1,1,0,0,2,2,1,1}:new[]{0,1,1};
        for(int k=0;k<steps.Length;k++)
        {
            // Alternate hands. Wait for both displays before the next hand.
            int revision=start+k+1;
            if(host==(k%2==0))
            {
                Interact(board.buttons[steps[k]]);
                if(host)Require(board.Play.revision==revision,"Host stroke "+step+"/"+k);
            }
            yield return Await(()=>board.Play.revision>=revision,"Mirror stroke "+step+"/"+k,12);
            Require(board.Play.revision==revision,"Single stroke "+step+"/"+k);
            string turn=step+k;
            Signal(turn);
            yield return Await(()=>Coop.Signals.Remove(turn),"Mirror display "+turn,14);
        }
        if(!returned)Require(board.Play.state.seals==1,"First receiver stays lit");
        else
        {
            yield return Await(()=>board.Play.state.released&&State.flags.Contains(TreasuryState.Flag),"Shared door");
            int before=State.purse;
            var seal=board.buttons[TreasuryState.Prize];
            var plinth=seal.transform.parent.parent;
            var where=plinth.position+plinth.forward*1.86f;
            if(!host) WatchFrom(where,seal.transform.position);
            if(host)
            {
                yield return Await(()=>(Coop.Partner.transform.position-where).sqrMagnitude<.38f,"Guest in treasury");
                Signal("guestSeal");
            }
            else
            {
                yield return SignalFromPeer("guestSeal");
                Interact(seal);
            }
            yield return Await(()=>board.Play.state.claimed,"Claim by guest",9);
            Require(State.purse==before+35,"Exactly one reward on each PC");
            if(host)board.Share(35);
            Signal("sealed");
            yield return SignalFromPeer("sealed");
            Require(State.purse==before+35,"No duplicate payment on replay");
            // Freeze both copies of the flight until the guest has confirmed
            // the hand-off. This makes a very short round trip observable.
            var king=View.mikhail;
            Signal("wineReady");
            yield return SignalFromPeer("wineReady");
            if(host) WineBottle.Throw(View,king,king.Festival.Bottle,king.transform.position+king.transform.forward*5);
            yield return Await(()=>View.vintage,"The guest sees the flying bottle",9);
            Require(!king.Festival.Carrying,"No second bottle in hand");
            Signal("wineSeen");
            yield return SignalFromPeer("wineSeen");
            if(host) View.vintage.Burst(king.transform.position,Vector3.up);
            yield return Await(()=>!View.vintage,"The same bottle shatters for both players",9);
            Signal("wineDone");
            yield return SignalFromPeer("wineDone");
        }
        Player.TeleportTo(View.playerStart+Vector3.forward*(host?.1f:1.9f));
        PlayerController.LookEnabled=look;
        Mummy.Frozen=frozen;
    }
}
#endif
