// Coop.cs
// Two explorers in one pyramid, over the network. One copy of the game hosts
// (it is the server); the other joins by IP address and port.
//
//   Port: 47515 by default (TCP), changeable in Settings > Co-op. The host
//   tries to open it on the router automatically (UPnP, see Upnp.cs); if the
//   router does not allow that, forward TCP 47515 to the host PC by hand.
//   Games on the same home network can be found without typing an address
//   (UDP port 47516): the searching PC asks on every network it is on, and a
//   host also announces itself every second (version 2.12.2).
//
// How the two games stay together:
//   - Both build the same level from the same layout seed, so every item,
//     door, jar and enemy has the same number (NetIds) on both PCs.
//   - Each PC moves its own explorer and sends where it is ~15 times a second.
//   - The host runs the enemies and sends their positions and health; the
//     joining PC shows them, and sends its blows to the host to apply.
//   - Anything that changes the shared world (a puzzle solved, an item taken,
//     relics laid on the altar, a hidden wall opened, a jar broken, the gate
//     opened, the portal entered) is sent to the other PC, which does the same.
//   - Basic gear is each explorer's own (lamp, weapons, arrows, flasks, potions,
//     shields, armour and healing ankhs; see Weapons.IsPersonal): taking it does not
//     take it from the other explorer, so nobody is left in the dark or unarmed.
//
// Messages are lines of text: TYPE|field|field... . Gameplay messages
// include the level as the final field because object IDs repeat at a portal.
//
// Version 2.14: chat. CHAT carries a text message, CAPS says whether text and
// voice chat are on at each end, VTOKEN gives the joining PC the number that
// marks this session's voice packets, and VO carries a voice frame when UDP
// cannot get through (see Chat.cs and VoiceChat.cs). Chat messages and voice
// are never written to the game's log. Parental controls can turn co-op off.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public enum CoopMode { Off, Host, Client }

public class Coop : MonoBehaviour
{
    public const int DefaultPort = 47515, DiscoveryPort = 47516;
    // Both explorers must support repeat ibis calls and which pouch to spend.
    public static readonly string Version = "10-" + WorldKeys.Revision.ToString(CultureInfo.InvariantCulture);
    public static Coop Instance;
    public static CoopMode Mode = CoopMode.Off;
    public static bool Active => Mode != CoopMode.Off && Instance != null && Instance.connected && Instance.welcomed;
    public static bool IsHost => Mode == CoopMode.Host;
    public static bool IsClient => Mode == CoopMode.Client;

    public static string Status = "";          // Shown on the co-op screen and pause menu.
    public static string PartnerName = "";
    public static RemoteExplorer Partner;
    public static IPAddress RemoteIp;            // The other PC's address (for voice chat).
    int linkPort;
    volatile int generation;
    readonly ConcurrentQueue<(int generation, TcpClient socket, string error)> connections = new ConcurrentQueue<(int, TcpClient, string)>();
    float lastMessage;
#if PYRAMID_QA
    internal static readonly HashSet<string> Signals = new HashSet<string>();
#endif
    public static bool LocalTest => RunOptions.Automated && RunOptions.Has("-localcoop");
    public static bool Internet { get; private set; }

    TcpListener listener;
    TcpClient link;
    StreamWriter writer;
    Thread reader, acceptor;
    volatile bool connected, stopping;
    readonly ConcurrentQueue<(int generation, string line)> inbox = new ConcurrentQueue<(int, string)>();
    float nextSend, nextEnemySend;
    UdpClient discovery;
    bool welcomed;                    // Joining PC: the host's level has been built here.

    static readonly CultureInfo Num = CultureInfo.InvariantCulture;

    // The explorer an enemy at this spot should go after: the nearer of the two.
    public static Transform TargetFor(Vector3 position)
    {
        Transform me = GameController.Instance.Player.transform;
        if (!Active || Partner == null || !Partner.gameObject.activeSelf || Partner.Fallen) return me;
        return (Partner.transform.position - position).sqrMagnitude < (me.position - position).sqrMagnitude ? Partner.transform : me;
    }

    public static void Ensure(GameObject host) { if (Instance == null) Instance = host.AddComponent<Coop>(); }

    // ----- Starting and stopping -----

    public void Host(int port, bool internet = false)
    {
        Stop();
        if (Parental.Blocks(Parental.Lock.Coop)) { Status = "Co-op play is turned off by parental controls."; return; }
        linkPort = port;
        Mode = CoopMode.Host;
        stopping = false;
        try
        {
            listener = new TcpListener(LocalTest ? IPAddress.Loopback : IPAddress.Any, port);
            listener.ExclusiveAddressUse = true;      // A clear error if another program already uses the port.
            listener.Start();
        }
        catch (Exception problem) { Status = "Could not open port " + port + ": " + problem.Message; Mode = CoopMode.Off; return; }
        Status = "Hosting on port " + port + ". Waiting for a second explorer...";
        int session = generation;
        var server = listener;
        acceptor = new Thread(() =>
        {
            try
            {
                TcpClient client = server.AcceptTcpClient();
                Ready(session, client);
            }
            catch (Exception) { }
        }) { IsBackground = true };
        acceptor.Start();
        Internet = internet && !LocalTest;
        if (Internet) Upnp.OpenAsync(port);
        if (!LocalTest) StartDiscoveryResponder(port);
    }

    public void Join(string address, int port)
    {
        Stop();
        if (LocalTest) address = "127.0.0.1";
        if (Parental.Blocks(Parental.Lock.Coop)) { Status = "Co-op play is turned off by parental controls."; return; }
        linkPort = port;
        Mode = CoopMode.Client;
        stopping = false;
        Status = "Connecting to " + address + ":" + port + "...";
        int session = generation;
        new Thread(() =>
        {
            TcpClient client = null;
            try
            {
                client = new TcpClient();
                IAsyncResult attempt = client.BeginConnect(address, port, null, null);
                using (var wait = attempt.AsyncWaitHandle)
                    if (!wait.WaitOne(8000)) throw new TimeoutException("No response. Check the address and port.");
                client.EndConnect(attempt);
                Ready(session, client);
            }
            catch (Exception problem)
            {
                client?.Close();
                connections.Enqueue((session, null, "Could not connect. " + problem.Message));
            }
        }) { IsBackground = true }.Start();
    }

    // Only the main thread replaces the live link. A cancelled connect can finish later.
    void Ready(int session, TcpClient client)
    {
        if (generation != session || stopping) { client.Close(); return; }
        connections.Enqueue((session, client, null));
    }

    bool Attach(TcpClient client, int session)
    {
        if (stopping || generation != session) { client.Close(); return false; }
        client.NoDelay = true;
        client.SendTimeout = 2000;
        lastMessage = Time.realtimeSinceStartup;
        link = client;
        try { RemoteIp = ((IPEndPoint)client.Client.RemoteEndPoint).Address; if (RemoteIp.IsIPv4MappedToIPv6) RemoteIp = RemoteIp.MapToIPv4(); } catch (Exception) { RemoteIp = null; }
        writer = new StreamWriter(client.GetStream(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
        connected = true;
        reader = new Thread(() =>
        {
            try
            {
                StreamReader input = new StreamReader(client.GetStream(), Encoding.UTF8);
                string line;
                while (generation == session && (line = input.ReadLine()) != null)
                    if (generation == session) inbox.Enqueue((session, line));
            }
            catch (Exception) { /* Read interrupted by disconnect. Report it once below. */ }
            if (generation == session) inbox.Enqueue((session, "BYE"));
        }) { IsBackground = true };
        reader.Start();
        return true;
    }

    public void Stop()
    {
        bool wasHost = IsHost, hadPeer = welcomed;
        generation++;
        stopping = true;
        if (connected) { try { Send("BYE"); } catch (Exception) { } }
        connected = false;
        welcomed = false;
        try { link?.Close(); } catch (Exception) { }
        try { listener?.Stop(); } catch (Exception) { }
        try { discovery?.Close(); } catch (Exception) { }
        link = null; listener = null; writer = null; discovery = null;
        if (Mode == CoopMode.Host && Internet) Upnp.CloseAsync();
        Internet = false;
        while (inbox.TryDequeue(out _)) { }
        while (connections.TryDequeue(out var pending)) pending.socket?.Close();
        if (hadPeer && GameController.Instance != null) GameController.Instance.PartnerLeft(wasHost);
        Mode = CoopMode.Off;
        PartnerName = "";
        if (Partner != null) { Partner.gameObject.SetActive(false); Destroy(Partner.gameObject); }
        Partner = null;
        RemoteIp = null;
        if (VoiceChat.Instance != null) VoiceChat.Instance.StopNet();
        Chat.Close();
        Status = "";
    }

    void OnApplicationQuit() => Stop();

    // ----- Sending -----

    static bool LocalToLevel(string message) => message switch
    {
        "VAULT" or "PRESS" or "BOTTLE" or "BURST" or "SYNC" or "EN" or "ACT" or "SPAWN" or "HIT" or "HURT" or "FLAG" or "CLAIM" or "GRANT" or "RECEIVED"
            or "SPIRIT" or "BANISH" or "IBIS" or "IBISKILLS" or "FEED" or "FEEDKEPT" or "IBISRETURN"
            or "RETURN" or "TAKE" or "NICHE" or "DEFEATED" or "BANK" or "WALL" or "JAR" or "DROP" or "GATE" or "WIN" => true,
        _ => false
    };

    public static void Send(params object[] fields)
    {
        if (Instance == null || Instance.writer == null || !Instance.connected) return;
        int session = Instance.generation;
        StringBuilder line = new StringBuilder();
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) line.Append('|');
            object field = fields[i];
            line.Append(field is float f ? f.ToString("0.###", Num) : Convert.ToString(field, Num)?.Replace("|", "/").Replace("\n", " ").Replace("\r", " "));
        }
        if (fields.Length != 0 && LocalToLevel(fields[0] as string))
            line.Append('|').Append(GameController.Instance.State.level);
        var output = Instance.writer;
        if (output == null) return;
        try { lock (output) output.WriteLine(line.ToString()); }
        catch (Exception) { Instance.inbox.Enqueue((session, "BYE")); }
    }

    static float F(string text) => float.Parse(text, Num);
    static int I(string text) => int.Parse(text, Num);

    // ----- Every frame -----

    void Update()
    {
        while (connections.TryDequeue(out var result))
        {
            if (result.generation != generation || stopping) { result.socket?.Close(); continue; }
            if (result.error != null) { Stop(); Status = result.error; continue; }
            try
            {
                if (Attach(result.socket, generation) && IsClient) Send("HELLO", Version, Profiles.CurrentSafe);
            }
            catch (Exception) { result.socket?.Close(); Handle("BYE"); }
        }
        for (int i = 0; i < 128 && inbox.TryDequeue(out var packet); i++)
        {
            if (packet.generation != generation) continue;
            lastMessage = Time.realtimeSinceStartup;
            Handle(packet.line);
        }
        if (connected && Time.realtimeSinceStartup - lastMessage > (welcomed ? 45f : 15f))
        {
            Handle("BYE");
            Status = "Connection timed out. Check both players have the same update.";
        }
        GameController game = GameController.Instance;
        if (!Active || game == null || game.Player == null || game.TitleOpen) return;

        if (Time.unscaledTime >= nextSend)
        {
            nextSend = Time.unscaledTime + 1f / 15f;
            Transform me = game.Player.transform;
            int pose = (game.State.Has("lamp") ? RemoteExplorer.Carry : 0) | (game.State.lampOn ? RemoteExplorer.Lit : 0)
                | (game.Player.Blocking ? RemoteExplorer.Guard : 0) | (game.Player.BowDraw > 0 ? RemoteExplorer.Draw : 0)
                | (game.State.Warded ? RemoteExplorer.Necklace : 0)
                | (game.State.hasShield && (game.Player.Blocking || game.Player.Aiming) ? RemoteExplorer.Shield : 0)
                | (game.Player.Crouching ? RemoteExplorer.Duck : 0) | (game.Player.Jumping ? RemoteExplorer.Jump : 0);
            Send("POS", me.position.x, me.position.y, me.position.z, me.eulerAngles.y, game.State.weapon,
                game.State.level, game.DeathTimer > 0f ? 1 : 0, pose);
        }
        if (IsHost && Time.unscaledTime >= nextEnemySend)
        {
            nextEnemySend = Time.unscaledTime + 0.1f;
            StringBuilder all = new StringBuilder();
            foreach (Mummy enemy in Mummy.All)
            {
                if (enemy.netId == 0 || enemy.Burrowing) continue;
                Vector3 p = enemy.transform.position;
                if (all.Length > 0) all.Append(';');
                all.Append(string.Format(Num, "{0},{1:0.##},{2:0.##},{3:0.##},{4:0},{5:0.#},{6},{7}", enemy.netId, p.x, p.y, p.z, enemy.transform.eulerAngles.y, enemy.health, enemy.NetState, enemy.NetWalking ? 1 : 0));
                if (enemy.Festival != null)
                    all.Append(string.Format(Num,",0,0,{0},{1:0.###},{2:0.###},{3:0.###}",enemy.Festival.casting?1:0,
                        enemy.RoyalWind,enemy.Festival.SipTime,enemy.RoyalStun));
                else if (enemy.Eel != null)
                    all.Append(",0,").Append(enemy.transform.eulerAngles.x.ToString("0.#", Num));
                else if (enemy.Cleansed) all.Append(",1");
            }
            if (all.Length > 0) Send("EN", all.ToString());
            game.View?.haunting?.SendPose();
            game.View?.ibis?.SendPose();
        }
    }

    void Handle(string line)
    {
        string[] f = line.Split('|');
        GameController game = GameController.Instance;
        if (LocalToLevel(f[0]) && (f.Length < 2 || !int.TryParse(f[f.Length - 1], out int floor)
            || game?.State == null || floor != game.State.level)) return;
        // Chat and voice are private: never written to the log.
        if (!welcomed && f[0] != "HELLO" && f[0] != "WELCOME" && f[0] != "VERSION" && f[0] != "BYE") return;
        try
        {
            switch (f[0])
            {
#if PYRAMID_QA
                case "QA": if (RunOptions.Regression && LocalTest && f.Length == 2) Signals.Add(f[1]); break;
#endif
                case "HELLO":       // A second explorer arrives at the host.
                    if (!IsHost || welcomed) break;
                    if (f.Length < 3 || f[1] != Version)
                    {
                        Send("VERSION", Version);
                        bool internet = Internet;
                        Host(linkPort, internet);
                        Status = "Different game versions. Both players need the same update.";
                        break;
                    }
                    welcomed = true;
                    PartnerName = f.Length > 2 ? f[2] : "Explorer";
                    Status = PartnerName + " has joined. Play together!";
                    game.Say(PartnerName + " joins the expedition.", true);
                    SendWelcome();
                    if (!LocalTest) VoiceChat.Instance?.StartHost(RemoteIp, linkPort);
                    break;
                case "VERSION":
                    Stop();
                    Status = "Different game versions. Both players need the same update.";
                    break;
                case "WELCOME":     // The host tells the joining explorer where the expedition stands.
                    if (!IsClient || welcomed) break;
                    if (f.Length != 13 || f[8] != Version || f[12] is not ("0" or "1"))
                    {
                        Stop();
                        Status = "Different game versions. Both players need the same update.";
                        break;
                    }
                    string[] gods = f[4].Split(',');
                    if (!int.TryParse(f[1], out int stage) || stage < 1 || stage > 6 ||
                        !int.TryParse(f[2], out int seed) || seed < 0 ||
                        !int.TryParse(f[3], out int difficulty) || difficulty < 0 || difficulty > 2 ||
                        !int.TryParse(f[11], out int kills) || kills < 0 || kills > GameState.IbisLimit ||
                        gods.Length != 5 || !new HashSet<string>(gods).SetEquals(GameController.GodNames))
                    {
                        Stop();
                        Status = "The host sent an invalid expedition. Try hosting a new game.";
                        break;
                    }
                    PartnerName = f[6];
                    bool peaceful = f.Length > 7 && f[7] == "1";
                    // Version 2.14: a parent's "no fighting" lock only joins Peaceful expeditions.
                    if (!peaceful && Parental.Blocks(Parental.Lock.Fighting))
                    {
                        Send("SAY", "This explorer can only join Peaceful expeditions (parental controls). Host a Peaceful expedition to play together.");
                        Stop();
                        Status = PartnerName + "'s expedition has fighting, and parental controls allow only Peaceful expeditions.";
                        break;
                    }
                    Status = "Joined " + PartnerName + "'s expedition.";
                    game.StartCoopExpedition(stage, seed, difficulty, gods, peaceful, f[9] == "1", f[10] == "1", kills, f[12] == "1");
                    welcomed = true;
                    foreach (string flag in f[5].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) game.ApplyRemoteFlag(flag);
                    break;
                case "SYNC":        // What has already happened on this level.
                    if (!IsClient) break;
                    foreach (string id in f[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) NetIds.RemoveTaken(I(id));
                    foreach (string relic in f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) game.ApplyRemoteBank(relic);
                    foreach (string id in f[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) NetIds.OpenWall(I(id));
                    if (f.Length > 4 && f[4] == "1") game.ApplyRemoteGate();
                    break;
                case "POS":
                    if ((IsClient && !welcomed) || f.Length < 8) break;
                    if (I(f[6]) != game.State.level) { if (Partner) Partner.Hide(); break; }
                    Vector3 at = new Vector3(F(f[1]), F(f[2]), F(f[3]));
                    float yaw = F(f[4]);
                    if (!(at.sqrMagnitude < 1e8f) || !(Mathf.Abs(yaw) < 1e5f)) break;
                    if (!Partner) Partner = RemoteExplorer.Create(PartnerName);
                    Partner.SetTarget(at, yaw, f[5], f[7] == "1", f.Length >= 9 ? I(f[8]) & RemoteExplorer.PoseMask : 0);
                    break;
                case "ACT": if (Partner != null) Partner.Act(f[1]); break;
                case "EN":
                    if (!IsClient || !welcomed) break;
                    foreach (string entry in f[1].Split(';'))
                    {
                        string[] e = entry.Split(',');
                        Mummy enemy = Mummy.FindNet(I(e[0]));
                        if (enemy != null) enemy.ApplyNetState(new Vector3(F(e[1]), F(e[2]), F(e[3])), F(e[4]), F(e[5]), I(e[6]), e[7] == "1",
                            e.Length > 8 && e[8] == "1", e.Length > 9 ? F(e[9]) : 0);
                        if (enemy && e.Length==14) enemy.PoseFestival(F(e[10]),F(e[11]),F(e[12]),F(e[13]));
                    }
                    break;
                case "SPAWN":       // Anubis's swarm or a wandering scarab.
                    if (IsClient && f.Length == 9 && I(f[2]) == (int)EnemyKind.Scarab && Mummy.FindNet(I(f[1])) == null)
                    {
                        Mummy spawned = Mummy.Spawn(new Vector3(F(f[3]), F(f[4]), F(f[5])), game.View.root, "coop", F(f[6]), EnemyKind.Scarab, f[7] == "1", replicatedId: I(f[1]));
                        if (spawned)
                        {
                            spawned.netId = I(f[1]);
                            if (!spawned.Roaming) spawned.Wake();
                        }
                    }
                    break;
                case "HIT":         // The joining explorer struck an enemy; the host applies it.
                    if (IsHost) Mummy.FindNet(I(f[1]))?.TakeHit(F(f[2]), new Vector3(F(f[5]), F(f[6]), F(f[7])), f[3] == "1", f[4] == "-" ? null : f[4], true);
                    break;
                case "HURT":        // An enemy's blow reached this explorer.
                    game.Player.ReceiveHit(F(f[1]), new Vector3(F(f[2]), F(f[3]), F(f[4])), f[5] == "1", null);
                    break;
                case "ASSIST": game.State.cheated = true; game.SaveSoon(); break;
                case "BOTTLE":
                case "BURST":
                    if (IsClient && f.Length == 8)
                    {
                        var bottleAt = new Vector3(F(f[1]), F(f[2]), F(f[3]));
                        var v = new Vector3(F(f[4]), F(f[5]), F(f[6]));
                        if (!(bottleAt.sqrMagnitude < 1000000 && v.sqrMagnitude < 1600)) break;
                        if (f[0]=="BOTTLE") WineBottle.Launch(game.View, bottleAt, v, true);
                        else if (game.View.vintage) game.View.vintage.Burst(bottleAt,v.normalized);
                    }
                    break;
                case "PRESS":
                    if (IsHost && f.Length == 4 && game.View.mechanism)
                        game.View.mechanism.Press(I(f[1]), true, I(f[2]));
                    break;
                case "VAULT":
                    if (IsClient && f.Length == 4 && game.View.mechanism)
                        game.View.mechanism.Receive(f[1], I(f[2]));
                    break;
                case "PULL":
                    if (IsHost && f.Length == 3) game.PullLever(I(f[1]), I(f[2]), true);
                    break;
                case "LEVERS":
                    if (IsClient && f.Length == 4) game.DisplayPull(I(f[1]), I(f[2]), I(f[3]));
                    break;
                case "FLAG": game.ApplyRemoteFlag(f[1]); break;
                case "FEED":
                    if (IsHost && f.Length == 5) IbisFeed.Request(game, new Vector3(F(f[1]), F(f[2]), F(f[3])));
                    break;
                case "IBISRETURN":
                    if (IsClient && f.Length == 6 && f[1] is "0" or "1")
                        IbisFeed.Accept(game, new Vector3(F(f[2]), F(f[3]), F(f[4])), f[1] == "1");
                    break;
                case "FEEDKEPT":
                    if (IsClient && game.View.feedRequestedUntil > 0)
                    {
                        game.View.feedRequestedUntil = 0;
                        game.Say("Your pouch was kept. Check the ground and your ibis before calling again.");
                    }
                    break;
                case "IBISKILLS":
                    if (IsClient && f.Length == 3 && int.TryParse(f[1], out int total))
                        game.View?.ibis?.RecordHunt(game, total);
                    break;
                case "IBIS":
                    if (IsClient && f.Length == 9)
                        game.View?.ibis?.ReceivePose(new Vector3(F(f[1]), F(f[2]), F(f[3])),
                            F(f[4]), F(f[5]), F(f[6]), f[7] == "1");
                    break;
                case "SPIRIT":
                    if (IsClient && f.Length == 10)
                        game.View?.haunting?.ReceivePose(I(f[1]), new Vector3(F(f[2]), F(f[3]), F(f[4])),
                            F(f[5]), F(f[6]), F(f[7]), f[8] == "1");
                    break;
                case "BANISH":
                    if (IsHost && f.Length == 4 && Partner && Partner.BareHands && !Partner.Fallen)
                        game.View?.haunting?.PartnerPunch(Partner.transform, I(f[1]), f[2] == "1");
                    break;
                case "CLAIM": game.GrantPickup(I(f[1])); break;
                case "GRANT": game.ReceivePickup(I(f[1]), f[2]); break;
                case "RECEIVED": case "RETURN": game.ResolveClaim(I(f[1]), f[0] == "RECEIVED"); break;
                case "TAKE": NetIds.RemoveTaken(I(f[1])); break;
                case "NICHE": game.SyncNiche(I(f[1]), f[2]); break;
                case "DEFEATED":
                    if (IsClient)
                        foreach (string token in f[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            Mummy fallen = Mummy.FindNet(I(token));
                            if (fallen != null && fallen.Roaming) fallen.Burrow();
                            else if (fallen != null) fallen.RestoreDefeat();
                        }
                    break;
                case "BANK": game.ApplyRemoteBank(f[1]); break;
                case "WALL": NetIds.OpenWall(I(f[1])); break;
                case "JAR": NetIds.BreakJar(I(f[1])); break;
                case "DROP": if (IsClient) game.ApplyRemoteDrop(f[1], new Vector3(F(f[2]), F(f[3]), F(f[4])), I(f[5])); break;
                case "JOURNAL": game.ReceiveJournal(f[1]); break;
                case "GATE": game.ApplyRemoteGate(); break;
                case "PORTAL": game.ApplyRemotePortal(I(f[1])); break;
                case "WIN": if (game.State.level == 6) game.ApplyRemoteWin(); break;
                case "INVQ": case "INV": case "GIVE": case "RECEIPT": case "ASK": case "KEEP": PartnerTrade.Handle(game, f); break;
                case "CHAT": Chat.Receive(f[1]); break;                                       // Version 2.14: text chat.
                case "CAPS": VoiceChat.PartnerText = f[1] == "1"; VoiceChat.PartnerVoice = f[2] == "1"; break;
                case "VTOKEN": if (IsClient) VoiceChat.Instance?.StartClient(RemoteIp, linkPort, I(f[1])); break;
                case "VO": VoiceChat.Instance?.ReceiveTcp(I(f[1]), I(f[2]), f[3]); break;
                case "SAY": game.Say("<color=#9FD8FF>" + PartnerName + ":</color> " + f[1], true); break;
                case "BYE":
                    if (!connected && Mode == CoopMode.Off) break;
                    game.Say((PartnerName.Length > 0 ? PartnerName : "The other explorer") + " has left the expedition.", true);
                    bool wasHost = IsHost;
                    bool reopen = Internet;
                    int port = linkPort;
                    Stop();
                    if (wasHost) Host(port, reopen);
                    else Status = "The host left. Your own expedition is unchanged.";
                    break;
            }
        }
        catch (Exception problem) { Debug.LogWarning("[Coop] Could not process message: " + problem.GetType().Name); }
    }

    // The host tells a new arrival (or both, after a new level) everything needed to build the same level.
    public static void SendWelcome()
    {
        if (!IsHost || !Active) return;
        GameController game = GameController.Instance;
        GameState s = game.State;
        Debug.Log("[Coop] sending welcome for level " + s.level);
        Send("WELCOME", s.level, s.layoutSeed, s.difficulty, string.Join(",", s.gods), string.Join(",", s.flags), Profiles.CurrentSafe, s.peaceful ? 1 : 0, Version, s.expandedRooms ? 1 : 0, s.ibisFriend ? 1 : 0, s.ibisKills, s.deepStore ? 1 : 0);
        if (s.cheated) Send("ASSIST");
        Send("SYNC", string.Join(",", NetIds.Taken), string.Join(",", s.banked), string.Join(",", NetIds.OpenedWalls), game.LevelFinished ? 1 : 0);
        game.SendLateJoinState();
        if (game.View.mechanism) game.View.mechanism.Share();
        if (game.View.vintage) game.View.vintage.Share();
        if (game.View.levers && game.View.levers.Progress > 0 && !game.View.levers.Open)
            Send("LEVERS", s.level, game.View.levers.Progress, -1);
        foreach (Mummy enemy in Mummy.All)
            if (enemy.Roaming && !enemy.IsDead) enemy.SendSpawn();
        // A guest joining during the lift received the old layout and open gate.
        if (game.Passage.Departing) Send("PORTAL", s.level);
    }

    // ----- Finding games on the home network -----

    void StartDiscoveryResponder(int port)
    {
        try
        {
            discovery = new UdpClient();
            discovery.ExclusiveAddressUse = false;
            discovery.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            discovery.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            discovery.EnableBroadcast = true;
            string name = Profiles.CurrentSafe;
            string hostId = Guid.NewGuid().ToString("N").Substring(0, 8);    // Tells one host's answers on several networks apart from another host.
            // Version 2.12.2: the host also announces itself every second on every network,
            // so a searching PC hears it even if its own question went out the wrong way.
            UdpClient announcer = discovery;
            new Thread(() =>
            {
                byte[] beacon = Encoding.UTF8.GetBytes("PYRAMID3D!|" + port + "|" + name + "|" + hostId);
                while (!stopping && discovery == announcer)
                {
                    if (!connected)
                        foreach (IPAddress target in BroadcastAddresses())
                            try { announcer.Send(beacon, beacon.Length, new IPEndPoint(target, DiscoveryPort)); } catch (Exception) { }
                    Thread.Sleep(1000);
                }
            }) { IsBackground = true }.Start();
            new Thread(() =>
            {
                try
                {
                    while (!stopping && discovery != null)
                    {
                        IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = discovery.Receive(ref from);
                        if (Encoding.UTF8.GetString(data) == "PYRAMID3D?" && !connected)
                        {
                            byte[] reply = Encoding.UTF8.GetBytes("PYRAMID3D!|" + port + "|" + name + "|" + hostId);
                            discovery.Send(reply, reply.Length, from);
                        }
                    }
                }
                catch (Exception) { }
            }) { IsBackground = true }.Start();
        }
        catch (Exception problem) { Debug.LogWarning("[Coop] LAN discovery unavailable: " + problem.Message); }
    }

    public struct Found { public string address, name, id; public int port; }

    // Asks the home network for hosted games; answers arrive within about a second.
    public static List<Found> Search()
    {
        List<Found> found = new List<Found>();
        if (LocalTest) return found;
        // Also listen for hosts announcing themselves (port shared with a host on this PC).
        UdpClient hear = null;
        try
        {
            hear = new UdpClient();
            hear.ExclusiveAddressUse = false;
            hear.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            hear.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            hear.Client.ReceiveTimeout = 200;
        }
        catch (Exception problem) { Debug.LogWarning("[Coop] Cannot hear announcements: " + problem.Message); hear = null; }
        try
        {
            using (UdpClient ask = new UdpClient { EnableBroadcast = true })
            {
                byte[] question = Encoding.UTF8.GetBytes("PYRAMID3D?");
                // Version 2.12.2: ask on every network, not only Windows's first one. A PC with
                // virtual adapters (Hyper-V, WSL, VPNs, VMware) can send 255.255.255.255 out of
                // one of those instead of the home Wi-Fi, so each network's own broadcast address
                // (for example 192.168.5.255) is asked too.
                foreach (IPAddress target in BroadcastAddresses())
                    try { ask.Send(question, question.Length, new IPEndPoint(target, DiscoveryPort)); }
                    catch (SocketException) { }
                ask.Client.ReceiveTimeout = 200;
                string home = LocalAddress();
                DateTime until = DateTime.Now.AddMilliseconds(2200);     // Long enough to hear two announcements.
                while (DateTime.Now < until)
                {
                    foreach (UdpClient socket in new[] { ask, hear })
                    {
                        if (socket == null) continue;
                        try
                        {
                            IPEndPoint from = new IPEndPoint(IPAddress.Any, 0);
                            string[] reply = Encoding.UTF8.GetString(socket.Receive(ref from)).Split('|');
                            if (reply.Length < 2 || reply[0] != "PYRAMID3D!" || IsThisPc(from.Address) ||
                                !int.TryParse(reply[1], out int port) || port < 1024 || port > 65535) continue;
                            Found game = new Found { address = from.Address.ToString(), port = port, name = reply.Length > 2 ? reply[2] : "Explorer", id = reply.Length > 3 ? reply[3] : from.Address.ToString() };
                            int same = found.FindIndex(g => g.id == game.id);
                            // One host heard on several networks: keep the address on this PC's home network.
                            if (same < 0) found.Add(game);
                            else if (SameNetwork(game.address, home) && !SameNetwork(found[same].address, home)) found[same] = game;
                        }
                        catch (SocketException) { }
                    }
                }
            }
        }
        catch (Exception problem) { Debug.LogWarning("[Coop] Search failed: " + problem.Message); }
        try { hear?.Close(); } catch (Exception) { }
        Debug.Log("[Coop] Search found " + found.Count + " game(s).");
        return found;
    }

    // True when two addresses share the first three numbers (the same home network).
    static bool SameNetwork(string a, string b) => a.Substring(0, Math.Max(0, a.LastIndexOf('.'))) == b.Substring(0, Math.Max(0, b.LastIndexOf('.')));

    // A game hosted on this same PC is not one to join (its announcements are heard too),
    // unless this copy was started with -allowmultiple for testing.
    static bool IsThisPc(IPAddress address)
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-allowmultiple") >= 0) return false;
        if (IPAddress.IsLoopback(address)) return true;
        try { return Array.Exists(Dns.GetHostAddresses(Dns.GetHostName()), a => a.Equals(address)); }
        catch (Exception) { return false; }
    }

    // 255.255.255.255 and the broadcast address of every working IPv4 network on this PC.
    static List<IPAddress> BroadcastAddresses()
    {
        List<IPAddress> all = new List<IPAddress> { IPAddress.Broadcast };
        try
        {
            foreach (System.Net.NetworkInformation.NetworkInterface adapter in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                if (adapter.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                foreach (System.Net.NetworkInformation.UnicastIPAddressInformation info in adapter.GetIPProperties().UnicastAddresses)
                {
                    if (info.Address.AddressFamily != AddressFamily.InterNetwork || info.IPv4Mask == null) continue;
                    byte[] address = info.Address.GetAddressBytes(), mask = info.IPv4Mask.GetAddressBytes();
                    if (address[0] == 169 && address[1] == 254) continue;      // No network behind it (no DHCP answer).
                    for (int i = 0; i < 4; i++) address[i] = (byte)(address[i] | ~mask[i]);
                    IPAddress broadcast = new IPAddress(address);
                    if (!all.Contains(broadcast)) all.Add(broadcast);
                }
            }
        }
        catch (Exception problem) { Debug.LogWarning("[Coop] Could not list the networks: " + problem.Message); }
        return all;
    }

    // This PC's address on the home network (for the host to tell a friend nearby).
    public static string LocalAddress()
    {
        try
        {
            using (Socket probe = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
            {
                probe.Connect("8.8.8.8", 65530);
                return ((IPEndPoint)probe.LocalEndPoint).Address.ToString();
            }
        }
        catch (Exception) { return "unknown"; }
    }
}

// Numbers for the things both PCs must agree on, given in the order the level
// is built (so they match on both PCs). Things made later during play are local.
public static class NetIds
{
    public static bool Building;                    // True while WorldBuilder builds a level.
    static int next;
    static readonly Dictionary<int, GameObject> objects = new Dictionary<int, GameObject>();
    public static readonly List<int> Taken = new List<int>();
    public static readonly List<int> OpenedWalls = new List<int>();

    static int extra;
    public static void Reset() { next = 0; extra = 750000; nextDrop = 1000000; objects.Clear(); Taken.Clear(); OpenedWalls.Clear(); }

    public static int Assign(GameObject target)
    {
        if (!Building || target == null) return 0;
        int id = ++next;
        objects[id] = target;
        WorldKeys.Object(id, target.name);
        return id;
    }

    // Added pickups use a separate range to preserve legacy network indices for migration.
    public static void TagExtra(GameObject target)
    {
        int id = ++extra;
        objects.Add(id, target);
        WorldKeys.Object(id, target.name);
        target.AddComponent<NetTag>().id = id;
    }

    public static GameObject Find(int id) => objects.TryGetValue(id, out GameObject found) ? found : null;

    public static int IdOf(GameObject target)
    {
        NetTag tag = target != null ? target.GetComponentInParent<NetTag>() : null;
        return tag != null ? tag.id : 0;
    }

    public static void Tag(GameObject target) { int id = Assign(target); if (id != 0) target.AddComponent<NetTag>().id = id; }

    // Things dropped while playing (an enemy's loot) get numbers from a separate range.
    // The host numbers them and tells the other explorer (DROP), who uses the same number.
    static int nextDrop = 1000000;
    public static int TagDrop(GameObject target, int id = 0)
    {
        if (target == null) return 0;
        if (id == 0) id = ++nextDrop;
        objects[id] = target;
        target.AddComponent<NetTag>().id = id;
        if (Taken.Contains(id)) UnityEngine.Object.Destroy(target);   // Already picked up by the other explorer.
        return id;
    }

    public static void RemoveTaken(int id)
    {
        if (!Taken.Contains(id)) Taken.Add(id);
        GameObject thing = Find(id);
        if (thing != null) { thing.SetActive(false); UnityEngine.Object.Destroy(thing); }
    }

    public static void OpenWall(int id)
    {
        if (!OpenedWalls.Contains(id)) OpenedWalls.Add(id);
        GameObject wall = Find(id);
        if (wall != null) wall.GetComponent<HiddenWall>()?.Open(true);
    }

    public static void BreakJar(int id)
    {
        GameObject jar = Find(id);
        if (jar != null) jar.GetComponent<Breakable>()?.Break(jar.transform.position + Vector3.up, true);
    }
}

public class NetTag : MonoBehaviour { public int id; }
