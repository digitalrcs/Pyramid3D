// Chat.cs
// Version 2.14: text chat between the two co-op explorers.
//
//   Enter          opens the chat line (the key can be changed: Settings > Controls,
//                  "Text chat"); Enter sends, Esc closes without sending.
//   Up arrow       brings back the last message you sent.
//
// Messages go straight to the other PC over the co-op connection. Nothing is
// saved, and the game's log file never holds them. Each player chooses, in
// Settings > Chat:
//   - text chat on or off (off: nothing is sent or shown),
//   - the word filter (on by default): rude words in the partner's messages
//     show as ***,
//   - hide the partner's messages.
// Parental controls (Parental.cs) can lock text chat off. If either explorer
// has text chat off, neither can send: the stricter setting wins.
//
// A partner sending a flood of messages is slowed: at most five in five seconds.

using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

public class Chat : MonoBehaviour
{
    public static bool Typing;
    public static Chat Instance;
    const int MaxLength = 160;

    struct Line { public string who, text; public float time; public bool mine, system; }
    static readonly List<Line> lines = new List<Line>();
    static readonly Queue<float> partnerTimes = new Queue<float>();
    string draft = "";
    string lastSent = "";
    float openedAt, lastSendTime;
    bool focus;

    public static void Ensure(GameObject host) { if (Instance == null) Instance = host.AddComponent<Chat>(); }

    // ----- Opening and closing -----

    void Update()
    {
        GameController game = GameController.Instance;
        if (Typing && (!Coop.Active || game == null)) Close();
        if (game == null || Typing || !Coop.Active || game.Paused || game.CommandLineOpen || game.MenuClosedFrame == Time.frameCount || game.TitleOpen) return;
        if (Controls.Pressed("Text chat"))
        {
            if (!VoiceChat.TextAllowed)
                System(Parental.Blocks(Parental.Lock.TextChat) ? "Text chat is turned off by parental controls." : "Text chat is off. Turn it on in Settings > Chat.");
            else { Typing = true; openedAt = Time.unscaledTime; draft = ""; focus = false; }
        }
    }

    public static void Close() { Typing = false; GUI.FocusControl(null); }

    // ----- Sending and receiving -----

    void Submit()
    {
        string text = Clean(draft);
        draft = "";
        Close();
        if (text.Length == 0) return;
        if (!VoiceChat.TextAllowed) return;
        if (!VoiceChat.PartnerText) { System(Coop.PartnerName + " has text chat turned off, so the message was not sent."); return; }
        if (Time.unscaledTime - lastSendTime < 0.5f) { System("Wait a moment before sending again."); return; }
        lastSendTime = Time.unscaledTime;
        lastSent = text;
        Coop.Send("CHAT", text);
        Add(Profiles.CurrentSafe, text, true, false);
    }

    // A message from the partner (Coop.cs).
    public static void Receive(string text)
    {
        if (!VoiceChat.TextAllowed || Settings.Current.hidePartnerText) return;    // Dropped, never stored.
        // Slow a flood: at most five messages in five seconds.
        float now = Time.unscaledTime;
        while (partnerTimes.Count > 0 && now - partnerTimes.Peek() > 5f) partnerTimes.Dequeue();
        if (partnerTimes.Count >= 5) return;
        partnerTimes.Enqueue(now);
        text = Clean(text);
        if (text.Length == 0) return;
        if (Settings.Current.chatFilter) text = WordFilter.Apply(text);
        Add(Coop.PartnerName, text, false, false);
        Sound.Play("dial_click", 0.4f, 0f);
    }

    // A note from the game itself in the chat box (not sent anywhere).
    public static void System(string text) => Add("", text, false, true);

    static void Add(string who, string text, bool mine, bool system)
    {
        lines.Add(new Line { who = who, text = text, time = Time.unscaledTime, mine = mine, system = system });
        if (lines.Count > 40) lines.RemoveAt(0);
    }

    public static void Clear() { lines.Clear(); partnerTimes.Clear(); }

    // Keeps ordinary text only: no line breaks, no hidden formatting, a sensible length.
    static string Clean(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        StringBuilder kept = new StringBuilder();
        foreach (char c in text)
        {
            if (char.IsControl(c)) continue;
            kept.Append(c == '<' ? '‹' : c == '>' ? '›' : c);     // No rich-text tags from the other PC.
            if (kept.Length >= MaxLength) break;
        }
        return kept.ToString().Trim();
    }

    // ----- Drawing -----

    void OnGUI()
    {
        GameController game = GameController.Instance;
        if (game == null || game.State == null || IntroFilm.Playing || game.TitleOpen || SettingsScreen.Open || CoopScreen.Open) return;
        if (!Typing && (Hud.Hidden || game.Paused || Event.current.type != EventType.Repaint ||
            lines.Count == 0 || Time.unscaledTime - lines[lines.Count - 1].time >= 18f)) return;
        GUI.depth = -10;
        float scale = Mathf.Max(0.75f, Screen.height / 1080f);
        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(18 * scale), wordWrap = true, richText = true };
        float width = 600 * scale, x = 14 * scale;
        float bottom = Screen.height - 330 * scale;

        // The chat line.
        if (Typing)
        {
            Rect field = new Rect(x, bottom - 44 * scale, width, 40 * scale);
            Color old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.85f);
            GUI.DrawTexture(new Rect(field.x - 4, field.y - 4, field.width + 8, field.height + 8), Texture2D.whiteTexture);
            GUI.color = old;
            Event e = Event.current;
            if (e.type == EventType.KeyDown && Time.unscaledTime - openedAt > 0.15f)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { Submit(); e.Use(); return; }
                if (e.keyCode == KeyCode.Escape) { draft = ""; Close(); e.Use(); return; }
                if (e.keyCode == KeyCode.UpArrow && lastSent.Length > 0) { draft = lastSent; e.Use(); }
            }
            GUI.SetNextControlName("chat");
            GUIStyle input = new GUIStyle(GUI.skin.textField) { fontSize = Mathf.RoundToInt(20 * scale), alignment = TextAnchor.MiddleLeft };
            draft = GUI.TextField(field, draft, MaxLength, input);
            if (!focus) { GUI.FocusControl("chat"); focus = true; }
            GUIStyle hint = new GUIStyle(style) { fontSize = Mathf.RoundToInt(14 * scale) };
            hint.normal.textColor = new Color(0.8f, 0.76f, 0.66f);
            GUI.Label(new Rect(field.x, field.yMax + 6 * scale, width, 22 * scale), "Enter sends · Esc closes · only " + Coop.PartnerName + " sees this", hint);
            bottom = field.y - 8 * scale;
        }

        // The latest lines, newest at the bottom; they fade after 15 seconds unless the chat line is open.
        float y = bottom;
        int shown = 0;
        for (int i = lines.Count - 1; i >= 0 && shown < (Typing ? 10 : 5); i--, shown++)
        {
            Line line = lines[i];
            float alpha = Typing ? 1f : Mathf.Clamp01(1f - (Time.unscaledTime - line.time - 15f) / 3f);
            if (alpha <= 0f) break;
            string shownText = line.system ? "<color=#C8B890><i>" + line.text + "</i></color>"
                : "<color=" + (line.mine ? "#E0B04A" : "#9FD8FF") + ">" + Escape(line.who) + ":</color> " + line.text;
            GUIStyle s = new GUIStyle(style);
            s.normal.textColor = new Color(1f, 0.96f, 0.88f, alpha);
            float height = s.CalcHeight(new GUIContent(shownText), width - 16 * scale);
            y -= height + 4 * scale;
            Color old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.7f * alpha);
            GUI.DrawTexture(new Rect(x, y - 2 * scale, width, height + 4 * scale), Texture2D.whiteTexture);
            GUI.color = new Color(1, 1, 1, alpha);
            GUI.Label(new Rect(x + 8 * scale, y, width - 16 * scale, height), shownText, s);
            GUI.color = old;
        }
    }

    static string Escape(string name) => (name ?? "").Replace("<", "‹").Replace(">", "›");
}

// The optional word filter for the partner's messages: common rude and hateful
// words (also written with numbers or symbols, such as sh1t or f*ck) show as stars.
public static class WordFilter
{
    // Words that are rude however they end (fuck, fucking, fucker...).
    static readonly string[] Roots =
    {
        "fuck", "fuk", "fck", "shit", "cunt", "bitch", "bastard", "asshole", "arsehole", "motherf", "wank", "twat",
        "whore", "slut", "nigg", "faggot", "retard", "dickhead", "bollock", "bullshit", "jackass", "dumbass", "porn",
    };
    // Words that are rude only on their own (so "class", "dickens" and "scrap" stay).
    static readonly string[] Whole =
    {
        "ass", "arse", "dick", "dicks", "cock", "cocks", "prick", "pricks", "tits", "piss", "pissed", "fag", "fags",
        "crap", "damn", "rape", "rapist", "kys", "stfu", "wtf", "milf", "dildo", "spaz",
    };
    static readonly Regex Words = new Regex(@"[\p{L}\p{N}@$!*_]+");

    public static string Apply(string text)
    {
        string result = Words.Replace(text, match => IsRude(match.Value) ? new string('*', match.Value.Length) : match.Value);
        // A phrase that is cruel even with polite words.
        return Regex.Replace(result, @"\bkill\s+(your\s*self|urself|yourself)\b", m => new string('*', m.Value.Length), RegexOptions.IgnoreCase);
    }

    static bool IsRude(string word)
    {
        string plain = Normalise(word);
        if (plain.Length == 0) return false;
        foreach (string root in Roots) if (plain.StartsWith(root) || (root.Length >= 5 && plain.Contains(root))) return true;
        foreach (string whole in Whole) if (plain == whole) return true;
        return false;
    }

    // Lower case, numbers and symbols read as letters, and doubled letters squeezed (fuuuck -> fuck).
    static string Normalise(string word)
    {
        StringBuilder plain = new StringBuilder();
        foreach (char raw in word.ToLowerInvariant())
        {
            char c = raw == '0' ? 'o' : raw == '1' || raw == '!' ? 'i' : raw == '3' ? 'e' : raw == '4' || raw == '@' ? 'a' : raw == '5' || raw == '$' ? 's' : raw == '7' ? 't' : raw == '*' ? 'u' : raw;
            if (!char.IsLetter(c)) continue;
            if (plain.Length >= 2 && plain[plain.Length - 1] == c && plain[plain.Length - 2] == c) continue;
            plain.Append(c);
        }
        string squeezed = plain.ToString();
        // Also try with every double letter made single (fuuck -> fuck, asss -> as), keeping real doubles where they matter.
        return Regex.Replace(squeezed, @"(\p{L})\1+", "$1") is string single && Matches(single) ? single : squeezed;
    }

    static bool Matches(string single)
    {
        foreach (string root in Roots) if (single.StartsWith(root)) return true;
        foreach (string whole in Whole) if (single == whole) return true;
        return false;
    }
}
