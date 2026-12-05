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
// Messages are lines of text: TYPE|field|field...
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
    public const string Version = "1";
    public static Coop Instance;
    public static CoopMode Mode = CoopMode.Off;
    public static bool Active => Mode != CoopMode.Off && Instance != null && Instance.connected;
    public static bool IsHost => Mode == CoopMode.Host;
    public static bool IsClient => Mode == CoopMode.Client;

    public static string Status = "";          // Shown on the co-op screen and pause menu.
    public static string PartnerName = "";
    public static RemoteExplorer Partner;
    public static IPAddress RemoteIp;            // The other PC's address (for voice chat).
    int linkPort;

    TcpListener listener;
    TcpClient link;
    StreamWriter writer;
    Thread reader, acceptor;
    volatile bool connected, stopping;
    readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
    float nextSend, nextEnemySend;
    UdpClient discovery;
    readonly HashSet<string> firstOfKind = new HashSet<string>();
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

    public void Host(int port)
    {
        Stop();
        if (Parental.Blocks(Parental.Lock.Coop)) { Status = "Co-op play is turned off by parental controls."; return; }
        linkPort = port;
        Mode = CoopMode.Host;
        stopping = false;
        try
        {
            listener = new TcpListener(IPAddress.Any, port);
            listener.ExclusiveAddressUse = true;      // A clear error if another program already uses the port.
            listener.Start();
        }
        catch (Exception problem) { Status = "Could not open port " + port + ": " + problem.Message; Mode = CoopMode.Off; return; }
        Status = "Hosting on port " + port + ". Waiting for a second explorer...";
        acceptor = new Thread(() =>
        {
            try
            {
                TcpClient client = listener.AcceptTcpClient();
                Attach(client);
            }
            catch (Exception) { }
        }) { IsBackground = true };
        acceptor.Start();
        Upnp.OpenAsync(port);
        StartDiscoveryResponder(port);
    }

    public void Join(string address, int port)
    {
        Stop();
        if (Parental.Blocks(Parental.Lock.Coop)) { Status = "Co-op play is turned off by parental controls."; return; }
        linkPort = port;
        Mode = CoopMode.Client;
        stopping = false;
        Status = "Connecting to " + address + ":" + port + "...";
        new Thread(() =>
        {
            try
            {
                TcpClient client = new TcpClient();
                IAsyncResult attempt = client.BeginConnect(address, port, null, null);
                if (!attempt.AsyncWaitHandle.WaitOne(8000)) { client.Close(); Status = "No answer from " + address + ":" + port + ". Check the address, the port and the host's router."; Mode = CoopMode.Off; return; }
                client.EndConnect(attempt);
                Attach(client);
                Send("HELLO", Version, Profiles.CurrentSafe);
            }
            catch (Exception problem) { Status = "Could not connect: " + problem.Message; Mode = CoopMode.Off; }
        }) { IsBackground = true }.Start();
    }

    void Attach(TcpClient client)
    {
        client.NoDelay = true;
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
                while (!stopping && (line = input.ReadLine()) != null) inbox.Enqueue(line);
            }
            catch (Exception problem) { Debug.LogWarning("[Coop] Link closed: " + problem.Message); }
            if (!stopping) inbox.Enqueue("BYE");
        }) { IsBackground = true };
        reader.Start();
    }

    public void Stop()
    {
        stopping = true;
        if (connected) { try { Send("BYE"); } catch (Exception) { } }
        connected = false;
        welcomed = false;
        try { link?.Close(); } catch (Exception) { }
        try { listener?.Stop(); } catch (Exception) { }
        try { discovery?.Close(); } catch (Exception) { }
        link = null; listener = null; writer = null; discovery = null;
        if (Mode == CoopMode.Host) Upnp.CloseAsync();
        Mode = CoopMode.Off;
        if (Partner != null) Destroy(Partner.gameObject);
        Partner = null;
        RemoteIp = null;
        if (VoiceChat.Instance != null) VoiceChat.Instance.StopNet();
        Chat.Close();
        Status = "";
    }

    void OnApplicationQuit() => Stop();

    // ----- Sending -----

    public static void Send(params object[] fields)
    {
        if (Instance == null || Instance.writer == null || !Instance.connected) return;
        StringBuilder line = new StringBuilder();
        for (int i = 0; i < fields.Length; i++)
        {
            if (i > 0) line.Append('|');
            object field = fields[i];
            line.Append(field is float f ? f.ToString("0.###", Num) : Convert.ToString(field, Num)?.Replace("|", "/").Replace("\n", " "));
        }
        try { lock (Instance.writer) Instance.writer.WriteLine(line.ToString()); }
        catch (Exception problem) { Debug.LogWarning("[Coop] Send failed: " + problem.Message); Instance.inbox.Enqueue("BYE"); }
    }

    static float F(string text) => float.Parse(text, Num);
    static int I(string text) => int.Parse(text, Num);

    // ----- Every frame -----

    void Update()
    {
        while (inbox.TryDequeue(out string line)) Handle(line);
        GameController game = GameController.Instance;
        if (!Active || game == null || game.Player == null || game.TitleOpen) return;

        if (Time.unscaledTime >= nextSend)
        {
            nextSend = Time.unscaledTime + 1f / 15f;
            Transform me = game.Player.transform;
            Send("POS", me.position.x, me.position.y, me.position.z, me.eulerAngles.y, game.State.weapon, game.State.level, game.DeathTimer > 0f ? 1 : 0);
        }
        if (IsHost && Time.unscaledTime >= nextEnemySend)
        {
            nextEnemySend = Time.unscaledTime + 0.1f;
            StringBuilder all = new StringBuilder();
            foreach (Mummy enemy in Mummy.All)
            {
                if (enemy.netId == 0) continue;
                Vector3 p = enemy.transform.position;
                if (all.Length > 0) all.Append(';');
                all.Append(string.Format(Num, "{0},{1:0.##},{2:0.##},{3:0.##},{4:0},{5:0.#},{6},{7}", enemy.netId, p.x, p.y, p.z, enemy.transform.eulerAngles.y, enemy.health, enemy.NetState, enemy.NetWalking ? 1 : 0));
            }
            if (all.Length > 0) Send("EN", all.ToString());
        }
    }

    void Handle(string line)
    {
        string[] f = line.Split('|');
        GameController game = GameController.Instance;
        // Chat and voice are private: never written to the log.
        bool privateMessage = f[0] == "CHAT" || f[0] == "VO" || f[0] == "VTOKEN";
        if (!privateMessage && ((f[0] != "POS" && f[0] != "EN") || firstOfKind.Add(f[0]))) Debug.Log("[Coop] received " + (line.Length > 120 ? line.Substring(0, 120) + "..." : line));
        try
        {
            switch (f[0])
            {
                case "HELLO":       // A second explorer arrives at the host.
                    PartnerName = f.Length > 2 ? f[2] : "Explorer";
                    Status = PartnerName + " has joined. Play together!";
                    game.Say(PartnerName + " joins the expedition.", true);
                    SendWelcome();
                    VoiceChat.Instance?.StartHost(RemoteIp, linkPort);
                    break;
                case "WELCOME":     // The host tells the joining explorer where the expedition stands.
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
                    game.StartCoopExpedition(I(f[1]), I(f[2]), I(f[3]), f[4].Split(','), peaceful);
                    welcomed = true;
                    foreach (string flag in f[5].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) game.ApplyRemoteFlag(flag);
                    break;
                case "SYNC":        // What has already happened on this level.
                    foreach (string id in f[1].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) NetIds.RemoveTaken(I(id));
                    foreach (string relic in f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) game.ApplyRemoteBank(relic);
                    foreach (string id in f[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) NetIds.OpenWall(I(id));
                    if (f.Length > 4 && f[4] == "1") game.ApplyRemoteGate();
                    break;
                case "POS":
                    if (IsClient && !welcomed) break;
                    if (Partner == null) Partner = RemoteExplorer.Create(PartnerName);
                    if (I(f[6]) == game.State.level) Partner.SetTarget(new Vector3(F(f[1]), F(f[2]), F(f[3])), F(f[4]), f[5], f[7] == "1");
                    else Partner.Hide();
                    break;
                case "ACT": if (Partner != null) Partner.Act(f[1]); break;
                case "EN":
                    if (!IsClient || !welcomed) break;
                    foreach (string entry in f[1].Split(';'))
                    {
                        string[] e = entry.Split(',');
                        Mummy enemy = Mummy.FindNet(I(e[0]));
                        if (enemy != null) enemy.ApplyNetState(new Vector3(F(e[1]), F(e[2]), F(e[3])), F(e[4]), F(e[5]), I(e[6]), e[7] == "1");
                    }
                    break;
                case "SPAWN":       // An enemy the host made while playing (Anubis's scarabs).
                    if (IsClient && Mummy.FindNet(I(f[1])) == null)
                    {
                        Mummy spawned = Mummy.Spawn(new Vector3(F(f[3]), F(f[4]), F(f[5])), game.View.root, "coop", F(f[6]), (EnemyKind)I(f[2]));
                        spawned.netId = I(f[1]);
                        spawned.Wake();
                    }
                    break;
                case "HIT":         // The joining explorer struck an enemy; the host applies it.
                    if (IsHost) Mummy.FindNet(I(f[1]))?.TakeHit(F(f[2]), new Vector3(F(f[5]), F(f[6]), F(f[7])), f[3] == "1", f[4] == "-" ? null : f[4], true);
                    break;
                case "HURT":        // An enemy's blow reached this explorer.
                    game.Player.ReceiveHit(F(f[1]), new Vector3(F(f[2]), F(f[3]), F(f[4])), f[5] == "1", null);
                    break;
                case "FLAG": game.ApplyRemoteFlag(f[1]); break;
                case "TAKE": NetIds.RemoveTaken(I(f[1])); break;
                case "BANK": game.ApplyRemoteBank(f[1]); break;
                case "WALL": NetIds.OpenWall(I(f[1])); break;
                case "JAR": NetIds.BreakJar(I(f[1])); break;
                case "DROP": game.ApplyRemoteDrop(f[1], new Vector3(F(f[2]), F(f[3]), F(f[4])), I(f[5])); break;   // Loot an enemy dropped at the host.
                case "JOURNAL": if (!game.State.journal.Contains(f[1])) game.State.journal.Add(f[1]); break;
                case "GATE": game.ApplyRemoteGate(); break;
                case "PORTAL": game.ApplyRemotePortal(I(f[1])); break;
                case "WIN": game.ApplyRemoteWin(); break;
                case "INVQ": case "INV": case "GIVE": case "ASK": case "KEEP": PartnerTrade.Handle(game, f); break;   // Trading (PartnerTrade.cs).
                case "CHAT": Chat.Receive(f[1]); break;                                       // Version 2.14: text chat.
                case "CAPS": VoiceChat.PartnerText = f[1] == "1"; VoiceChat.PartnerVoice = f[2] == "1"; break;
                case "VTOKEN": if (IsClient) VoiceChat.Instance?.StartClient(RemoteIp, linkPort, I(f[1])); break;
                case "VO": VoiceChat.Instance?.ReceiveTcp(I(f[1]), I(f[2]), f[3]); break;
                case "SAY": game.Say("<color=#9FD8FF>" + PartnerName + ":</color> " + f[1], true); break;
                case "BYE":
                    if (!connected && Mode == CoopMode.Off) break;
                    PartnerTrade.Reset();
                    game.Say((PartnerName.Length > 0 ? PartnerName : "The other explorer") + " has left the expedition.", true);
                    bool wasHost = IsHost;
                    int port = Settings.Current.coopPort;
                    Stop();
                    if (wasHost) Host(port);       // Keep hosting so they can come back.
                    break;
            }
        }
        catch (Exception problem) { Debug.LogWarning("[Coop] Bad message '" + line + "': " + problem.Message); }
    }

    // The host tells a new arrival (or both, after a new level) everything needed to build the same level.
    public static void SendWelcome()
    {
        if (!IsHost || !Active) return;
        GameController game = GameController.Instance;
        GameState s = game.State;
        Debug.Log("[Coop] sending welcome for level " + s.level);
        Send("WELCOME", s.level, s.layoutSeed, s.difficulty, string.Join(",", s.gods), string.Join(",", s.flags), Profiles.CurrentSafe, s.peaceful ? 1 : 0);
        Send("SYNC", string.Join(",", NetIds.Taken), string.Join(",", s.banked), string.Join(",", NetIds.OpenedWalls), game.LevelFinished ? 1 : 0);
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
                            if (reply[0] != "PYRAMID3D!" || IsThisPc(from.Address)) continue;
                            Found game = new Found { address = from.Address.ToString(), port = int.Parse(reply[1]), name = reply.Length > 2 ? reply[2] : "Explorer", id = reply.Length > 3 ? reply[3] : from.Address.ToString() };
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
        Debug.Log("[Coop] Search found " + found.Count + " game(s)" + (found.Count > 0 ? ": " + string.Join(", ", found.ConvertAll(g => g.address)) : ""));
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

    public static void Reset() { next = 0; objects.Clear(); Taken.Clear(); OpenedWalls.Clear(); }

    public static int Assign(GameObject target)
    {
        if (!Building || target == null) return 0;
        int id = ++next;
        objects[id] = target;
        return id;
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
        if (thing != null) UnityEngine.Object.Destroy(thing);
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
