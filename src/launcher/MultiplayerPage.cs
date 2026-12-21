using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;
using DCoTEMods.Packs;

namespace CoCHD
{
    // The Multiplayer (Preview) page: Host or Join start the game the way Play does, with the player's settings, fixes
    // and mods. The same page, with the same fields, is in the macOS and Linux launchers.
    // The launcher writes Engine\multiplayer-session.txt first; the game hook reads and deletes it, goes straight to
    // the level and writes Engine\multiplayer-status.txt. See docs/multiplayer.md.
    partial class LauncherForm
    {
        const int MultiplayerPort = 39741;
        const byte MultiplayerProtocol = 12;   // MP_VERSION in src/multiplayer/mp_net.h
        static readonly string[] MpModeIds = {
            "coop", "deathmatch", "tdm", "elimination", "relic_hunt", "relic_keeper", "zones",
            "contagion", "hunted", "tribute", "bloodthirst", "raid", "last_stand", "escape"
        };
        static readonly string[] MpModeNames = {
            "Co-op", "Deathmatch", "Team Deathmatch", "Elimination", "Relic Hunt", "Relic Keeper", "Zones",
            "Contagion", "Hunted", "Tribute", "Bloodthirst", "Raid", "Last Stand (Horde)", "Escape from Innsmouth"
        };
        static readonly string[] MpMapIds = {
            "01_HOUSE", "02_STREETS_ONE", "04_JAIL_BREAK", "05_STREETS_THREE",
            "06_REFINERY", "07_ESOTERIC_ORDER", "08_BOAT", "10_AIR_FILLED_TUNNELS"
        };
        static readonly string[] MpMapNames = {
            "01 House", "02 Innsmouth Streets", "04 Jail Break", "05 Streets Three",
            "06 Refinery", "07 Esoteric Order", "08 Urania Boat", "10 Air-Filled Tunnels"
        };
        // PsyNet (#244): room codes and the public list on psynet-server (github.com/coreydwillis/psynet-server)
        const string PsyNetServer = "2.31.227.157:27779";   // the community PsyNet server, shared with Psychonauts
        const string PsyNetGame = "dcote";                  // this game's ID on psynet-server (MP_GAME in mp_net.h)
        const int PsyNetPort = 27779;
        static readonly string[] RoomWords = { "HOUSE", "DAGON", "REEF", "MARSH", "CRYPT", "ELDER", "YITH", "HYDRA", "DEVIL", "SHOAL", "ABYSS", "DEPTHS" };
        static readonly System.Text.RegularExpressions.Regex RoomCode = new System.Text.RegularExpressions.Regex(@"^[A-Z]+-[0-9]{3}(-[0-9]{3})?$");
        TextField tbMpName, tbMpAddress, tbMpRoomName, tbMpServer;
        FluentCombo cbMpMode, cbMpMap, cbMpDifficulty, cbMpPublic, cbMpLan;
        // LAN game finding (#245): hosts broadcast a beacon on this port (MP_LAN_PORT in mp_net.h)
        const int LanPort = 39742;
        UdpClient lanListener;
        string lanProblem;
        readonly Timer lanTimer = new Timer { Interval = 1000 };
        readonly Dictionary<string, KeyValuePair<DateTime, LanGame>> lanHeard = new Dictionary<string, KeyValuePair<DateTime, LanGame>>();
        string lanShown = "";

        sealed class LanGame
        {
            public string Address, Mode, Level, Host, Name;
            public int Port, Version, Players, MaxPlayers;
            public bool Password;

            public bool Joinable { get { return Version == MultiplayerProtocol && !Password && Players < MaxPlayers; } }

            public override string ToString()
            {
                int mode = Array.IndexOf(MpModeIds, Mode);
                string text = (Name.Length > 0 ? Name : Host + "'s game") + ": " + Players + "/" + MaxPlayers + " in " + Level +
                              " (" + (mode >= 0 ? MpModeNames[mode] : Mode) + "), at " + Address;
                if (Version != MultiplayerProtocol)
                    text += ", another version of the launcher";
                else if (Password)
                    text += ", password";
                else if (Players >= MaxPlayers)
                    text += ", full";
                return text;
            }
        }

        /// <summary>One "DCOTELAN1|version|port|players|max|mode|level|host|password|name" beacon (mp_beacon_text), or null.</summary>
        static LanGame ParseBeacon(string text, string address)
        {
            var parts = text.Split('|');
            if (parts.Length < 9 || parts[0] != "DCOTELAN1")
                return null;
            var numbers = new int[4];
            for (int i = 0; i < 4; i++)
                if (parts[i + 1].Length == 0 || parts[i + 1].Length > 5 || !parts[i + 1].All(ch => ch >= '0' && ch <= '9') ||
                    !int.TryParse(parts[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                    return null;
            string name = parts.Length > 9 ? parts[9] : "";
            if (numbers[1] < 1 || numbers[1] > 65535 || numbers[3] < 1 || numbers[2] > numbers[3] || parts[7].Length == 0 ||
                (parts[8] != "0" && parts[8] != "1") || parts[5].Length > 23 || parts[6].Length > 23 || parts[7].Length > 23 ||
                (parts[5] + parts[6] + parts[7] + name).Any(ch => ch < ' ' || ch == '\x7f'))
                return null;
            return new LanGame { Address = address, Version = numbers[0], Port = numbers[1], Players = numbers[2], MaxPlayers = numbers[3],
                                 Mode = parts[5], Level = parts[6], Host = parts[7], Password = parts[8] == "1",
                                 Name = name.Length > 48 ? name.Substring(0, 48) : name };
        }

        /// <summary>Each second while the Multiplayer page shows: reads the beacons heard and lists the hosts of the last 5 seconds.</summary>
        void PollLan()
        {
            if (!cbMpLan.Visible)
                return;
            if (lanListener == null && lanProblem == null)
            {
                try
                {
                    var udp = new UdpClient(AddressFamily.InterNetwork);
                    udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, LanPort));
                    lanListener = udp;
                }
                catch (SocketException ex) { lanProblem = "Can't listen for games on this network (UDP port " + LanPort + "): " + ex.Message; }
            }
            var now = DateTime.UtcNow;
            for (int i = 0; lanListener != null && i < 64 && lanListener.Available > 0; i++)
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                byte[] d;
                try { d = lanListener.Receive(ref from); }
                catch (SocketException) { break; }
                var game = ParseBeacon(Encoding.UTF8.GetString(d), from.Address.ToString());
                if (game != null)
                    lanHeard[game.Address + ":" + game.Port] = new KeyValuePair<DateTime, LanGame>(now, game);
            }
            foreach (var key in lanHeard.Where(kv => (now - kv.Value.Key).TotalSeconds > 5).Select(kv => kv.Key).ToList())
                lanHeard.Remove(key);
            var games = lanHeard.Values.OrderByDescending(v => v.Key).Select(v => v.Value).ToList();
            string shown = string.Join("\n", games.Select(g => g.ToString()).ToArray()) + lanProblem;
            if (shown == lanShown)
                return;
            lanShown = shown;
            var selected = cbMpLan.SelectedItem as LanGame;
            cbMpLan.Items.Clear();
            foreach (var game in games)
                cbMpLan.Items.Add(game);
            if (cbMpLan.Items.Count == 0)
                cbMpLan.Items.Add(lanProblem ?? "No hosts heard on this network yet");
            int keep = selected == null ? -1 : games.FindIndex(g => g.Address == selected.Address && g.Port == selected.Port);
            cbMpLan.SelectedIndex = keep >= 0 ? keep : 0;
            cbMpLan.Invalidate();
        }
        CheckBox chkMpAllowMods, chkMpOnline, chkMpListed;
        CheckBox chkMpFriendlyFire;
        CheckBox chkMpCoopEnemies;

        sealed class HostPingInfo
        {
            public string Answer;
            public string Level = "01_HOUSE";
            public int Mode;
            public bool AllowMods;
            public int MaxPlayers = 8;
        }

        sealed class PublicRoom
        {
            public string Code, Mode, Level, Host, Name;
            public int Players, MaxPlayers, Version;
            public bool Password;

            public bool Joinable { get { return Version == MultiplayerProtocol && !Password && Players < MaxPlayers; } }

            public override string ToString()
            {
                int mode = Array.IndexOf(MpModeIds, Mode);
                string text = Host + ": " + Players + "/" + MaxPlayers + " in " + Level + " (" + (mode >= 0 ? MpModeNames[mode] : Mode) + ")";
                if (Name.Length > 0)
                    text = Name + ", " + text;
                if (Version != MultiplayerProtocol)
                    text += ", another version of the launcher";
                else if (Password)
                    text += ", password";
                else if (Players >= MaxPlayers)
                    text += ", full";
                return text;
            }
        }

        string MultiplayerPrefs { get { return Path.Combine(dir, Game.PatchDir, "multiplayer.txt"); } }

        static string NewRoomCode()
        {
            var bytes = new byte[4];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
                rng.GetBytes(bytes);
            uint n = BitConverter.ToUInt32(bytes, 0);
            return RoomWords[n % (uint)RoomWords.Length] + "-" + (100 + (n / (uint)RoomWords.Length) % 900);
        }

        /// <summary>"host:port" or "host" to its parts, or false.</summary>
        static bool ParseServer(string text, out string host, out int port)
        {
            text = (text ?? "").Trim();
            int colon = text.LastIndexOf(':');
            host = colon >= 0 ? text.Substring(0, colon) : text;
            port = PsyNetPort;
            if (colon >= 0 && (!int.TryParse(text.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out port) || port <= 0 || port > 65535))
                return false;
            return host.Length > 0 && host.Length <= 63 && host.All(ch => (ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '.' || ch == '-');
        }

        /// <summary>A room code, or an invite "CODE@server", from what the player typed in Join; else null (an address).</summary>
        static string ParseRoom(string text, string server, out string roomServer)
        {
            roomServer = server;
            text = (text ?? "").Trim();
            int at = text.IndexOf('@');
            string h; int port;
            if (at > 0 && RoomCode.IsMatch(text.Substring(0, at).ToUpperInvariant()) && ParseServer(text.Substring(at + 1), out h, out port))
            {
                roomServer = text.Substring(at + 1).Trim();
                return text.Substring(0, at).ToUpperInvariant();
            }
            return RoomCode.IsMatch(text.ToUpperInvariant()) ? text.ToUpperInvariant() : null;
        }

        static IPEndPoint ResolveServer(string server, out string problem)
        {
            string host; int port;
            problem = null;
            if (!ParseServer(server, out host, out port))
            {
                problem = "The PsyNet server " + server + " isn't an address. Use host:port, such as " + PsyNetServer + ".";
                return null;
            }
            IPAddress ip;
            if (!IPAddress.TryParse(host, out ip))
            {
                try { ip = Dns.GetHostAddresses(host).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork); }
                catch (SocketException) { ip = null; }
                catch (ArgumentException) { ip = null; }
            }
            if (ip == null)
            {
                problem = "The PsyNet server " + host + " can't be found.";
                return null;
            }
            return new IPEndPoint(ip, port);
        }

        /// <summary>One "PSYRELAY1|LOBBY|code|ip|port|players|max|mode|level|host|password|name|version" line, or null.
        /// The server keeps "|" out of every field, so fields go by position; later servers may add fields after version.</summary>
        static PublicRoom ParseLobby(string line)
        {
            var parts = line.Split('|');
            int players, max, version;
            if (parts.Length < 13 || parts[0] != "PSYRELAY1" || parts[1] != "LOBBY" ||
                !int.TryParse(parts[5], NumberStyles.None, CultureInfo.InvariantCulture, out players) ||
                !int.TryParse(parts[6], NumberStyles.None, CultureInfo.InvariantCulture, out max) ||
                !int.TryParse(parts[12], NumberStyles.None, CultureInfo.InvariantCulture, out version))
                return null;
            return new PublicRoom { Code = parts[2], Players = players, MaxPlayers = max, Mode = parts[7], Level = parts[8], Host = parts[9],
                                    Password = parts[10] == "1", Name = parts[11], Version = version };
        }

        /// <summary>
        /// The DCotE rooms in the PsyNet server's public list (LIST3 in psynet-server's docs/protocol.md), or why not.
        /// Datagrams can be lost: when LIST_END counts more rooms than arrived, it asks once more and keeps both answers.
        /// </summary>
        static List<PublicRoom> QueryPublicRooms(string server, out string problem)
        {
            var rooms = new Dictionary<string, PublicRoom>();
            var to = ResolveServer(server, out problem);
            if (to == null)
                return new List<PublicRoom>();
            bool answered = false, unsupported = false;
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                udp.Client.IOControl(-1744830452, new byte[] { 0 }, null);
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    var ask = Encoding.ASCII.GetBytes("PSYRELAY1|LIST3|" + PsyNetGame);
                    try { udp.Send(ask, ask.Length, to); }
                    catch (SocketException ex)
                    {
                        problem = "Can't reach the PsyNet server " + server + ": " + ex.Message;
                        return new List<PublicRoom>();
                    }
                    int count = -1;
                    var until = DateTime.UtcNow.AddSeconds(2);
                    while (DateTime.UtcNow < until && count < 0 && !unsupported)
                    {
                        Application.DoEvents();
                        if (!udp.Client.Poll(50000, SelectMode.SelectRead))
                            continue;
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] d;
                        try { d = udp.Receive(ref from); }
                        catch (SocketException) { continue; }
                        if (!from.Equals(to))
                            continue;
                        string text = Encoding.UTF8.GetString(d);
                        var parts = text.Split('|');
                        if (parts.Length < 2 || parts[0] != "PSYRELAY1")
                            continue;
                        if (parts[1] == "LIST_CHALLENGE" && parts.Length == 3)
                        {
                            answered = true;
                            var answer = Encoding.ASCII.GetBytes("PSYRELAY1|LIST3|" + PsyNetGame + "|" + parts[2]);
                            try { udp.Send(answer, answer.Length, to); }
                            catch (SocketException ex)
                            {
                                problem = "Can't reach the PsyNet server " + server + ": " + ex.Message;
                                return new List<PublicRoom>();
                            }
                        }
                        else if (parts[1] == "LOBBY")
                        {
                            answered = true;
                            var room = ParseLobby(text);
                            if (room != null)
                                rooms[room.Code] = room;
                        }
                        else if (parts[1] == "LIST_END")
                        {
                            answered = true;
                            if (parts.Length < 3 || !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out count))
                                count = rooms.Count;
                        }
                        else if (parts[1] == "UNSUPPORTED_GAME")
                            unsupported = true;
                    }
                    if (unsupported || count < 0 || rooms.Count >= count)
                        break;
                }
            }
            if (unsupported)
                problem = "The PsyNet server " + server + " doesn't take DCotE games. Its operator can add \"" + PsyNetGame + "\" to the server's games.";
            else if (!answered)
                problem = "No answer from the PsyNet server " + server + ". It may be an older PsyNet server (before psynet-server 2.0), or UDP to it is blocked on this network.";
            return rooms.Values.ToList();
        }

        static Dictionary<string, string> ReadKeyValues(string path)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                        values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return values;
        }

        /// <summary>This computer's addresses on its networks, for the host to tell the others.</summary>
        static List<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    foreach (var a in nic.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork && !a.Address.ToString().StartsWith("169.254."))
                            list.Add(a.Address.ToString());
                }
            }
            catch (NetworkInformationException) { }
            return list.Distinct().ToList();
        }

        Control BuildMultiplayerPage()
        {
            int y;
            var p = NewPage(T.Get("nav_multiplayer"), out y);
            var prefs = ReadKeyValues(MultiplayerPrefs);
            string value;
            var addresses = LocalAddresses();
            Note(p, ref y, "Up to 8 players across Windows, macOS and Linux. Host chooses the mode, map and whether mod packs are allowed. After Host, wait at the game's main menu for someone to join.");
            string last = LastMultiplayerStart();
            if (last != null)
                Note(p, ref y, last);
            tbMpName = new TextField { Width = 220 };
            tbMpName.Box.MaxLength = 23;
            tbMpName.Box.Text = prefs.TryGetValue("name", out value) && value.Length > 0 ? value : Environment.UserName;
            Card(p, ref y, Theme.GlyphPerson, "Player Name", "How the other players see you.", tbMpName);
            tbMpAddress = new TextField { Width = 220 };
            tbMpAddress.Box.MaxLength = 63;
            tbMpAddress.Box.Text = prefs.TryGetValue("address", out value) ? value : "";
            Card(p, ref y, Theme.GlyphGame, "Host Address or Room Code", "To join: the address the host's launcher shows, a room code, or an invite (CODE@server).", tbMpAddress);
            var modePairs = new string[MpModeIds.Length * 2];
            for (int i = 0; i < MpModeIds.Length; i++) { modePairs[i * 2] = MpModeIds[i]; modePairs[i * 2 + 1] = MpModeNames[i]; }
            cbMpMode = Options(modePairs);
            cbMpMode.Width = 220;
            Select(cbMpMode, prefs.TryGetValue("mode", out value) && MpModeIds.Contains(value) ? value : "coop");
            Card(p, ref y, Theme.GlyphGamepad, "Mode", "When you host: Co-op, Deathmatch, Team Deathmatch, Last Stand (Horde), Escape from Innsmouth and other arcade modes.", cbMpMode);
            var mapPairs = new string[MpMapIds.Length * 2];
            for (int i = 0; i < MpMapIds.Length; i++) { mapPairs[i * 2] = MpMapIds[i]; mapPairs[i * 2 + 1] = MpMapNames[i]; }
            cbMpMap = Options(mapPairs);
            cbMpMap.Width = 220;
            Select(cbMpMap, prefs.TryGetValue("level", out value) && MpMapIds.Contains(value) ? value : "01_HOUSE");
            Card(p, ref y, Theme.GlyphGame, "Map", "When you host: the level everyone starts in. Players who join load the host's map.", cbMpMap);
            cbMpDifficulty = Options("1", "Easy", "2", "Normal", "3", "Hard", "4", "Mythos");
            cbMpDifficulty.Width = 220;
            Select(cbMpDifficulty, prefs.TryGetValue("difficulty", out value) && value.Length == 1 && value[0] >= '1' && value[0] <= '4' ? value : "2");
            Card(p, ref y, Theme.GlyphGame, "Difficulty", "When you host: everyone plays at this difficulty. Players who join get the host's.", cbMpDifficulty);
            chkMpAllowMods = Toggle(p, ref y, Theme.GlyphPuzzle, "Allow Mods", "When you host: off turns off everyone's mod packs while in multiplayer. On lets players keep their own mods.");
            chkMpAllowMods.Checked = prefs.TryGetValue("allow_mods", out value) && value == "1";
            chkMpFriendlyFire = Toggle(p, ref y, Theme.GlyphGame, "Friendly Fire", "When you host: players' shots hurt each other. Off: shooting another player does nothing in co-op and on the same team.");
            chkMpFriendlyFire.Checked = prefs.TryGetValue("friendly_fire", out value) && value == "1";
            chkMpCoopEnemies = Toggle(p, ref y, Theme.GlyphGame, "Twice the Enemies", "When you host: each enemy a level adds comes twice, in every player's game.");
            chkMpCoopEnemies.Checked = prefs.TryGetValue("coop_enemies", out value) && value == "1";
            // PsyNet (#244): host a room on the PsyNet server, and friends join with its code from anywhere
            chkMpOnline = Toggle(p, ref y, Theme.GlyphGame, "Online Room (PsyNet)", "When you host: players join with a room code through the PsyNet server, the community server DCotE shares with Psychonauts, with no port forwarding. The game's traffic through it is encrypted.");
            chkMpOnline.Checked = prefs.TryGetValue("online", out value) && value == "1";
            chkMpListed = Toggle(p, ref y, Theme.GlyphGame, "List Publicly", "When you host online: your room shows in Public Games for anyone to join.");
            chkMpListed.Checked = !prefs.TryGetValue("listed", out value) || value != "0";
            tbMpRoomName = new TextField { Width = 220 };
            tbMpRoomName.Box.MaxLength = 48;
            tbMpRoomName.Box.Text = prefs.TryGetValue("room_name", out value) ? value : "";
            Card(p, ref y, Theme.GlyphGame, "Room Name", "When you host a listed room: the name in Public Games.", tbMpRoomName);
            tbMpServer = new TextField { Width = 220 };
            tbMpServer.Box.MaxLength = 63;
            tbMpServer.Box.Text = prefs.TryGetValue("server", out value) && value.Length > 0 ? value : PsyNetServer;
            Card(p, ref y, Theme.GlyphGame, "PsyNet Server", "The server for online rooms and Public Games, as host:port.", tbMpServer);
            cbMpPublic = new FluentCombo { Width = 260 };
            var refresh = Theme.Button("Refresh", false, null).Fit(90);
            var joinPublic = Theme.Button("Join", false, null).Fit(80);
            var publicRow = new Panel { BackColor = Color.Transparent, Size = new Size(cbMpPublic.Width + 8 + refresh.Width + 8 + joinPublic.Width, Math.Max(cbMpPublic.Height, refresh.Height)) };
            cbMpPublic.Location = new Point(0, (publicRow.Height - cbMpPublic.Height) / 2);
            refresh.Location = new Point(cbMpPublic.Width + 8, (publicRow.Height - refresh.Height) / 2);
            joinPublic.Location = new Point(refresh.Right + 8, (publicRow.Height - joinPublic.Height) / 2);
            publicRow.Controls.Add(cbMpPublic);
            publicRow.Controls.Add(refresh);
            publicRow.Controls.Add(joinPublic);
            refresh.Click += (o, e) => RefreshPublicRooms();
            joinPublic.Click += (o, e) =>
            {
                var room = cbMpPublic.SelectedItem as PublicRoom;
                if (room == null)
                {
                    SetStatus("Click Refresh, then pick a room to join.", Ink.Warn);
                    return;
                }
                if (!room.Joinable)
                {
                    MessageDialog.Show(this, Text, "That room can't be joined: " + room + ".", Severity.Warning);
                    return;
                }
                tbMpAddress.Box.Text = room.Code;
                PlayMultiplayer(false);
            };
            Card(p, ref y, Theme.GlyphGamepad, "Public Games", "Rooms that hosts listed on the PsyNet server. Joining one needs no address.", publicRow);
            // LAN game finding (#245): the hosts this computer hears on its network
            cbMpLan = new FluentCombo { Width = 340 };
            cbMpLan.Items.Add("Listening for hosts on this network...");
            cbMpLan.SelectedIndex = 0;
            var joinLan = Theme.Button("Join", false, null).Fit(80);
            var lanRow = new Panel { BackColor = Color.Transparent, Size = new Size(cbMpLan.Width + 8 + joinLan.Width, Math.Max(cbMpLan.Height, joinLan.Height)) };
            cbMpLan.Location = new Point(0, (lanRow.Height - cbMpLan.Height) / 2);
            joinLan.Location = new Point(cbMpLan.Width + 8, (lanRow.Height - joinLan.Height) / 2);
            lanRow.Controls.Add(cbMpLan);
            lanRow.Controls.Add(joinLan);
            joinLan.Click += (o, e) =>
            {
                var game = cbMpLan.SelectedItem as LanGame;
                if (game == null)
                {
                    SetStatus("No host on this network yet. Ask the host to click Host.", Ink.Warn);
                    return;
                }
                if (!game.Joinable)
                {
                    MessageDialog.Show(this, Text, "That game can't be joined: " + game + ".", Severity.Warning);
                    return;
                }
                tbMpAddress.Box.Text = game.Address;
                PlayMultiplayer(false);
            };
            lanTimer.Tick += (o, e) => PollLan();
            lanTimer.Start();
            Card(p, ref y, Theme.GlyphGamepad, "Games on This Network", "Hosts on this network show here by themselves, heard on UDP port " + LanPort + ". Join one with no address to type.", lanRow);
            var host = Theme.Button("Host", true, null).Fit(96);
            var join = Theme.Button("Join", false, null).Fit(96);
            var pair = new Panel { BackColor = Color.Transparent, Size = new Size(host.Width + 8 + join.Width, Math.Max(host.Height, join.Height)) };
            join.Location = new Point(host.Width + 8, 0);
            pair.Controls.Add(host);
            pair.Controls.Add(join);
            host.Click += (o, e) => PlayMultiplayer(true);
            join.Click += (o, e) => PlayMultiplayer(false);
            Card(p, ref y, Theme.GlyphGamepad, "Play Together",
                 (addresses.Count > 0 ? "Your address: " + string.Join(", ", addresses.ToArray()) + ". " : "") +
                 "Hosting uses UDP port " + MultiplayerPort + ": when Windows asks, let the game through its firewall.", pair);
            var catchup = Theme.Button("Teleport to Player", false, null).Fit(170);
            catchup.Click += (o, e) =>
            {
                string engine = Path.Combine(dir, Game.EngineDir);
                var current = ReadKeyValues(Path.Combine(engine, "multiplayer-status.txt"));
                string state, players;
                int count;
                if (!current.TryGetValue("state", out state) || state != "playing")
                {
                    MessageDialog.Show(this, Text, "Host or join a game and enter 01 House before using Teleport to Player.", Severity.Warning);
                    return;
                }
                if (current.TryGetValue("players", out players) && int.TryParse(players, out count) && count < 2)
                {
                    MessageDialog.Show(this, Text, "Nobody else is in the game yet.", Severity.Warning);
                    return;
                }
                try { File.WriteAllText(Path.Combine(engine, "multiplayer-catchup.txt"), DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(), Encoding.ASCII); }
                catch (IOException ex) { MessageDialog.Show(this, Text, ex.Message, Severity.Error); }
                catch (UnauthorizedAccessException ex) { MessageDialog.Show(this, Text, ex.Message, Severity.Error); }
            };
            Card(p, ref y, Theme.GlyphPerson, "Catch Up", "Go to where another player is, such as past a door that closed behind you. Or press F10 in the game. With more players, each use goes on to the next one.", catchup);
            return p;
        }

        void RefreshPublicRooms()
        {
            string problem, server = tbMpServer.Box.Text.Trim();
            if (server.Length == 0)
                server = PsyNetServer;
            SetStatus("Asking the PsyNet server...", Ink.Secondary);
            Cursor = Cursors.WaitCursor;
            List<PublicRoom> rooms;
            try { rooms = QueryPublicRooms(server, out problem); }
            finally { Cursor = Cursors.Default; }
            cbMpPublic.Items.Clear();
            foreach (var room in rooms.OrderByDescending(r => r.Joinable).ThenBy(r => r.Code, StringComparer.Ordinal))
                cbMpPublic.Items.Add(room);
            if (cbMpPublic.Items.Count > 0)
                cbMpPublic.SelectedIndex = 0;
            cbMpPublic.Invalidate();
            if (problem != null)
            {
                SetStatus("Can't list public games.", Ink.Warn);
                MessageDialog.Show(this, Text, problem, Severity.Warning);
            }
            else
                SetStatus(rooms.Count == 0 ? "No public rooms right now. Host one with Online Room on." :
                          rooms.Count + (rooms.Count == 1 ? " public room." : " public rooms."), Ink.Secondary);
        }

        /// <summary>What happened at the last Host or Join, from the files the game left, or null.</summary>
        string LastMultiplayerStart()
        {
            string engine = Path.Combine(dir, Game.EngineDir);
            if (File.Exists(Path.Combine(engine, "multiplayer-session.txt")))
                return "Last start: the game did not pick up the session. Check that the patch is installed (Settings page), then try again.";
            var status = ReadKeyValues(Path.Combine(engine, "multiplayer-status.txt"));
            string state, reason, room;
            if (!status.TryGetValue("state", out state))
                return null;
            if (status.TryGetValue("room", out room) && room.Length > 0 && state != "failed" && state != "ended")
            {
                // PsyNet (#244): the room the game registered; its code changes when another game had it
                string server, directory;
                var prefs = ReadKeyValues(MultiplayerPrefs);
                // the room's own server: an invite can name another one than the PsyNet Server field
                if ((!prefs.TryGetValue("room_server", out server) || server.Length == 0) &&
                    (!prefs.TryGetValue("server", out server) || server.Length == 0))
                    server = PsyNetServer;
                status.TryGetValue("directory", out directory);
                if (directory == "unsupported")
                    return "The PsyNet server " + server + " doesn't take DCotE games. Its operator can add \"" + PsyNetGame + "\" to its games.";
                if (directory == "other game")
                    return "Room " + room + " is another game's room on the PsyNet server. Check the code with the host.";
                if (directory == "no room")
                    return "The PsyNet server has no room " + room + " yet. Check the code with the host.";
                string line = "Room " + room + ": friends join with " + room + "@" + server + ".";
                if (directory == "no answer")
                    line += " The PsyNet server hasn't answered: it may be an older server, before psynet-server 2.0.";
                else if (directory == "refused")
                    line += " The PsyNet server refused the room; the details are in " + Path.Combine(Game.EngineDir, "multiplayer.log") + ".";
                return line;
            }
            if (state == "failed")
                return "Last start failed: " + (status.TryGetValue("reason", out reason) ? reason : "no reason given") + ". The details are in " + Path.Combine(Game.EngineDir, "multiplayer.log") + " in the game's folder.";
            return null;
        }

        /// <summary>
        /// Before Join: asks the host whether it is there, with the PING of src/multiplayer/mp_net.h, for 3 seconds.
        /// Null when it answered (info: its players, level, mode and mod policy), else why not, for the player.
        /// </summary>
        static string CheckHost(string address, out HostPingInfo info)
        {
            info = null;
            IPAddress ip;
            if (!IPAddress.TryParse(address, out ip))
            {
                try { ip = Dns.GetHostAddresses(address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork); }
                catch (SocketException) { ip = null; }
                catch (ArgumentException) { ip = null; }
                if (ip == null)
                    return "The address " + address + " can't be found. Type the address the host's launcher shows.";
            }
            var to = new IPEndPoint(ip, MultiplayerPort);
            byte[] ping = { (byte)'D', (byte)'C', (byte)'M', (byte)'P', MultiplayerProtocol, 7, 0xFF, 0, 0, 0, 0, 0, 1, 0, 0, 0 };
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                // without this, a "port unreachable" answer makes every later read fail
                udp.Client.IOControl(-1744830452, new byte[] { 0 }, null);
                var until = DateTime.UtcNow.AddSeconds(3);
                var next = DateTime.MinValue;
                while (DateTime.UtcNow < until)
                {
                    if (DateTime.UtcNow >= next)
                    {
                        try { udp.Send(ping, ping.Length, to); }
                        catch (SocketException ex) { return "Can't send to " + address + ": " + ex.Message; }
                        next = DateTime.UtcNow.AddMilliseconds(250);
                    }
                    Application.DoEvents();
                    if (!udp.Client.Poll(50000, SelectMode.SelectRead))
                        continue;
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] d;
                    try { d = udp.Receive(ref from); }
                    catch (SocketException) { continue; }
                    if (!from.Equals(to) || d.Length < 16 || d[0] != 'D' || d[1] != 'C' || d[2] != 'M' || d[3] != 'P')
                        continue;
                    if (d[5] == 3 && d.Length == 17)
                        return d[16] == 3 ? "The host at " + address + " has another version of the launcher. Every player needs the same version."
                             : d[16] == 1 ? "The game at " + address + " is full."
                             : d[16] == 5 ? "The host at " + address + " does not allow mods. Turn off mods and try again."
                             : "The host at " + address + " refused to play together.";
                    if (d[4] == MultiplayerProtocol && d[5] == 8 && d.Length == 16 + 1 + 24 + 4)
                    {
                        string level = Encoding.ASCII.GetString(d, 17, 24).TrimEnd('\0');
                        if (string.IsNullOrEmpty(level)) level = "01_HOUSE";
                        string[] difficulties = { "", "Easy", "Normal", "Hard", "Mythos" };
                        bool allowMods = (d[42] & 1) != 0;
                        int mode = d[43] < MpModeNames.Length ? d[43] : 0;
                        int maxPlayers = d[44] > 0 ? d[44] : 8;
                        info = new HostPingInfo
                        {
                            Level = level,
                            Mode = mode,
                            AllowMods = allowMods,
                            MaxPlayers = maxPlayers,
                            Answer = d[16] + "/" + maxPlayers + (d[16] == 1 ? " player" : " players") + " in " + level +
                                     " (" + MpModeNames[mode] + (allowMods ? ", mods allowed" : ", mods off") + ")" +
                                     (d[41] >= 1 && d[41] <= 4 ? ", on " + difficulties[d[41]] : "")
                        };
                        return null;
                    }
                }
            }
            return "No answer from a host at " + address + ". Check that the host has clicked Host and its game is running, that the address is right, that everyone has this version of the launcher, and that the host's firewall lets the game use UDP port " + MultiplayerPort + ". Over the internet, the host forwards that port, or both use a VPN such as Tailscale.";
        }

        /// <summary>Before Host: null when this computer can host, else why not.</summary>
        static string CheckHostPort()
        {
            try
            {
                using (new UdpClient(MultiplayerPort)) { }
                return null;
            }
            catch (SocketException)
            {
                return "UDP port " + MultiplayerPort + " is in use on this computer. Is a game already hosting here? Close it and try again.";
            }
        }

        void PlayMultiplayer(bool hosting)
        {
            string name = new string(tbMpName.Box.Text.Trim().Where(ch => ch >= ' ' && ch <= '~' && ch != '=').ToArray());
            string address = tbMpAddress.Box.Text.Trim();
            string server = tbMpServer.Box.Text.Trim();
            string roomName = new string(tbMpRoomName.Box.Text.Trim().Where(ch => ch >= ' ' && ch <= '~' && ch != '=' && ch != '|').ToArray());
            if (roomName.Length > 48)
                roomName = roomName.Substring(0, 48);
            if (server.Length == 0)
                server = PsyNetServer;
            if (name.Length == 0)
                name = "Player";
            if (!hosting && (address.Length == 0 || address.Any(ch => char.IsWhiteSpace(ch) || ch == '=')))
            {
                tbMpAddress.Box.Focus();
                SetStatus("Type the host's address or room code to join.", Ink.Warn);
                return;
            }
            // PsyNet (#244): an online host gets a new room code; a room code or invite in Join goes through the server
            string roomServer = server;
            string room = hosting ? (chkMpOnline.Checked ? NewRoomCode() : null) : ParseRoom(address, server, out roomServer);
            if (!hosting && room != null)
                server = roomServer;
            if (room != null)
            {
                string h; int port;
                if (!ParseServer(server, out h, out port))
                {
                    SetStatus(hosting ? "Can't host." : "Can't join.", Ink.Warn);
                    MessageDialog.Show(this, Text, "The PsyNet server " + server + " isn't an address. Use host:port, such as " + PsyNetServer + ".", Severity.Warning);
                    return;
                }
            }
            string modeId = Value(cbMpMode);
            string mapId = Value(cbMpMap);
            try
            {
                File.WriteAllText(MultiplayerPrefs, "name=" + name + "\r\naddress=" + address + "\r\nmode=" + modeId + "\r\nlevel=" + mapId + "\r\ndifficulty=" + Value(cbMpDifficulty) + "\r\nallow_mods=" + (chkMpAllowMods.Checked ? "1" : "0") + "\r\nfriendly_fire=" + (chkMpFriendlyFire.Checked ? "1" : "0") + "\r\ncoop_enemies=" + (chkMpCoopEnemies.Checked ? "1" : "0") + "\r\nonline=" + (chkMpOnline.Checked ? "1" : "0") + "\r\nlisted=" + (chkMpListed.Checked ? "1" : "0") + "\r\nroom_name=" + roomName + "\r\nserver=" + tbMpServer.Box.Text.Trim() + "\r\nroom_server=" + (room != null ? server : "") + "\r\n", new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            string problem;
            HostPingInfo info = null;
            if (hosting)
                problem = CheckHostPort();
            else if (room != null)
                problem = null;   // the game takes the host's level and mode from its welcome; no PING through the relay
            else
            {
                SetStatus("Checking the host at " + address + "...", Ink.Secondary);
                Cursor = Cursors.WaitCursor;
                try { problem = CheckHost(address, out info); }
                finally { Cursor = Cursors.Default; }
            }
            if (problem != null)
            {
                SetStatus(hosting ? "Can't host." : "Can't join.", Ink.Warn);
                MessageDialog.Show(this, Text, problem, Severity.Warning);
                return;
            }
            bool allowMods = hosting ? chkMpAllowMods.Checked : (info != null && info.AllowMods);
            if (!hosting && info != null)
                SetStatus("The host answered: " + info.Answer + ". Starting the game...", Ink.Good);
            else if (!hosting)
                SetStatus("Joining room " + room + " through the PsyNet server " + server + "...", Ink.Secondary);
            else if (room != null)
                SetStatus("Your room: " + room + ". Friends join with " + room + "@" + server + ".", Ink.Good);
            bool modsActive = false;
            if (allowMods)
            {
                try { modsActive = new ModLibrary(dir).EnabledPacks().Count > 0; }
                catch (Exception) { }
            }
            var session = new StringBuilder();
            session.Append("role=").Append(hosting ? "host" : "join").Append('\n');
            if (room != null)
            {
                session.Append("relay=").Append(server).Append('\n');
                session.Append("room=").Append(room).Append('\n');
                if (hosting)
                {
                    session.Append("listed=").Append(chkMpListed.Checked ? '1' : '0').Append('\n');
                    if (roomName.Length > 0)
                        session.Append("server_name=").Append(roomName).Append('\n');
                }
            }
            else if (!hosting)
                session.Append("address=").Append(address).Append('\n');
            session.Append("port=").Append(MultiplayerPort).Append('\n');
            session.Append("name=").Append(name).Append('\n');
            session.Append("level=").Append(hosting ? mapId : (info != null ? info.Level : "01_HOUSE")).Append('\n');
            session.Append("mode=").Append(hosting ? modeId : MpModeIds[info != null && info.Mode < MpModeIds.Length ? info.Mode : 0]).Append('\n');
            session.Append("mods_active=").Append(modsActive ? '1' : '0').Append('\n');
            if (hosting)
            {
                session.Append("difficulty=").Append(Value(cbMpDifficulty)).Append('\n');
                session.Append("allow_mods=").Append(allowMods ? '1' : '0').Append('\n');
                session.Append("friendly_fire=").Append(chkMpFriendlyFire.Checked ? '1' : '0').Append('\n');
                session.Append("coop_enemies=").Append(chkMpCoopEnemies.Checked ? '1' : '0').Append('\n');
            }
            session.Append("created=").Append((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds).Append('\n');
            Play(session.ToString(), false, allowMods);
        }

        /// <summary>
        /// CoCHD.asi deletes the session when it reads it. Keep sampling modules while the file is pending so a
        /// quick exit still leaves evidence of which input DLL and game hook loaded.
        /// </summary>
        bool CheckSessionTaken(Process game, Stopwatch launchTime, ref string[] loadedModules, StringBuilder log)
        {
            string engine = Path.Combine(dir, Game.EngineDir), file = Path.Combine(engine, "multiplayer-session.txt");
            long sampleAfter = 0;
            while (File.Exists(file) && !game.HasExited && launchTime.ElapsedMilliseconds < 30000)
            {
                long elapsed = launchTime.ElapsedMilliseconds;
                if (elapsed >= sampleAfter)
                {
                    var modules = NativeMethods.ModulesOf(game);
                    if (modules.Length > 0)
                        loadedModules = modules;
                    sampleAfter = elapsed + 500;
                }
                Application.DoEvents();
                System.Threading.Thread.Sleep(200);
            }
            if (!File.Exists(file))
            {
                log.Append("Multiplayer session: read by the game after ").Append(launchTime.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)).Append(" seconds\r\n");
                return true;
            }
            bool running = !game.HasExited;
            log.Append("Multiplayer session: NOT read; after ").Append(launchTime.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture))
               .Append(" seconds the game ").Append(running ? "was still running" : "had exited").Append("\r\n");
            log.Append("Game modules then:\r\n");
            foreach (var module in loadedModules)
                log.Append("  ").Append(module).Append("\r\n");
            try { File.Delete(file); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            WriteStartLog(log);
            MessageDialog.Show(null, Text, "The game did not load the multiplayer session. " +
                (running ? "Close the game before trying Host or Join again." : "Try Host or Join again.") +
                "\n\nStartup details are in Engine\\launcher-start.log.", Severity.Warning);
            return false;
        }

        /// <summary>Writes the session for the game, or with null deletes one left from an earlier start.</summary>
        void WriteMultiplayerSession(string session)
        {
            string engine = Path.Combine(dir, Game.EngineDir);
            File.Delete(Path.Combine(engine, "multiplayer-status.txt"));
            if (session == null)
                File.Delete(Path.Combine(engine, "multiplayer-session.txt"));
            else
                File.WriteAllText(Path.Combine(engine, "multiplayer-session.txt"), session, new UTF8Encoding(false));
        }
    }
}
