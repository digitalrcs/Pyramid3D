#if PYRAMID_QA
using System.Collections;
using System.IO;
using UnityEngine;

public partial class GameController
{
    IEnumerator CheckAudio()
    {
        var score = GetComponent<Music>();
        var settings = Settings.Current;
        Require(!Sound.Muted && !settings.classicMusic, "Orchestra selected");
        Require(Music.BlendSeconds(6) == 3 && Music.BlendSeconds(4) == 2 &&
            Music.BlendSeconds(10) == 5 && Music.BlendSeconds(84) == 5, "Short pieces overlap by half, other pieces by five seconds");
        yield return new WaitForSecondsRealtime(2.8f);
        Require(score.Part(0).clip.name == "court" && score.Part(0).isPlaying && score.Part(0).volume > .1f, "Court on the front page");
        Sound.Play("seal", .3f);
        SettingsScreen.Show();
        SettingsScreen.Page = 2;
        yield return new WaitForSecondsRealtime(1);
        ScreenCapture.CaptureScreenshot(Path.Combine(RunOptions.DataRoot, "audio-page.png"));
        GetComponent<SettingsScreen>().Preview(2);
        yield return new WaitForSecondsRealtime(.72f);
        Require(SettingsScreen.PreviewingVoice && score.Duck < .6f, "Listen to dialogue on the front page");
        yield return new WaitForSecondsRealtime(2.5f);
        SettingsScreen.Open = false;
        Require(Profiles.Create("Music") && StartExpedition(1) && !State.peaceful, "Audio expedition");
        // Creating an explorer loads its own settings instance.
        settings = Settings.Current;
        yield return null;
        var room = FindAnyObjectByType<TombAudio>();
        var recording = Player.view.gameObject.AddComponent<MixProbe>();
        recording.Begin();
        yield return new WaitForSecondsRealtime(3);
        Require(room && room.BedCount == 3, "Only three environmental loops");
        string[] expected = { "dune", "vault", "reservoir" };
        for (int i = 0; i < expected.Length; i++)
            Require(room.Bed(i).clip && room.Bed(i).clip.name == expected[i], "Ambient loop " + expected[i]);
        Require(Sound.Clip("fire_burst") && Sound.Clip("fireball"), "Fire weapons still have effects");
        Require(room.Bed(0).volume > .1f, "Wind in the camp");
        int cursor = score.Part(0).timeSamples;
        for (int i = 0; i < 5; i++)
        {
            var src = score.Part(i);
            Debug.Log($"[Mix] {src.clip.name} {src.timeSamples} / {src.clip.samples} at {src.clip.frequency} Hz");
            Require(src.isPlaying && Mathf.Abs(src.timeSamples - cursor) < src.clip.frequency * .04f &&
                Mathf.Abs(src.clip.length - 96) < .01f, "All arrangements share a downbeat");
        }
        for (int i = 0; i < 7; i++)
        {
            Sound.Step(i, false, i < 3 ? Player.transform.position : Vector3.one * 300f);
            yield return new WaitForSecondsRealtime(.39f);
        }
        Sound.Play("relic", .83f, 0);
        yield return new WaitForSecondsRealtime(2);
        Voice.Speak("gate_wrong");
        yield return new WaitForSecondsRealtime(.6f);
        Require(Voice.Speaking && score.Duck <= .5f, "Speech takes precedence over music");
        settings.voice = 0;
        yield return null;
        yield return null;
        Require(!Voice.Speaking, "Dialogue slider affects a line already playing");
        yield return new WaitForSecondsRealtime(.4f);
        settings.voice = 1;
        Voice.Speak("gate_ask");
        yield return new WaitForSecondsRealtime(4);
        Sound.Play("puzzle", .65f, 0);
        yield return new WaitForSecondsRealtime(1);
        GetComponent<Hud>().OpenPage(3);
        yield return new WaitForSecondsRealtime(.35f);
        float frozen = Time.time;
        float playing = score.Part(0).time;
        yield return new WaitForSecondsRealtime(1.4f);
        Require(Time.time == frozen && score.Part(0).time > playing + 1, "The music clock continues during solo pause");
        settings.ambience = 0;
        Music.SetVolume(0);
        yield return null;
        yield return null;
        for (int i = 0; i < 5; i++) Require(score.Part(i).volume == 0, "Mute music in pause");
        for (int i = 0; i < room.BedCount; i++) Require(room.Bed(i).volume == 0, "Mute ambience in pause");
        yield return new WaitForSecondsRealtime(1);
        GetComponent<Hud>().ClosePage();
        settings.ambience = .8f;
        Music.SetVolume(.6f);
        yield return new WaitForSecondsRealtime(.5f);
        var player = Player.transform.position;
        var test = new GameObject("QA corridor");
        Vector3 fixedPoint = player - Vector3.forward * 5 + Vector3.right * 1.83f;
        var trap = Trap.CheckRoll(test.transform, fixedPoint);
        yield return new WaitForSecondsRealtime(.3f);
        Require(trap.Rolling && trap.transform.position == fixedPoint, "Rolling emitter leaves its start fixed");
        settings.effects = 0;
        yield return null;
        yield return null;
        Require(trap.GetComponentInChildren<AudioSource>().volume == 0, "Rolling sound follows effects slider");
        settings.effects = 1;
        yield return new WaitForSecondsRealtime(2.6f);
        Require(trap.ResetRoll && trap.transform.position == fixedPoint, "Boulder returns to its original trigger");
        Destroy(test);
        var enemy = Mummy.Spawn(player + Vector3.forward * 6, View.root, State.room);
        enemy.Wake();
        // Keep the actor registered as a live threat while holding it in view.
        Mummy.Frozen = true;
        yield return new WaitForSecondsRealtime(3);
        Debug.Log($"[Mix] Pursuit {score.Part(3).volume:F3} calm {score.Part(0).volume:F3} with {Mummy.All.Count} actors");
        Require(enemy && enemy.IsHunting && score.Part(3).volume > .1f && score.Part(0).volume < .1f, "Danger takes over");
        var boss = Mummy.Spawn(player + Vector3.forward * 5 - Vector3.right * 2, View.root, State.room, 1, EnemyKind.Boss);
        boss.Wake();
        yield return new WaitForSecondsRealtime(3);
        Debug.Log($"[Mix] Guardian {score.Part(4).volume:F3} pursuit {score.Part(3).volume:F3}");
        Require(score.Part(4).volume > .09f && score.Part(3).volume == 0f, "Guardian takes precedence");
        Destroy(enemy.gameObject);
        Destroy(boss.gameObject);
        Mummy.Frozen = false;
        yield return new WaitForSecondsRealtime(4);
        Require(score.Part(3).volume == 0 && score.Part(0).volume > .1f, "Exploration returns after danger");
        Sound.Play("gate_open", 1f, 0f);
        yield return new WaitForSecondsRealtime(4);
        Voice.Speak("gate_open");
        yield return new WaitForSecondsRealtime(5);
        settings.classicMusic = true;
        yield return new WaitForSecondsRealtime(2.2f);
        Require(score.Part(0).clip.name == "music_tomb" && score.Part(0).isPlaying, "Classic selection");
        score.Part(0).time = score.Part(0).clip.length - 5.5f;
        MenuOpen = true;
        yield return new WaitForSecondsRealtime(1.8f);
        Require(score.PieceIndex == 1 && score.Part(0).volume > 0 && score.Part(1).volume > 0, "Classic overlap while paused");
        yield return new WaitForSecondsRealtime(4.5f);
        Require(score.PieceIndex == 1 && !score.Part(0).isPlaying && score.Part(1).isPlaying, "Single transition");
        MenuOpen = false;
        float peak = recording.Save();
        Require(peak > .02f && peak < 1f, "Audible mix with peak headroom");
        Settings.Save();
        Settings.Load();
        Require(Settings.Current.classicMusic && Settings.Current.ambience == .8f, "Music settings survive reload");
        var classicFilm = Resources.Load<AudioClip>("Music/music_intro");
        Require(classicFilm && classicFilm.channels == 2 && Mathf.Abs(classicFilm.length - 61f) < .01f,
            "Classic film cue reaches the title and completes its fade before the ending cuts");
        Settings.Current.classicMusic = false;
        Music.SetVolume(0);
        IntroFilm.Play(gameObject, null);
        float deadline = Time.realtimeSinceStartup + 15f;
        while (IntroFilm.CurrentShot == "preparing" && Time.realtimeSinceStartup < deadline) yield return null;
        yield return new WaitForSecondsRealtime(.35f);
        var film = GetComponent<IntroFilm>();
        Require(film && film.ScoreAt(0), "Intro respects music mute");
        Require(film.AirAt(.8f), "Film location sound independent of score");
        AudioClip prepared = score.Part(0).clip;
        Require(prepared && prepared.name == "shadow" && !score.Part(0).isPlaying,
            "The first gameplay stem is loaded but silent behind the film");
        Settings.Current.ambience = 0f;
        Music.SetVolume(.5f);
        yield return new WaitForSecondsRealtime(3);
        Require(film.ScoreAt(.45f), "Film picks up live slider changes");
        Require(film.AirAt(0f), "Film ambience mute independent of score");
        film.SkipForTest();
        yield return new WaitForSecondsRealtime(1.2f);
        Require(!IntroFilm.Playing && Player.view.enabled && Player.view.GetComponent<AudioListener>().enabled,
            "Skipping restores the player camera and listener");
        Require(score.Part(0).clip == prepared && score.Part(0).isPlaying && score.Part(0).volume > 0,
            "Gameplay starts on the prepared mix after a skip");
    }
}
#endif
