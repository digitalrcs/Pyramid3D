// VoiceChat.cs
// Version 2.14: talking to the other explorer in co-op.
//
// Privacy: the voice goes straight from one PC to the other over the co-op
// connection. Nothing is recorded, saved or sent to any server, and the game's
// log never holds what was said. Voice chat is off until the player turns it
// on (Settings > Chat), and parental controls can lock it off (Parental.cs).
//
// Talking:
//   Push to talk (the default): hold B on the keyboard, or hold D-pad down on a
//   controller (a quick tap of D-pad down still asks for a hint).
//   Open mic: the game sends your voice whenever you speak (a noise gate
//   listens for speech; its level is set in Settings > Chat).
//
// The microphone's sound is cleaned before it is sent:
//   - a high-pass filter takes out rumble and hum below about 80 Hz,
//   - an automatic level evens out quiet and loud voices (it can be turned off),
//   - noise suppression quietens the hiss and hum between words,
//   - a soft limiter stops loud shouts from crackling.
// In open mic the gate listens less keenly while the partner is talking, so a
// partner's voice coming out of speakers is not sent back to them as an echo.
// Headphones stop echo completely.
//
// The network: voice packets go by UDP on the co-op port (47515), which never
// waits for a late packet, so a lost one costs 20 ms, not a stall. If UDP cannot
// get through (a strict router), the voice goes over the co-op TCP link instead.
// The packing is in VoiceCodec.cs and the smooth playback in VoiceStream.cs.
//
// Testing aid: "-nomic" never opens the microphone.
// Developer console: "voicetest [FILE]" sends a made-up voice as if it came from
// the microphone (and saves it to FILE), "netsim LOSS JITTER" pretends the network loses LOSS per
// cent of packets and delays them by up to JITTER ms, and "voicestats" reports.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;

public class VoiceChat : MonoBehaviour
{
    public static VoiceChat Instance;
    const int Frame = VoiceCodec.FrameSamples;

    public static void Ensure(GameObject host) { if (Instance == null) Instance = host.AddComponent<VoiceChat>(); }

    // ----- What the HUD and the settings screen show -----
    public static bool Transmitting;            // This explorer's voice is going out now.
    public static float LevelDb = -90f;         // Microphone level after the volume setting (dB).
    public static float FloorDb = -70f;         // Background noise level heard by the microphone.
    public static float GateDb = -42f;          // Open mic: speech above this is sent.
    public static bool GateOpen;
    public static string MicProblem = "";
    public static bool PartnerText, PartnerVoice;   // What the partner has turned on (CAPS).
    public static bool PartnerSpeaking => Instance != null && Instance.partner.Speaking;
    public static float MeterWantedUntil;        // The settings screen shows the level meter.
    public static bool ForceTcp;                 // Developer console "netsim ... tcp": pretend UDP is blocked.
    public static bool UsingUdp => !ForceTcp && Instance != null && Instance.remote != null && VoiceStream.NowMs - Instance.lastUdpHeard < 3000;

    // The microphone test: record a few seconds, then hear them as the partner would.
    public enum TestStage { Off, Recording, Playing }
    public static TestStage Test = TestStage.Off;
    static readonly bool NoMic = Array.IndexOf(Environment.GetCommandLineArgs(), "-nomic") >= 0;   // Testing aid: never open the microphone.
    public static float TestUntil;
    const float TestSeconds = 4f;

    // This explorer may talk and listen (setting on and not locked by a parent).
    public static bool VoiceAllowed => Settings.Current.voiceChat && !Parental.Blocks(Parental.Lock.VoiceChat);
    public static bool TextAllowed => Settings.Current.textChat && !Parental.Blocks(Parental.Lock.TextChat);

    readonly VoiceStream partner = new VoiceStream(true);
    readonly VoiceStream testStream = new VoiceStream(false);
    VoicePlayer partnerPlayer, testPlayer;

    void Start()
    {
        partnerPlayer = VoicePlayer.Create("Partner voice", transform, partner);
        testPlayer = VoicePlayer.Create("Microphone test", transform, testStream);
    }

    void OnDestroy() { StopMic(); StopNet(); }
    void OnApplicationQuit() { StopMic(); StopNet(); }

    void Update()
    {
        UpdateCaps();
        UpdateMicrophone();
        ReceiveVoice();
        UpdateTest();
        if (Coop.Active && remote != null && VoiceStream.NowMs > nextPing) { nextPing = VoiceStream.NowMs + 1000; SendUdp(Ping(), 9); }
        partnerPlayer.Volume = Settings.Current.mutePartner ? 0f : Settings.Current.partnerVolume * Settings.Current.voice;
        testPlayer.Volume = Settings.Current.voice;
    }

    // ----- Telling the partner what is turned on -----

    string capsSent = "";

    void UpdateCaps()
    {
        if (!Coop.Active) { capsSent = ""; return; }
        string caps = (TextAllowed ? "1" : "0") + "|" + (VoiceAllowed ? "1" : "0");
        if (caps == capsSent) return;
        capsSent = caps;
        Coop.Send("CAPS", TextAllowed ? 1 : 0, VoiceAllowed ? 1 : 0);
    }

    // ----- The microphone -----

    AudioClip mic;
    string micDevice;
    int micRate, micRead;
    float micStarted;
    float lastNonZero;
    readonly List<float> source = new List<float>();     // Microphone samples waiting to be turned into 16 kHz.
    readonly List<float> voice = new List<float>();      // 16 kHz samples waiting to fill a frame.
    double sourcePos;
    float boxSum; readonly Queue<float> box = new Queue<float>();

    bool MicWanted =>
        !Parental.Blocks(Parental.Lock.VoiceChat) && fake == null && !NoMic &&
        Settings.Current.voiceChat && (Coop.Active || Test == TestStage.Recording || Time.unscaledTime < MeterWantedUntil);

    void UpdateMicrophone()
    {
        bool wanted = MicWanted;
        string device = ChosenDevice();
        if (mic != null && (!wanted || device != micDevice)) StopMic();
        if (wanted && mic == null) StartMic(device);
        if (fake != null && Coop.Active) ReadFake();
        else if (mic != null) ReadMic();
        else { LevelDb = -90f; GateOpen = false; if (Transmitting) EndTalk(); }
    }

    // The microphone picked in the settings, or null for Windows's default.
    public static string ChosenDevice()
    {
        string chosen = Settings.Current.micDevice;
        if (string.IsNullOrEmpty(chosen)) return null;
        return Array.IndexOf(Microphone.devices, chosen) >= 0 ? chosen : null;
    }

    void StartMic(string device)
    {
        if (Microphone.devices.Length == 0) { MicProblem = "No microphone found. Plug one in, or check Windows Settings > Privacy > Microphone."; return; }
        Microphone.GetDeviceCaps(device, out int min, out int max);
        // Ask for 16 kHz when the microphone can give it (Windows converts with good quality).
        micRate = (min == 0 && max == 0) || (VoiceCodec.Rate >= min && VoiceCodec.Rate <= max) ? VoiceCodec.Rate : max;
        mic = Microphone.Start(device, true, 2, micRate);
        if (mic == null) { MicProblem = "The microphone could not be started."; return; }
        micRate = mic.frequency;
        micDevice = device;
        micRead = 0;
        micStarted = Time.unscaledTime;
        lastNonZero = Time.unscaledTime;
        source.Clear(); voice.Clear(); box.Clear(); boxSum = 0f; sourcePos = 0;
        MicProblem = "";
        Debug.Log("[Voice] Microphone on: " + (device ?? "Windows default") + " at " + micRate + " Hz");
    }

    void StopMic()
    {
        if (mic == null) return;
        Microphone.End(micDevice);
        Destroy(mic);
        mic = null;
        if (Transmitting) EndTalk();
        Debug.Log("[Voice] Microphone off");
    }

    void ReadMic()
    {
        int at = Microphone.GetPosition(micDevice);
        if (at < 0) return;
        int length = mic.samples;
        int count = (at - micRead + length) % length;
        if (count == 0)
        {
            if (Time.unscaledTime - micStarted > 2f && Time.unscaledTime - lastNonZero > 2f)
                MicProblem = "The microphone sends no sound. In Windows Settings > Privacy > Microphone, let desktop apps use it.";
            return;
        }
        float[] part = new float[count];
        if (micRead + count <= length) mic.GetData(part, micRead);
        else
        {
            float[] first = new float[length - micRead], second = new float[count - first.Length];
            mic.GetData(first, micRead);
            mic.GetData(second, 0);
            first.CopyTo(part, 0);
            second.CopyTo(part, first.Length);
        }
        micRead = at;
        bool sound = false;
        foreach (float s in part) if (s != 0f) { sound = true; break; }
        if (sound) { lastNonZero = Time.unscaledTime; if (MicProblem.StartsWith("The microphone sends")) MicProblem = ""; }
        else if (Time.unscaledTime - lastNonZero > 3f) MicProblem = "The microphone sends no sound. In Windows Settings > Privacy > Microphone, let desktop apps use it.";
        AddSamples(part, micRate);
    }

    // Developer console "voicetest": a made-up voice (a buzzing vowel with a wavering pitch,
    // spoken in syllables) stands in for the microphone for a few seconds. It is also saved
    // to a WAV file when a path is given, to compare with what the partner hears.
    public void StartFake(string savePath)
    {
        int rate = VoiceCodec.Rate;
        float[] samples = new float[rate * 5];
        double phase = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate;
            float pitch = 130f + 25f * Mathf.Sin(t * 1.3f * Mathf.PI * 2f) + 4f * Mathf.Sin(t * 5.5f * Mathf.PI * 2f);
            phase += pitch / rate;
            float voiceSound = 0f;
            for (int h = 1; h <= 24; h++) voiceSound += Mathf.Sin((float)(phase * h * Mathf.PI * 2.0)) / h * (h < 4 ? 1f : 0.6f);
            float syllable = Mathf.Max(0f, Mathf.Sin(t * 3.2f * Mathf.PI * 2f));
            float word = t % 1.6f < 1.2f ? 1f : 0f;          // Short pauses between words.
            samples[i] = voiceSound * 0.12f * syllable * word;
        }
        if (!string.IsNullOrEmpty(savePath)) VoiceTap.SaveWav(savePath, samples, rate);
        fake = samples;
        fakeAt = 0;
        fakeClock = 0f;
        source.Clear(); voice.Clear(); box.Clear(); boxSum = 0f; sourcePos = 0;
    }

    float[] fake; int fakeAt;
    public static bool Faking => Instance != null && Instance.fake != null;
    float fakeClock;

    void ReadFake()
    {
        fakeClock += Time.unscaledDeltaTime;
        int count = Mathf.Min(Mathf.FloorToInt(fakeClock * VoiceCodec.Rate), fake.Length - fakeAt);
        if (count <= 0) return;
        fakeClock -= count / (float)VoiceCodec.Rate;
        float[] part = new float[count];
        Array.Copy(fake, fakeAt, part, 0, count);
        fakeAt += count;
        AddSamples(part, VoiceCodec.Rate);
        if (fakeAt >= fake.Length) { fake = null; fakeClock = 0f; }
    }

    // Turns microphone samples into 16 kHz (averaging first, so high hiss does not fold down).
    void AddSamples(float[] samples, int rate)
    {
        if (rate == VoiceCodec.Rate) voice.AddRange(samples);
        else
        {
            double ratio = rate / (double)VoiceCodec.Rate;
            int width = Mathf.Max(1, (int)ratio);
            foreach (float s in samples)
            {
                box.Enqueue(s); boxSum += s;
                if (box.Count > width) boxSum -= box.Dequeue();
                source.Add(boxSum / box.Count);
            }
            while (sourcePos + 1 < source.Count)
            {
                int i = (int)sourcePos;
                float t = (float)(sourcePos - i);
                voice.Add(Mathf.Lerp(source[i], source[i + 1], t));
                sourcePos += ratio;
            }
            int used = Mathf.Min((int)sourcePos, source.Count);
            source.RemoveRange(0, used);
            sourcePos -= used;
        }
        while (voice.Count >= Frame)
        {
            float[] frame = voice.GetRange(0, Frame).ToArray();
            voice.RemoveRange(0, Frame);
            ProcessFrame(frame);
        }
        if (voice.Count > Frame * 50) voice.Clear();     // Never let a backlog build up.
    }

    // ----- Cleaning the sound, and deciding whether to send it -----

    float highIn, highOut;                  // High-pass filter state.
    float autoGain = 1f, speechLevel = 0.1f;
    float suppress = 1f;                    // Noise suppression gain at the end of the last frame.
    float gateHold;                         // Seconds the open-mic gate stays open after speech.
    float talkTail;                         // Push to talk: keeps sending briefly after the key is let go.
    bool wasTalking;
    ushort seq;
    VoiceCodec.State coder;
    readonly byte[] packet = new byte[12 + VoiceCodec.FrameBytes];
    float padHeldSince = -1f;

    void ProcessFrame(float[] frame)
    {
        SettingsData s = Settings.Current;
        // Rumble and hum out (about 80 Hz), then the player's volume setting.
        float sum = 0f;
        for (int i = 0; i < Frame; i++)
        {
            float x = frame[i];
            highOut = 0.969f * (highOut + x - highIn);
            highIn = x;
            frame[i] = highOut * s.micVolume;
            sum += frame[i] * frame[i];
        }
        float rms = Mathf.Sqrt(sum / Frame);
        LevelDb = rms > 0.00001f ? 20f * Mathf.Log10(rms) : -100f;

        // Background noise: drops quickly to a quiet moment, creeps up slowly (1 dB a second).
        FloorDb = LevelDb < FloorDb ? Mathf.Lerp(FloorDb, LevelDb, 0.3f) : FloorDb + 0.02f;
        FloorDb = Mathf.Clamp(FloorDb, -90f, -25f);
        bool speech = LevelDb > FloorDb + 10f;

        // Open mic: speech above the chosen level opens the gate. While the partner is
        // talking it listens less keenly, so their voice from speakers is not sent back.
        GateDb = Mathf.Max(s.openMicLevel, FloorDb + 9f) + (PartnerSpeaking ? 10f : 0f);
        if (LevelDb > GateDb) gateHold = 0.45f;
        else gateHold = Mathf.Max(0f, gateHold - VoiceCodec.FrameMs / 1000f);
        GateOpen = gateHold > 0f;

        // Automatic level: bring speech towards a steady loudness (at most four times louder).
        if (s.autoMicLevel && speech)
        {
            speechLevel = Mathf.Lerp(speechLevel, Mathf.Max(rms, 0.001f), 0.08f);
            autoGain = Mathf.Lerp(autoGain, Mathf.Clamp(0.08f / speechLevel, 0.5f, 4f), 0.05f);
        }
        float gain = s.autoMicLevel ? autoGain : 1f;

        // Noise suppression: quieten what is barely above the background, smoothly.
        float target = 1f;
        if (s.noiseSuppression) target = Mathf.Clamp01(Mathf.InverseLerp(FloorDb + 4f, FloorDb + 12f, LevelDb)) * 0.88f + 0.12f;
        for (int i = 0; i < Frame; i++)
        {
            float g = Mathf.Lerp(suppress, target, i / (float)Frame) * gain;
            float x = frame[i] * g;
            // Soft limiter: no harsh clipping on a shout.
            float size = Mathf.Abs(x);
            if (size > 0.9f) x = Mathf.Sign(x) * (0.9f + 0.1f * (float)Math.Tanh((size - 0.9f) / 0.1f));
            frame[i] = x;
        }
        suppress = target;

        if (Test == TestStage.Recording) { RecordTest(frame); return; }
        Send(frame);
    }

    bool PushToTalkHeld()
    {
        GameController game = GameController.Instance;
        bool typing = Chat.Typing || (game != null && (game.ConsoleOpen || game.CommandLineOpen || game.WordPromptOpen)) || SettingsScreen.Open;
        bool key = !typing && Controls.Held("Push to talk");
        Gamepad pad = Gamepad.current;
        bool padHeld = pad != null && pad.dpad.down.isPressed && game != null && !game.Paused;
        if (padHeld && padHeldSince < 0f) padHeldSince = Time.unscaledTime;
        if (!padHeld) padHeldSince = -1f;
        return key || padHeld;
    }

    // Was D-pad down held long enough to count as talking (not a tap for a hint)?
    public static bool PadTalkedRecently => Instance != null && Instance.lastPadTalk > Time.unscaledTime - 0.1f;
    float lastPadTalk;

    void Send(float[] frame)
    {
        SettingsData s = Settings.Current;
        bool ptt = PushToTalkHeld();
        if (padHeldSince >= 0f && Time.unscaledTime - padHeldSince > 0.3f) lastPadTalk = Time.unscaledTime;
        if (ptt) talkTail = 0.2f; else talkTail = Mathf.Max(0f, talkTail - VoiceCodec.FrameMs / 1000f);
        bool wants = Faking || (s.voiceMode == 0 ? ptt || talkTail > 0f : GateOpen);
        bool talking = wants && Coop.Active && VoiceAllowed;
        if (wants && ptt && !partnerVoiceWarned && Coop.Active && !PartnerVoice)
        {
            partnerVoiceWarned = true;
            Chat.System(Coop.PartnerName + " has voice chat turned off, so they cannot hear you.");
        }
        if (talking && !PartnerVoice) talking = false;      // The stricter setting wins: no sending to someone who cannot listen.
        if (talking)
        {
            int flags = wasTalking ? 0 : VoiceStream.StartFlag;
            SendFrame(frame, flags);
            wasTalking = true;
        }
        else if (wasTalking) EndTalk();
        Transmitting = talking;
    }

    bool partnerVoiceWarned;

    // Marks the end of a spell of talking with one quiet frame, so the partner stops cleanly.
    void EndTalk()
    {
        SendFrame(new float[Frame], VoiceStream.EndFlag);
        wasTalking = false;
        Transmitting = false;
    }

    void SendFrame(float[] frame, int flags)
    {
        seq++;
        packet[0] = (byte)'P'; packet[1] = 2;
        WriteToken(packet);
        packet[6] = (byte)(seq & 0xFF); packet[7] = (byte)(seq >> 8);
        packet[8] = (byte)flags;
        VoiceCodec.Encode(frame, packet, 9, ref coder);
        int length = 9 + VoiceCodec.FrameBytes;
        if (UsingUdp) SendUdp(packet, length);
        else Coop.Send("VO", seq, flags, Convert.ToBase64String(packet, 9, VoiceCodec.FrameBytes));
        sentFrames++;
    }

    // ----- The microphone test -----

    readonly List<byte[]> testFrames = new List<byte[]>();

    public static void StartTest()
    {
        if (Instance == null) return;
        Instance.testFrames.Clear();
        Instance.testStream.Clear();
        Test = TestStage.Recording;
        TestUntil = Time.unscaledTime + TestSeconds;
    }

    void RecordTest(float[] frame)
    {
        // Recorded as it would be sent: in open mic, only what opens the gate.
        bool sends = Settings.Current.voiceMode == 0 || GateOpen;
        byte[] packed = new byte[VoiceCodec.FrameBytes];
        VoiceCodec.Encode(sends ? frame : new float[Frame], packed, 0, ref coder);
        testFrames.Add(packed);
    }

    void UpdateTest()
    {
        if (Test == TestStage.Recording && Time.unscaledTime > TestUntil)
        {
            // Play the recording back through the same packing the partner hears.
            for (int i = 0; i < testFrames.Count; i++)
            {
                float[] pcm = new float[Frame];
                VoiceCodec.Decode(testFrames[i], 0, pcm);
                testStream.Push(i, i == testFrames.Count - 1 ? VoiceStream.EndFlag : 0, pcm);
            }
            Test = TestStage.Playing;
            TestUntil = Time.unscaledTime + testFrames.Count * VoiceCodec.FrameMs / 1000f + 0.5f;
        }
        else if (Test == TestStage.Playing && Time.unscaledTime > TestUntil) Test = TestStage.Off;
        if (Test == TestStage.Recording && Parental.Blocks(Parental.Lock.VoiceChat)) Test = TestStage.Off;
    }

    // ----- The network -----

    UdpClient udp;
    Thread udpThread;
    volatile IPEndPoint remote;
    IPAddress partnerAddress;
    volatile int token;
    volatile bool netRunning;
    double lastUdpHeard = -10000, nextPing;
    readonly ConcurrentQueue<byte[]> udpIn = new ConcurrentQueue<byte[]>();
    int sentFrames;

    void WriteToken(byte[] data)
    {
        int t = token;
        data[2] = (byte)t; data[3] = (byte)(t >> 8); data[4] = (byte)(t >> 16); data[5] = (byte)(t >> 24);
    }

    byte[] Ping() { byte[] ping = new byte[9]; ping[0] = (byte)'P'; ping[1] = 1; WriteToken(ping); return ping; }

    // Host: a second explorer has joined. Opens the voice port and tells them the session number.
    public void StartHost(IPAddress partnerIp, int port)
    {
        StopNet(false);
        token = new System.Random().Next(1, int.MaxValue);
        partnerAddress = partnerIp;
        OpenUdp(port);
        Coop.Send("VTOKEN", token);
    }

    // Joining PC: the host has sent the session number; start sending pings so the
    // host (and its router) learn where to send voice back.
    public void StartClient(IPAddress hostIp, int port, int sessionToken)
    {
        StopNet(false);
        token = sessionToken;
        partnerAddress = hostIp;
        OpenUdp(0);
        if (hostIp != null && hostIp.AddressFamily == AddressFamily.InterNetwork) remote = new IPEndPoint(hostIp, port);
        nextPing = 0;
    }

    void OpenUdp(int port)
    {
        try { udp = new UdpClient(new IPEndPoint(IPAddress.Any, port)); }
        catch (Exception problem)
        {
            Debug.LogWarning("[Voice] UDP port " + port + " unavailable (" + problem.Message + "); voice will use the co-op link.");
            try { udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)); } catch (Exception) { udp = null; return; }
        }
        // Windows: an unreachable partner must not stop the receiving loop.
        try { udp.Client.IOControl(-1744830452, new byte[] { 0 }, null); } catch (Exception) { }
        netRunning = true;
        UdpClient socket = udp;
        udpThread = new Thread(() => ReceiveLoop(socket)) { IsBackground = true };
        udpThread.Start();
    }

    void ReceiveLoop(UdpClient socket)
    {
        while (netRunning && socket == udp)
        {
            try
            {
                IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = socket.Receive(ref from);
                if (data.Length < 9 || data[0] != 'P') continue;
                int t = data[2] | (data[3] << 8) | (data[4] << 16) | (data[5] << 24);
                if (t != token || t == 0) continue;
                if (partnerAddress != null && !from.Address.Equals(partnerAddress)) continue;   // Only the partner's PC.
                remote = from;               // Where to reply (it may change if the router moves it).
                lastUdpHeard = VoiceStream.NowMs;
                if (data[1] == 2 && data.Length >= 9 + VoiceCodec.FrameBytes) udpIn.Enqueue(data);
            }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) { if (!netRunning) break; }
            catch (Exception) { }
        }
    }

    void SendUdp(byte[] data, int length)
    {
        IPEndPoint to = remote;
        if (udp == null || to == null || token == 0) return;
        try { udp.Send(data, length, to); } catch (Exception) { }
    }

    // Closes the voice port. "forget": the partner has gone (forget what they had turned on).
    public void StopNet(bool forget = true)
    {
        netRunning = false;
        try { udp?.Close(); } catch (Exception) { }
        udp = null;
        remote = null;
        token = 0;
        partnerAddress = null;
        partner.Clear();
        while (udpIn.TryDequeue(out _)) { }
        if (forget) { PartnerText = PartnerVoice = false; partnerVoiceWarned = false; }
        if (Transmitting) { wasTalking = false; Transmitting = false; }
    }

    // A voice frame by TCP (when UDP cannot get through).
    public void ReceiveTcp(int seq16, int flags, string base64)
    {
        byte[] data = new byte[9 + VoiceCodec.FrameBytes];
        byte[] body = Convert.FromBase64String(base64);
        if (body.Length != VoiceCodec.FrameBytes) return;
        data[6] = (byte)(seq16 & 0xFF); data[7] = (byte)(seq16 >> 8); data[8] = (byte)flags;
        Array.Copy(body, 0, data, 9, body.Length);
        udpIn.Enqueue(data);
    }

    // Developer console "netsim": pretend the network loses and delays packets.
    public static float SimLoss, SimJitterMs;
    readonly List<KeyValuePair<double, byte[]>> delayed = new List<KeyValuePair<double, byte[]>>();
    readonly System.Random dice = new System.Random();

    void ReceiveVoice()
    {
        double now = VoiceStream.NowMs;
        while (udpIn.TryDequeue(out byte[] data))
        {
            if (SimLoss > 0f && dice.NextDouble() * 100.0 < SimLoss) continue;
            if (SimJitterMs > 0f) { delayed.Add(new KeyValuePair<double, byte[]>(now + dice.NextDouble() * SimJitterMs, data)); continue; }
            Play(data);
        }
        for (int i = 0; i < delayed.Count; i++)
            if (delayed[i].Key <= now) { Play(delayed[i].Value); delayed.RemoveAt(i); i--; }
    }

    void Play(byte[] data)
    {
        if (!VoiceAllowed || Settings.Current.mutePartner) return;     // Muted: the voice is dropped, not stored.
        int seq16 = data[6] | (data[7] << 8);
        float[] pcm = new float[Frame];
        VoiceCodec.Decode(data, 9, pcm);
        partner.Push(seq16, data[8], pcm);
    }

    // For the developer console.
    public static string Stats()
    {
        if (Instance == null) return "Voice chat is not running.";
        VoiceStream p = Instance.partner;
        return "Voice: " + (UsingUdp ? "UDP" : "TCP link") + ", sent " + Instance.sentFrames + " frames, received " + p.Received
            + ", lost " + p.Lost + ", late " + p.Late + ", covered " + p.Covered + ", rebuffers " + p.Rebuffers
            + ", jitter " + p.JitterMs.ToString("0") + " ms, buffer target " + (p.TargetFrames * VoiceCodec.FrameMs).ToString("0") + " ms"
            + ". Mic " + LevelDb.ToString("0") + " dB, noise " + FloorDb.ToString("0") + " dB.";
    }

    // Developer console "voicerec": saves what the partner's voice sounded like to a WAV file.
    public static void Record(string path, float seconds) { if (Instance != null) Instance.StartCoroutine(Instance.RecordPartner(path, seconds)); }
    System.Collections.IEnumerator RecordPartner(string path, float seconds)
    {
        VoiceTap tap = partnerPlayer.gameObject.AddComponent<VoiceTap>();
        yield return new WaitForSecondsRealtime(seconds);
        float[] samples = tap.Take();
        Destroy(tap);
        VoiceTap.SaveWav(path, samples, AudioSettings.outputSampleRate);
        Debug.Log("[Voice] Saved " + samples.Length + " samples of the partner's voice to " + path);
    }
}

// Developer aid: copies what an audio source plays (after VoicePlayer) for "voicerec".
public class VoiceTap : MonoBehaviour
{
    readonly List<float> taken = new List<float>();
    void OnAudioFilterRead(float[] data, int channels)
    {
        lock (taken) for (int i = 0; i < data.Length; i += channels) taken.Add(data[i]);
    }
    public float[] Take() { lock (taken) return taken.ToArray(); }

    public static void SaveWav(string path, float[] samples, int rate)
    {
        using (System.IO.BinaryWriter w = new System.IO.BinaryWriter(System.IO.File.Create(path)))
        {
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + samples.Length * 2);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(samples.Length * 2);
            foreach (float s in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
        }
    }
}
