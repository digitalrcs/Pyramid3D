#if PYRAMID_QA
// Unity input events stay within this player. They exercise the normal update
// loop and controller mappings without sending keys to the Windows desktop.
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class GameController
{
    internal void InspectOverlay(string what)
    {
        if (WordPromptOpen) CloseWord();
        if (ChoiceOpen) CloseChoice();
        switch (what)
        {
            case "gate": OpenWord(); break;
            case "answer": if (State.level == 6) ReadArchive(); else ReadTablet(); OpenWord(); break;
            case "retry": OpenWord(); SubmitWord("wrong"); break;
            case "lever":
                var panel = View.levers.transform;
                WatchFrom(panel.position + panel.forward*2.8f, panel.position+Vector3.up*1.2f);
                break;
            case "niche": OpenNicheChoice(2); break;
        }
    }

    IEnumerator CheckInput()
    {
        Require(TitleOpen && Player == null && View == null, "Title opens without a dungeon");
        Require(Profiles.Create("Navigation") && StartExpedition(1), "Playable expedition");
        Require(!TitleOpen && Player.view.enabled && View != null, "Expedition switches to the player camera");
        yield return null;
        Require(Murals.Clears(-2, 2, 2) && Murals.Clears(2, -2, 2), "Frame fits either side of a distant doorway");
        Require(Murals.Clears(0, 3.05f, 2) && !Murals.Clears(0, 3.04f, 2), "Quarter-metre frame clearance");
        Require(!Murals.Clears(0, 3.2f, 3) && !Murals.Clears(0, -3.2f, 3), "Frame edges clear openings between samples");
        Require(!Murals.Clears(0, 0, Portal.OpeningWidth), "No frame across a stair");
        yield return CheckHands();
        var bareRight = HandJoints(false);
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var pad = InputSystem.AddDevice<Gamepad>();
        var hud = GetComponent<Hud>();
        IEnumerator Press(Key key, float seconds = 0)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            if (seconds > 0) yield return new WaitForSecondsRealtime(seconds);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }
        IEnumerator Tap(GamepadButton button)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState(button));
            yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }
        yield return null;
        var start = Player.transform.position;
        var initialHeading = Player.transform.forward;
        yield return Press(Key.W, .4f);
        var moved = Player.transform.position - start;
        Require(Vector3.Dot(moved, initialHeading) > .3f && !Paused, $"Walk forward, heading {initialHeading}, displacement {moved}, paused {Paused}");
        yield return Press(Key.Escape);
        Require(MenuOpen && Paused && Time.timeScale == 0f, "Pause freezes solo simulation");
        start = Player.transform.position;
        var clock = Time.time;
        yield return Press(Key.W, .35f);
        Require(Time.time == clock && (Player.transform.position - start).sqrMagnitude < .0001f, "Movement blocked in menu");
        yield return Press(Key.Escape);
        Require(!Paused && Time.timeScale == 1f, "Escape returns cleanly to play");
        var lamp = Pickup("lamp");
        Require(lamp != null && Interactable.Active.Contains(lamp), "Lamp registered");
        var spot = lamp.transform.position - Vector3.forward * 1.5f + Vector3.up * .17f;
        Player.TeleportTo(spot);
        Player.Pitch = 30;
        yield return null;
        yield return null;
        yield return null;
        Require(Player.Target == lamp, "Aim at displayed lamp");
        yield return Press(Key.E);
        Require(State.Has("lamp") && !State.lampOn && !Interactable.Active.Contains(lamp), "Use takes lamp once");
        yield return new WaitForEndOfFrame();
        var cupped = HandJoints(true);
        Require(!SameHand(cupped, bareRight, .02f) && SameHand(bareRight, HandJoints(false)), "Lamp opens only the supporting hand");
        Controls.Rebind("Lamp", Key.F);
        yield return Press(Key.L);
        Require(!State.lampOn, "Obsolete lamp shortcut inactive");
        yield return Press(Key.F);
        Require(State.lampOn && Controls.Name("Lamp") == "F", "Rebound lamp key and label");
        yield return Press(Key.I);
        Require(InventoryOpen && Paused && hud.ActiveChapter == 0, "Inventory opens");
        for (int page = 0; page < 6; page++)
        {
            yield return Press((Key)((int)Key.Digit1 + page));
            Require(hud.ActiveChapter == page && Paused && State.weapon == "fists", "Book page " + page);
        }
        yield return Press(Key.Escape);
        Require(!Paused && !JournalOpen && !MenuOpen, "No extra pause after reading");
        yield return Press(Key.J);
        Require(JournalOpen && hud.ActiveChapter == 3, "Journal key opens notes");
        yield return Press(Key.J);
        Require(!JournalOpen && !MenuOpen, "Journal key closes notes");
        yield return Press(Key.M);
        Require(MapOpen && Paused && Time.timeScale == 0f, "Map freezes solo simulation");
        yield return Press(Key.Equals);
        Require(hud.MapZoom == 1, "Zoom in");
        yield return Press(Key.I);
        Require(MapOpen && !InventoryOpen, "Map owns the screen");
        yield return Press(Key.Escape);
        Require(!MapOpen && !Paused && Time.timeScale == 1f, "Map closes before the pause menu");
        Require(TakeItem("crystal of thoth") && CanPreviewNextMap, "Crystal unlocks preview now");
        yield return Tap(GamepadButton.Select);
        Require(MapOpen && !hud.PreviewingNext && hud.MapZoom == 0, "Current map opens first");
        yield return Tap(GamepadButton.RightShoulder);
        Require(hud.MapZoom == 1, "Controller zoom");
        yield return Tap(GamepadButton.North);
        Require(MapOpen && hud.PreviewingNext, "Controller opens next map");
        yield return Tap(GamepadButton.North);
        Require(MapOpen && !hud.PreviewingNext, "Controller restores current map");
        yield return Press(Key.N);
        Require(MapOpen && hud.PreviewingNext, "Keyboard preview");
        yield return Tap(GamepadButton.Select);
        Require(!MapOpen && !hud.PreviewingNext && !Paused && CanPreviewNextMap, "Close keeps preview available");
        yield return Tap(GamepadButton.DpadRight);
        Require(InventoryOpen && PadInput.Active, "Controller inventory");
        yield return Tap(GamepadButton.RightShoulder);
        Require(hud.ActiveChapter == 1, "Controller next page");
        yield return Tap(GamepadButton.East);
        Require(!Paused && !MenuOpen, "Controller back returns to play");
        yield return Tap(GamepadButton.Start);
        Require(MenuOpen, "Controller pause");
        yield return null;
        yield return Tap(GamepadButton.South);
        Require(!MenuOpen && !Paused, "Controller resume");
        yield return Press(Key.V);
        Require(Player.ThirdPerson, "View change");
        yield return Press(Key.V);
        Require(!Player.ThirdPerson, "Restore first person");
        yield return new WaitForEndOfFrame();
        Require(SameHand(cupped, HandJoints(true)) && SameHand(bareRight, HandJoints(false)), "Poses restored after camera switch");
        var stall = Interactable.Active.Find(x => x.kind == InteractKind.Shop);
        Require(stall != null, "Stall present");
        State.purse = 75;
        State.potions = MaxPotions - 1;
        Interact(stall);
        yield return null;
        yield return Press(Key.Digit1);
        Require(ShopOpen && State.potions == MaxPotions && State.purse == 50, "Buy potion");
        yield return Press(Key.Digit1);
        Require(State.potions == MaxPotions && State.purse == 50, "No charge with full belt");
        yield return Press(Key.Digit0);
        Require(!State.Warded && State.purse == 50, "Cannot buy an expensive necklace with loose change");
        State.purse = Shop.NecklacePrice + 10;
        yield return Press(Key.Digit0);
        Require(ShopOpen && State.Warded && State.purse == 10, "Buy the tenth item with 0");
        yield return Press(Key.Digit0);
        Require(State.Warded && State.purse == 10, "No charge for an active ward");
        State.purse = Shop.ChestCoins;
        State.weapons.Remove("shotgun");
        State.ammo.shotgun = 0;
        yield return Press(Key.Digit9);
        Require(State.weapons.Contains("shotgun") && State.purse == 12, "Buy a shotgun from supplies with one chest");
        yield return Press(Key.Digit8);
        Require(State.ammo.shotgun == 4 && State.purse == 0, "The same chest covers four shells");
        State.purse = 200;
        State.weapons.Remove("bow");
        var arrowsBefore = State.arrows;
        yield return Press(Key.Tab);
        Require(ShopOpen && ShoppingForWeapons && Stock.Length == 9 && Stock[2].id == "bow" &&
            Stock[6].id == "dynamite" && Stock[7] == Shop.Goods[7] && Stock[8] == Shop.Goods[^1] &&
            Stock[8].id == "ibisfeed", "Weapon shelf includes explosives, shells and ibis feed");
        yield return Press(Key.Digit9);
        Require(State.purse == 200 && State.ibisFeed == 0, "Cannot order a recall before the first feeding");
        yield return Press(Key.Digit4);
        Require(State.purse == 200 && State.ammo.shotgun == 4, "No second charge for the same shotgun on the other shelf");
        yield return Press(Key.Digit3);
        Require(State.weapons.Contains("bow") && State.arrows == arrowsBefore + 10 && State.purse == 110, "Buy a missed bow with arrows");
        yield return Press(Key.Digit3);
        Require(State.arrows == arrowsBefore + 10 && State.purse == 110, "No double charge for an owned weapon");
        yield return Press(Key.Tab);
        Require(ShopOpen && !ShoppingForWeapons, "Return to supplies");
        yield return Press(Key.E);
        Require(!ShopOpen && !Paused, "Leave stall");
        var levers = System.Array.Find(Level.puzzles, p => p.hotspot == "levers");
        Require(levers != null && !HasRiddle, "First riddle stays hidden until discovered");
        var panel = View.mechanism;
        var here = Player.transform.position;
        WatchFrom(panel.Station(1),panel.buttons[0].transform.position);
        yield return new WaitForSeconds(.32f);
        Require(Player.Target == panel.buttons[0], "Lamp is targetable");
        yield return Press(Key.E);
        Require(!ChoiceOpen && panel.Play.state.lamp == 1 && !Paused, "Use switches the lamp without pausing");
        // Exercise distinct mouse and pad paths with finite ammo and a
        // loaded pistol. Neither a click nor holding it may fire a round.
        State.weapon="pistol";
        Settings.Current.limitedAmmo=true;
        State.ammo.pistol=17;
        var mouse=InputSystem.AddDevice<Mouse>();
        var optic=panel.buttons[1];
        WatchFrom(panel.Station(1),optic.Shape.bounds.center);
        yield return new WaitForSeconds(.26f);
        Require(Player.Target==optic,"Aiming at the mirror");
        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
        yield return new WaitForSeconds(.34f);
        InputSystem.QueueStateEvent(mouse,new MouseState());
        yield return null;
        yield return null;
        Require(panel.Play.state.bearing==2 && State.ammo.pistol==17,"One mouse turn without a shot");
        var front=panel.transform;
        WatchFrom(panel.Station(1),front.TransformPoint(0,2.92f,0));
        yield return new WaitForSeconds(.275f);
        Require(Player.OnPanel,"Stone between controls");
        InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
        yield return new WaitForSeconds(.14f);
        InputSystem.QueueStateEvent(mouse,new MouseState());
        yield return null;
        InputSystem.RemoveDevice(mouse);
        Require(State.ammo.pistol==17 && panel.Play.revision==2,"Misclick on panel preserves ammo");
        Player.ToggleView();
        WatchFrom(panel.Station(1),optic.Shape.bounds.center);
        for(int i=0;i<9;i++)
        {
            yield return null;
            var delta=Player.view.WorldToViewportPoint(optic.Shape.bounds.center)-new Vector3(.5f,.5f,0);
            var tangent=Mathf.Tan(.5f*Player.view.fieldOfView*Mathf.Deg2Rad);
            Player.transform.Rotate(0,Mathf.Atan(2*delta.x*tangent*Player.view.aspect)*Mathf.Rad2Deg,0);
            Player.Pitch-=Mathf.Atan(2*delta.y*tangent)*Mathf.Rad2Deg;
        }
        yield return new WaitForSeconds(.21f);
        Require(Player.Target==optic,"Shoulder camera can target mirror");
        yield return Tap(GamepadButton.South);
        Require(State.ammo.pistol==17,"Controller keeps ammunition");
        Player.ToggleView();
        Require(panel.Play.state.seals == 1,"Mirror catches the blue disc");
        int oldScore = State.score;
        ApplyRemoteFlag(levers.flag);
        Interact(panel.buttons[0]);
        Player.TeleportTo(here);
        SolvePuzzle(levers);
        Require(!Paused && State.score == oldScore, "Partner completes the open puzzle just once");
        UseGate();
        SubmitWord(" ");
        Require(WordPromptOpen && !string.IsNullOrEmpty(WordFeedback), "Blank answer");
        SubmitWord("sand");
        Require(WordPromptOpen && State.score == oldScore && WordFeedback.Length > 0, "Wrong word keeps the prompt open");
        yield return Press(Key.Escape);
        Require(!Paused && !MenuOpen && !WordPromptOpen, "Step back from riddle without opening pause");
        ReadTablet();
        ReadTablet();
        Require(HasRiddle && State.journal.FindAll(x => x == TabletText(1)).Count == 1, "Tablet revealed and copied once");
        UseGate();
        Require(WordPromptOpen && WordFeedback == "", "Clean answer field on return");
        SubmitWord(" " + Level.word.ToUpperInvariant() + " ");
        SubmitWord(Level.word);
        Require(!WordPromptOpen && State.flags.Contains("word") && State.score == oldScore + 25, "Word awards points only once");
        State.flags.Remove("word");
        UseGate();
        ApplyRemoteFlag("word");
        SubmitWord(Level.word);
        Require(!Paused && State.score == oldScore + 25, "Partner answers the open riddle");
        InputSystem.RemoveDevice(pad);
        InputSystem.RemoveDevice(keyboard);
    }
}
#endif
