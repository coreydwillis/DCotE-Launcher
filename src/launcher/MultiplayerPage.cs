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
    // The Multiplayer (Preview) page: Join/Host switcher with live PsyNet Public Games,
    // local network (LAN) discovery on UDP 39742, and Brain Tumbler-style hosting rules.
    // The launcher writes Engine\multiplayer-session.txt first; the game hook reads and deletes it, goes straight to
    // the level and writes Engine\multiplayer-status.txt. See docs/multiplayer.md.
    partial class LauncherForm
    {
        const int MultiplayerPort = 39741;
        const int MultiplayerLanPort = 39742;   // MP_LAN_PORT in src/multiplayer/mp_net.h
        const string MultiplayerLanBeacon = "DCOTELAN1";
        const byte MultiplayerProtocol = 12;    // MP_VERSION in src/multiplayer/mp_net.h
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
        static readonly string[] MpWeaponIds = {
            "default", "pistols", "shotguns", "rifles", "thompsons", "melee", "all"
        };
        static readonly string[] MpWeaponNames = {
            "Level Default", "Pistols", "Shotguns", "Rifles", "Tommy Guns", "Melee Only", "All Weapons"
        };
        static readonly HashSet<string> MpScoreLimitModes = new HashSet<string>(StringComparer.Ordinal) {
            "deathmatch", "tdm", "relic_hunt", "relic_keeper", "zones", "hunted", "tribute", "bloodthirst", "raid"
        };
        static readonly HashSet<string> MpFriendlyFireModes = new HashSet<string>(StringComparer.Ordinal) {
            "coop", "tdm", "relic_hunt", "zones", "raid", "last_stand", "escape"
        };
        static readonly HashSet<string> MpCoopEnemiesModes = new HashSet<string>(StringComparer.Ordinal) {
            "coop", "last_stand", "escape"
        };
        static readonly string[] MpWhoIds = { "anyone", "friends", "network" };
        static readonly string[] MpWhoNames = {
            "Anyone Online (Public)", "Friends I Invite (Room Code)", "My Network Only (LAN)"
        };
        static readonly int[] MpScoreValues = { 0, 3, 5, 10, 15, 20, 30, 50, 60, 100, 150, 200 };
        static readonly int[] MpTimeValues = { 0, 180, 300, 600, 900, 1200 };
        static readonly int[] MpLivesValues = { 0, 1, 2, 3, 5, 10 };

        // PsyNet (#244): room codes and the public list on psynet-server (github.com/coreydwillis/psynet-server)
        const string PsyNetServer = "2.31.227.157:27779";   // the community PsyNet server, shared with Psychonauts
        const string PsyNetGame = "dcote";                  // this game's ID on psynet-server (MP_GAME in mp_net.h)
        const int PsyNetPort = 27779;
        static readonly string[] RoomWords = { "HOUSE", "DAGON", "REEF", "MARSH", "CRYPT", "ELDER", "YITH", "HYDRA", "DEVIL", "SHOAL", "ABYSS", "DEPTHS" };
        static readonly System.Text.RegularExpressions.Regex RoomCode = new System.Text.RegularExpressions.Regex(@"^[A-Z]+-[0-9]{3}(-[0-9]{3})?$");

        Panel _mpPagePanel, _mpContent, _mpSwitcher;
        readonly List<Control> _mpItems = new List<Control>();
        readonly List<Control> _mpJoinItems = new List<Control>();
        readonly List<Control> _mpHostItems = new List<Control>();
        bool _mpIsHost;
        bool _syncingMpServer;
        FluentButton _btnMpTabJoin, _btnMpTabHost;
        TextField tbMpName, tbMpAddress, tbMpRoomName, tbMpServer, tbMpHostServer;
        FluentCombo cbMpMode, cbMpMap, cbMpDifficulty, cbMpCoopSlot, cbMpWho, cbMpWeaponSet, cbMpScoreLimit, cbMpTimeLimit, cbMpLives;
        ToggleSwitch chkMpAllowMods, chkMpFriendlyFire, chkMpCoopEnemies;
        Control _mpCoopSlotCard, _mpHostServerCard, _mpScoreCard, _mpTimeCard, _mpLivesCard, _mpFriendlyCard, _mpEnemiesCard;
        FluentButton _btnMpHost, _btnMpJoin, _btnMpResetHost, _btnMpCatchup;
        InkLabel _lblMpLobbyDesc, _lblMpWhoDesc;
        DataGridView lobbyGrid, lanGrid;
        Timer lobbyTimer, _lanTimer;
        readonly Stopwatch lobbyAsked = new Stopwatch();        // since the last question to the server
        bool lobbyAsking;
        int lobbyMisses;                                        // questions in a row with no answer
        string lobbyServer = PsyNetServer, lobbyShown = "", lobbyText = "Checking PsyNet server (" + PsyNetServer + ")...";

        UdpClient _lanClient;
        bool _lanBindFailed;
        readonly Dictionary<string, LanHost> _lanHosts = new Dictionary<string, LanHost>(StringComparer.Ordinal);
        string _lanShown = "";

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

            public string Action
            {
                get
                {
                    return Version != MultiplayerProtocol ? "Other version" : Password ? "Password" : Players >= MaxPlayers ? "Full" : "Join";
                }
            }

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

        sealed class LanHost
        {
            public string Address, Mode, Level, Host, Name;
            public int Port, Version, Players, MaxPlayers;
            public bool Password;
            public DateTime LastSeen;

            public string Key { get { return Address + ":" + Port; } }
            public string Endpoint { get { return Port == MultiplayerPort ? Address : Address + ":" + Port; } }
            bool ValidPort { get { return Port >= 1024 && Port <= 65535; } }
            public bool Joinable { get { return Version == MultiplayerProtocol && ValidPort && !Password && Players < MaxPlayers; } }

            public string Action
            {
                get
                {
                    return Version != MultiplayerProtocol ? "Other version" : !ValidPort ? "Invalid port" : Password ? "Password" : Players >= MaxPlayers ? "Full" : "Join";
                }
            }

            public override string ToString()
            {
                int mode = Array.IndexOf(MpModeIds, Mode);
                string text = Host + ": " + Players + "/" + MaxPlayers + " in " + Level + " (" + (mode >= 0 ? MpModeNames[mode] : Mode) + ")";
                if (Version != MultiplayerProtocol)
                    text += ", another version of the launcher";
                else if (!ValidPort)
                    text += ", invalid port";
                else if (Password)
                    text += ", password";
                else if (Players >= MaxPlayers)
                    text += ", full";
                return text;
            }
        }

        static bool ParseHostAddress(string text, out string host, out int port)
        {
            host = "";
            port = MultiplayerPort;
            text = (text ?? "").Trim();
            if (text.Length == 0 || text.Any(ch => char.IsWhiteSpace(ch) || ch == '='))
                return false;
            int colon = text.LastIndexOf(':');
            if (colon >= 0)
            {
                string h = text.Substring(0, colon);
                string p = text.Substring(colon + 1);
                int parsedPort;
                if (h.Length == 0 || h.IndexOf(':') >= 0 || !IsAsciiDigits(p) ||
                    !int.TryParse(p, NumberStyles.None, CultureInfo.InvariantCulture, out parsedPort) ||
                    parsedPort < 1024 || parsedPort > 65535)
                    return false;
                host = h;
                port = parsedPort;
                return true;
            }
            host = text;
            return true;
        }

        static bool IsAsciiDigits(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 5)
                return false;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] < '0' || text[i] > '9')
                    return false;
            }
            return true;
        }

        static bool HasControlChar(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] < 32 || text[i] == 127)
                    return true;
            }
            return false;
        }

        static LanHost ParseLanBeacon(string text, string address, DateTime now)
        {
            if (string.IsNullOrEmpty(text))
                return null;
            var parts = text.Split('|');
            if ((parts.Length != 9 && parts.Length != 10) || parts[0] != MultiplayerLanBeacon)
                return null;
            for (int i = 1; i <= 4; i++)
            {
                if (!IsAsciiDigits(parts[i]))
                    return null;
            }
            int version, port, players, maxPlayers;
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out version) ||
                !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out port) ||
                !int.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out players) ||
                !int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out maxPlayers))
                return null;
            if (port < 1 || port > 65535 || maxPlayers < 1 || players > maxPlayers)
                return null;
            string mode = parts[5], level = parts[6], host = parts[7], pw = parts[8];
            string name = parts.Length == 10 ? parts[9] : "";
            if (mode.Length >= 24 || level.Length >= 24 || host.Length == 0 || host.Length >= 24 ||
                (pw != "0" && pw != "1") || name.Length >= 49)
                return null;
            for (int i = 5; i < parts.Length; i++)
            {
                if (HasControlChar(parts[i]))
                    return null;
            }
            return new LanHost
            {
                Address = address,
                Port = port,
                Version = version,
                Players = players,
                MaxPlayers = maxPlayers,
                Mode = mode,
                Level = level,
                Host = host,
                Password = pw == "1",
                Name = name,
                LastSeen = now
            };
        }

        string MultiplayerPrefs { get { return Path.Combine(dir, Game.PatchDir, "multiplayer.txt"); } }

        static string WhoHelpText(string who)
        {
            if (who == "friends")
                return "Online via PsyNet, not in Public Games. Friends join with your room code or invite.";
            if (who == "network")
                return "People on the same local network find your game automatically in Join a Game, Local Network (LAN).";
            return "Your room is listed in Public Games on PsyNet, and anyone can join.";
        }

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
            bool answered = false;
            string terminal = null;
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                udp.Client.IOControl(-1744830452, new byte[] { 0, 0, 0, 0 }, null);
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
                    while (DateTime.UtcNow < until && count < 0 && terminal == null)
                    {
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
                        else if (parts[1] == "UNSUPPORTED_GAME" || parts[1] == "UPDATE_REQUIRED" ||
                                 parts[1] == "ROOM_CLOSED" || parts[1] == "INVALID_ROOM" || parts[1] == "BLOCKED_NAME")
                        {
                            answered = true;
                            terminal = parts[1];
                        }
                    }
                    if (terminal != null || count < 0 || rooms.Count >= count)
                        break;
                }
            }
            if (terminal == "UNSUPPORTED_GAME")
                problem = "The PsyNet server " + server + " doesn't take DCotE games. Its operator can add \"" + PsyNetGame + "\" to the server's games.";
            else if (terminal == "UPDATE_REQUIRED")
                problem = "This launcher version is too old for the PsyNet server " + server + ". Update DCoTE Launcher to view public games.";
            else if (terminal == "ROOM_CLOSED")
                problem = "The requested room on " + server + " is closed.";
            else if (terminal == "INVALID_ROOM" || terminal == "BLOCKED_NAME")
                problem = "The PsyNet server " + server + " rejected the request (" + terminal + ").";
            else if (!answered)
                problem = "No answer from the PsyNet server " + server + ". It may be an older PsyNet server (before psynet-server 2.0), or UDP to it is blocked on this network.";
            return rooms.Values.ToList();
        }

        internal static int? QueryOnlinePlayerCount(string server)
        {
            string problem;
            var rooms = QueryPublicRooms(server, out problem);
            if (problem != null)
                return null;
            int total = 0;
            foreach (var r in rooms)
                total += Math.Max(0, r.Players);
            return total;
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

        void ShowMultiplayerSection(bool host)
        {
            if (_mpContent != null && !_mpContent.IsDisposed)
                SetMultiplayerTab(host);
            else
                _mpIsHost = host;
            ShowPageByKey("multiplayer");
        }

        void TrackMpItem(Control c, List<Control> bucket)
        {
            _mpItems.Add(c);
            if (bucket != null)
                bucket.Add(c);
        }

        void SetMultiplayerTab(bool host)
        {
            _mpIsHost = host;
            if (_btnMpTabJoin != null && !_btnMpTabJoin.IsDisposed)
            {
                _btnMpTabJoin.Primary = !host;
                _btnMpTabJoin.Invalidate();
            }
            if (_btnMpTabHost != null && !_btnMpTabHost.IsDisposed)
            {
                _btnMpTabHost.Primary = host;
                _btnMpTabHost.Invalidate();
            }
            UpdateMultiplayerRuleVisibility();
            UpdateMultiplayerTimers();
            LayoutMultiplayerPage();
        }

        void UpdateMultiplayerRuleVisibility()
        {
            string modeId = cbMpMode != null ? Value(cbMpMode) : "coop";
            string whoId = cbMpWho != null ? Value(cbMpWho) : "anyone";
            if (_lblMpWhoDesc != null && !_lblMpWhoDesc.IsDisposed)
                _lblMpWhoDesc.Text = WhoHelpText(whoId);
            if (_mpCoopSlotCard != null)
                _mpCoopSlotCard.Visible = _mpIsHost && modeId == "coop";
            if (_mpHostServerCard != null)
                _mpHostServerCard.Visible = _mpIsHost && whoId != "network";
            if (_mpScoreCard != null)
                _mpScoreCard.Visible = _mpIsHost && MpScoreLimitModes.Contains(modeId);
            if (_mpTimeCard != null)
                _mpTimeCard.Visible = _mpIsHost && modeId != "coop" && modeId != "last_stand";
            if (_mpLivesCard != null)
                _mpLivesCard.Visible = _mpIsHost && modeId == "elimination";
            if (_mpFriendlyCard != null)
                _mpFriendlyCard.Visible = _mpIsHost && MpFriendlyFireModes.Contains(modeId);
            if (_mpEnemiesCard != null)
                _mpEnemiesCard.Visible = _mpIsHost && MpCoopEnemiesModes.Contains(modeId);
        }

        void LayoutMultiplayerPage()
        {
            if (_mpPagePanel == null || _mpPagePanel.IsDisposed || _mpContent == null || _mpContent.IsDisposed)
                return;
            int w = Math.Max(Theme.S(480), _mpPagePanel.ClientSize.Width - Theme.S(18));
            _mpPagePanel.SuspendLayout();
            _mpContent.SuspendLayout();
            _mpContent.Width = w;
            int y = 0;
            for (int i = 0; i < _mpItems.Count; i++)
            {
                Control c = _mpItems[i];
                bool isJoin = _mpJoinItems.Contains(c);
                bool isHost = _mpHostItems.Contains(c);
                bool isConditional = c == _mpHostServerCard || c == _mpCoopSlotCard || c == _mpScoreCard || c == _mpTimeCard ||
                                     c == _mpLivesCard || c == _mpFriendlyCard || c == _mpEnemiesCard;
                if (isJoin)
                    c.Visible = !_mpIsHost;
                else if (isHost && !isConditional)
                    c.Visible = _mpIsHost;
                if (!c.Visible)
                    continue;
                c.Left = 0;
                c.Top = y;
                c.Width = w;
                if (c == _mpSwitcher && _btnMpTabJoin != null && _btnMpTabHost != null)
                {
                    int gap = Theme.S(8);
                    int totalW = _btnMpTabJoin.Width + gap + _btnMpTabHost.Width;
                    int sx = Math.Max(0, (w - totalW) / 2);
                    _btnMpTabJoin.Left = sx;
                    _btnMpTabHost.Left = _btnMpTabJoin.Right + gap;
                }
                else if (c is Label && c.Font == Theme.Caption && !string.IsNullOrEmpty(c.Text))
                {
                    c.Height = Math.Max(Theme.S(22),
                        TextRenderer.MeasureText(c.Text, Theme.Caption, new Size(w, 0),
                            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix).Height + Theme.S(8));
                }
                else if (c is Surface && c.Tag is Action<int>)
                {
                    ((Action<int>)c.Tag)(w);
                }
                int spacing = (c is Label && c.Font == Theme.Subtitle) ? Theme.S(4) : Theme.S(CardGap);
                y = c.Bottom + spacing;
            }
            _mpContent.Height = y + Theme.S(8);
            _mpContent.ResumeLayout();
            _mpPagePanel.ResumeLayout();
        }

        void UpdateMultiplayerTimers()
        {
            bool active = _mpPagePanel != null && !_mpPagePanel.IsDisposed && _mpPagePanel.Visible && !_mpIsHost && !snapshot;
            if (lobbyTimer != null)
                lobbyTimer.Enabled = active;
            if (_lanTimer != null)
                _lanTimer.Enabled = active;
            if (active)
                StartLanDiscovery();
            else
                StopLanDiscovery();
        }

        void StartLanDiscovery()
        {
            if (_lanClient != null || snapshot)
                return;
            UdpClient client = null;
            try
            {
                client = new UdpClient();
                client.ExclusiveAddressUse = false;
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                client.Client.IOControl(-1744830452, new byte[] { 0, 0, 0, 0 }, null);
                client.Client.Bind(new IPEndPoint(IPAddress.Any, MultiplayerLanPort));
                _lanClient = client;
                _lanBindFailed = false;
            }
            catch (SocketException)
            {
                if (client != null)
                {
                    try { client.Close(); }
                    catch (Exception) { }
                }
                _lanBindFailed = true;
                _lanClient = null;
            }
            catch (ObjectDisposedException)
            {
                if (client != null)
                {
                    try { client.Close(); }
                    catch (Exception) { }
                }
                _lanBindFailed = true;
                _lanClient = null;
            }
            if (lanGrid != null && !lanGrid.IsDisposed)
                lanGrid.Invalidate();
        }

        void StopLanDiscovery()
        {
            if (_lanClient != null)
            {
                try { _lanClient.Close(); }
                catch (Exception) { }
                _lanClient = null;
            }
        }

        void PollLanDiscovery()
        {
            if (snapshot || playing != null || _lanClient == null || lanGrid == null || lanGrid.IsDisposed)
                return;
            DateTime now = DateTime.UtcNow;
            try
            {
                while (_lanClient.Available > 0)
                {
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _lanClient.Receive(ref from);
                    string text = Encoding.UTF8.GetString(data);
                    LanHost host = ParseLanBeacon(text, from.Address.ToString(), now);
                    if (host != null)
                        _lanHosts[host.Key] = host;
                }
            }
            catch (SocketException) { }
            catch (ObjectDisposedException) { return; }

            var expired = new List<string>();
            foreach (var kv in _lanHosts)
            {
                if ((now - kv.Value.LastSeen).TotalSeconds > 5.0)
                    expired.Add(kv.Key);
            }
            for (int i = 0; i < expired.Count; i++)
                _lanHosts.Remove(expired[i]);

            var sorted = _lanHosts.Values
                .OrderByDescending(h => h.LastSeen)
                .ThenBy(h => h.Address, StringComparer.Ordinal)
                .ToList();
            string shown = string.Join("\n", sorted.Select(h => h.Key + "|" + h.Name + "|" + h).ToArray());
            if (shown != _lanShown)
            {
                _lanShown = shown;
                var current = lanGrid.CurrentRow != null ? lanGrid.CurrentRow.Tag as LanHost : null;
                int top = lanGrid.FirstDisplayedScrollingRowIndex;
                lanGrid.Rows.Clear();
                foreach (var host in sorted)
                {
                    int mode = Array.IndexOf(MpModeIds, host.Mode), map = Array.IndexOf(MpMapIds, host.Level);
                    string title = host.Name.Length > 0 ? host.Name : host.Host;
                    int row = lanGrid.Rows.Add(title, host.Host,
                                               (map >= 0 ? MpMapNames[map] : host.Level) + ", " + (mode >= 0 ? MpModeNames[mode] : host.Mode),
                                               host.Players + "/" + host.MaxPlayers, host.Action);
                    lanGrid.Rows[row].Tag = host;
                    if (host.Joinable)
                        lanGrid.Rows[row].Cells[4] = new DataGridViewButtonCell { Value = host.Action, FlatStyle = FlatStyle.Flat };
                    lanGrid.Rows[row].Cells[0].ToolTipText = host.Address + ":" + host.Port;
                    if (current != null && current.Key == host.Key)
                        lanGrid.CurrentCell = lanGrid.Rows[row].Cells[0];
                }
                if (top > 0 && top < lanGrid.RowCount)
                    lanGrid.FirstDisplayedScrollingRowIndex = top;
                lanGrid.Invalidate();
            }
        }

        void SyncServerField(TextField src, TextField dst)
        {
            if (_syncingMpServer || src == null || dst == null)
                return;
            _syncingMpServer = true;
            try
            {
                if (dst.Box.Text != src.Box.Text)
                    dst.Box.Text = src.Box.Text;
            }
            finally { _syncingMpServer = false; }
        }

        static string[] LoadCoopSaveSlotLabels(string engineDir)
        {
            var labels = new[] { "New (unsaved)", "Slot 1 (empty)", "Slot 2 (empty)", "Slot 3 (empty)" };
            if (string.IsNullOrEmpty(engineDir))
                return labels;
            for (int slot = 1; slot <= 3; slot++)
            {
                string path = Path.Combine(engineDir, "coop-slot" + slot.ToString(CultureInfo.InvariantCulture) + ".save");
                if (!File.Exists(path))
                    continue;
                try
                {
                    string[] lines = File.ReadAllLines(path);
                    if (lines.Length == 0 || lines[0].Trim() != "DCOTECOOPSAVE1")
                    {
                        labels[slot] = "Slot " + slot.ToString(CultureInfo.InvariantCulture) + " (unreadable)";
                        continue;
                    }
                    string lvl = "";
                    long ts = 0;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        string ln = lines[i];
                        if (ln.StartsWith("level=", StringComparison.Ordinal))
                            lvl = ln.Substring(6).Trim();
                        else if (ln.StartsWith("saved_at=", StringComparison.Ordinal))
                            long.TryParse(ln.Substring(9).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out ts);
                    }
                    string when = (ts > 0 && ts <= 253402300799L) ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(ts).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
                    if (lvl.Length > 0 && when.Length > 0)
                        labels[slot] = "Slot " + slot.ToString(CultureInfo.InvariantCulture) + " (" + lvl + ", " + when + ")";
                    else if (lvl.Length > 0)
                        labels[slot] = "Slot " + slot.ToString(CultureInfo.InvariantCulture) + " (" + lvl + ")";
                    else
                        labels[slot] = "Slot " + slot.ToString(CultureInfo.InvariantCulture) + " (saved)";
                }
                catch (IOException) { labels[slot] = "Slot " + slot.ToString(CultureInfo.InvariantCulture) + " (unreadable)"; }
                catch (UnauthorizedAccessException) { labels[slot] = "Slot " + slot.ToString(CultureInfo.InvariantCulture) + " (unreadable)"; }
            }
            return labels;
        }

        static string InitialWhoCanJoin(Dictionary<string, string> prefs)
        {
            string value;
            if (prefs.TryGetValue("who_can_join", out value) && MpWhoIds.Contains(value))
                return value;
            bool isOnline = !prefs.TryGetValue("online", out value) || value != "0";
            bool isListed = !prefs.TryGetValue("listed", out value) || value != "0";
            if (!isOnline)
                return "network";
            return isListed ? "anyone" : "friends";
        }

        void ResetHostingPrefs()
        {
            if (!MessageDialog.Ask(this, Text, "Restore hosting options on this tab back to defaults? Your Player Name will be kept.", Severity.Warning, "Reset"))
                return;
            Select(cbMpMode, "coop");
            Select(cbMpMap, "01_HOUSE");
            Select(cbMpDifficulty, "2");
            Select(cbMpCoopSlot, "0");
            Select(cbMpWho, "anyone");
            tbMpRoomName.Box.Text = "";
            tbMpHostServer.Box.Text = PsyNetServer;
            Select(cbMpWeaponSet, "default");
            Select(cbMpScoreLimit, "0");
            Select(cbMpTimeLimit, "0");
            Select(cbMpLives, "0");
            chkMpAllowMods.Checked = false;
            chkMpFriendlyFire.Checked = false;
            chkMpCoopEnemies.Checked = false;
            UpdateMultiplayerRuleVisibility();
            LayoutMultiplayerPage();
        }

        Label MpNote(ref int y, string text, List<Control> bucket)
        {
            var lbl = Note(_mpContent, ref y, text);
            lbl.UseMnemonic = false;
            TrackMpItem(lbl, bucket);
            return lbl;
        }

        Label MpSubHead(ref int y, string text, List<Control> bucket)
        {
            var lbl = SubHead(_mpContent, ref y, text);
            lbl.UseMnemonic = false;
            TrackMpItem(lbl, bucket);
            return lbl;
        }

        Surface MpCard(ref int y, string glyph, string title, string description, Control right, List<Control> bucket)
        {
            InkLabel ignored;
            return MpCard(ref y, glyph, title, description, right, bucket, out ignored);
        }

        Surface MpCard(ref int y, string glyph, string title, string description, Control right, List<Control> bucket, out InkLabel descLabel)
        {
            var card = Card(_mpContent, ref y, glyph, title, description, right, out descLabel);
            TrackMpItem(card, bucket);
            return card;
        }

        Control BuildMultiplayerPage()
        {
            int y;
            _mpPagePanel = NewPage(T.Get("nav_multiplayer"), out y);
            _mpItems.Clear();
            _mpJoinItems.Clear();
            _mpHostItems.Clear();
            _mpContent = new Panel { BackColor = Color.Transparent, Left = 0, Top = y, Width = CardWidth() };
            _mpPagePanel.Controls.Add(_mpContent);

            var prefs = ReadKeyValues(MultiplayerPrefs);
            string value;
            var addresses = LocalAddresses();
            int iy = 0;

            MpNote(ref iy, "Up to 8 players across Windows, macOS and Linux. After Start Hosting, wait at the main menu until another player joins.", null);
            string last = LastMultiplayerStart();
            if (last != null)
                MpNote(ref iy, last, null);

            // Join / Host switcher
            _btnMpTabJoin = Theme.Button("Join a Game", true, null).Fit(132);
            _btnMpTabHost = Theme.Button("Host a Game", false, null).Fit(132);
            _mpSwitcher = new Panel
            {
                BackColor = Color.Transparent,
                Height = Math.Max(_btnMpTabJoin.Height, _btnMpTabHost.Height) + Theme.S(6),
                Width = CardWidth()
            };
            _btnMpTabJoin.Top = Theme.S(2);
            _btnMpTabHost.Top = Theme.S(2);
            _btnMpTabJoin.Click += (o, e) => SetMultiplayerTab(false);
            _btnMpTabHost.Click += (o, e) => SetMultiplayerTab(true);
            _mpSwitcher.Controls.Add(_btnMpTabJoin);
            _mpSwitcher.Controls.Add(_btnMpTabHost);
            _mpContent.Controls.Add(_mpSwitcher);
            TrackMpItem(_mpSwitcher, null);
            iy = _mpSwitcher.Bottom + Theme.S(CardGap);

            // Shared Player Name
            tbMpName = new TextField { Width = Theme.S(220) };
            tbMpName.Box.MaxLength = 23;
            tbMpName.Box.Text = prefs.TryGetValue("name", out value) && value.Length > 0 ? value : "Player";
            MpCard(ref iy, Theme.GlyphPerson, "Player Name", "How the other players see you.", tbMpName, null);

            // --- Join tab ---
            BuildPublicGames(_mpContent, ref iy);
            BuildLanGames(_mpContent, ref iy);

            MpSubHead(ref iy, "Join by Address or Room Code", _mpJoinItems);
            tbMpAddress = new TextField { Width = Theme.S(220) };
            tbMpAddress.Box.MaxLength = 63;
            tbMpAddress.Box.Text = prefs.TryGetValue("address", out value) ? value : "";
            MpCard(ref iy, Theme.GlyphGame, "Host Address or Room Code", "An address, a room code, or an invite (CODE@server).", tbMpAddress, _mpJoinItems);

            string savedServer = prefs.TryGetValue("server", out value) && value.Length > 0 ? value : PsyNetServer;
            tbMpServer = new TextField { Width = Theme.S(220) };
            tbMpServer.Box.MaxLength = 63;
            tbMpServer.Box.Text = savedServer;
            MpCard(ref iy, Theme.GlyphGame, "PsyNet Server", "The server for online rooms and Public Games, as host:port.", tbMpServer, _mpJoinItems);

            _btnMpJoin = Theme.Button("Join Game", true, null).Fit(116);
            _btnMpJoin.Click += (o, e) => PlayMultiplayer(false);
            MpCard(ref iy, Theme.GlyphGamepad, "Direct Join", "Checks that the host answers before starting the game.", _btnMpJoin, _mpJoinItems);

            // --- Host tab ---
            _btnMpHost = Theme.Button("Start Hosting", true, null).Fit(126);
            _btnMpResetHost = Theme.Button("Reset Hosting", false, null).Fit(120);
            var hostPair = new Panel
            {
                BackColor = Color.Transparent,
                Size = new Size(_btnMpResetHost.Width + Theme.S(8) + _btnMpHost.Width, Math.Max(_btnMpResetHost.Height, _btnMpHost.Height))
            };
            _btnMpHost.Location = new Point(_btnMpResetHost.Width + Theme.S(8), 0);
            hostPair.Controls.Add(_btnMpResetHost);
            hostPair.Controls.Add(_btnMpHost);
            _btnMpHost.Click += (o, e) => PlayMultiplayer(true);
            _btnMpResetHost.Click += (o, e) => ResetHostingPrefs();
            MpCard(ref iy, Theme.GlyphGamepad, "Host a Game",
                   (addresses.Count > 0 ? "Your address: " + string.Join(", ", addresses.ToArray()) + ". " : "") +
                   "Hosting uses UDP port " + MultiplayerPort + " (and UDP " + MultiplayerLanPort + " for LAN discovery).",
                   hostPair, _mpHostItems);

            MpSubHead(ref iy, "Game", _mpHostItems);
            var modePairs = new string[MpModeIds.Length * 2];
            for (int i = 0; i < MpModeIds.Length; i++) { modePairs[i * 2] = MpModeIds[i]; modePairs[i * 2 + 1] = MpModeNames[i]; }
            cbMpMode = Options(modePairs);
            cbMpMode.Width = Theme.S(220);
            Select(cbMpMode, prefs.TryGetValue("mode", out value) && MpModeIds.Contains(value) ? value : "coop");
            cbMpMode.SelectedIndexChanged += (o, e) => { UpdateMultiplayerRuleVisibility(); LayoutMultiplayerPage(); };
            MpCard(ref iy, Theme.GlyphGamepad, "Mode", "Game mode when you host.", cbMpMode, _mpHostItems);

            var mapPairs = new string[MpMapIds.Length * 2];
            for (int i = 0; i < MpMapIds.Length; i++) { mapPairs[i * 2] = MpMapIds[i]; mapPairs[i * 2 + 1] = MpMapNames[i]; }
            cbMpMap = Options(mapPairs);
            cbMpMap.Width = Theme.S(220);
            Select(cbMpMap, prefs.TryGetValue("level", out value) && MpMapIds.Contains(value) ? value : "01_HOUSE");
            MpCard(ref iy, Theme.GlyphGame, "Map", "Starting level. Players who join load the host's map.", cbMpMap, _mpHostItems);

            cbMpDifficulty = Options("1", "Easy", "2", "Normal", "3", "Hard", "4", "Mythos");
            cbMpDifficulty.Width = Theme.S(220);
            Select(cbMpDifficulty, prefs.TryGetValue("difficulty", out value) && value.Length == 1 && value[0] >= '1' && value[0] <= '4' ? value : "2");
            MpCard(ref iy, Theme.GlyphGame, "Difficulty", "Everyone plays at this difficulty.", cbMpDifficulty, _mpHostItems);

            var slotLabels = LoadCoopSaveSlotLabels(string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "Engine"));
            cbMpCoopSlot = Options("0", slotLabels[0], "1", slotLabels[1], "2", slotLabels[2], "3", slotLabels[3]);
            cbMpCoopSlot.Width = Theme.S(260);
            Select(cbMpCoopSlot, prefs.TryGetValue("coop_slot", out value) && value.Length == 1 && value[0] >= '1' && value[0] <= '3' ? value : "0");
            _mpCoopSlotCard = MpCard(ref iy, Theme.GlyphFolder, "Co-op Save Slot", "Reserves a shared world slot (1 to 3) for the host co-op save store.", cbMpCoopSlot, _mpHostItems);

            MpSubHead(ref iy, "Room", _mpHostItems);
            var whoPairs = new string[MpWhoIds.Length * 2];
            for (int i = 0; i < MpWhoIds.Length; i++) { whoPairs[i * 2] = MpWhoIds[i]; whoPairs[i * 2 + 1] = MpWhoNames[i]; }
            cbMpWho = Options(whoPairs);
            cbMpWho.Width = Theme.S(240);
            string initWho = InitialWhoCanJoin(prefs);
            Select(cbMpWho, initWho);
            cbMpWho.SelectedIndexChanged += (o, e) => { UpdateMultiplayerRuleVisibility(); LayoutMultiplayerPage(); };
            MpCard(ref iy, Theme.GlyphGame, "Who Can Join", WhoHelpText(initWho), cbMpWho, _mpHostItems, out _lblMpWhoDesc);

            tbMpRoomName = new TextField { Width = Theme.S(220) };
            tbMpRoomName.Box.MaxLength = 48;
            tbMpRoomName.Box.Text = prefs.TryGetValue("room_name", out value) ? value : "";
            MpCard(ref iy, Theme.GlyphGame, "Room Name", "Shown in Public Games and LAN discovery.", tbMpRoomName, _mpHostItems);

            tbMpHostServer = new TextField { Width = Theme.S(220) };
            tbMpHostServer.Box.MaxLength = 63;
            tbMpHostServer.Box.Text = savedServer;
            tbMpServer.Box.TextChanged += (o, e) => SyncServerField(tbMpServer, tbMpHostServer);
            tbMpHostServer.Box.TextChanged += (o, e) => SyncServerField(tbMpHostServer, tbMpServer);
            _mpHostServerCard = MpCard(ref iy, Theme.GlyphGame, "PsyNet Server", "The server for online rooms and Public Games, as host:port.", tbMpHostServer, _mpHostItems);

            MpSubHead(ref iy, "Match Rules", _mpHostItems);
            var weaponPairs = new string[MpWeaponIds.Length * 2];
            for (int i = 0; i < MpWeaponIds.Length; i++) { weaponPairs[i * 2] = MpWeaponIds[i]; weaponPairs[i * 2 + 1] = MpWeaponNames[i]; }
            cbMpWeaponSet = Options(weaponPairs);
            cbMpWeaponSet.Width = Theme.S(220);
            Select(cbMpWeaponSet, prefs.TryGetValue("weapon_set", out value) && MpWeaponIds.Contains(value) ? value : "default");
            MpCard(ref iy, Theme.GlyphGamepad, "Weapon Set", "Starting weapons granted each round or match.", cbMpWeaponSet, _mpHostItems);

            var scorePairs = new string[MpScoreValues.Length * 2];
            for (int i = 0; i < MpScoreValues.Length; i++)
            {
                scorePairs[i * 2] = MpScoreValues[i].ToString(CultureInfo.InvariantCulture);
                scorePairs[i * 2 + 1] = MpScoreValues[i] == 0 ? "Mode Default" : MpScoreValues[i].ToString(CultureInfo.InvariantCulture);
            }
            cbMpScoreLimit = Options(scorePairs);
            cbMpScoreLimit.Width = Theme.S(180);
            int parsedScore;
            if (prefs.TryGetValue("score_limit", out value) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsedScore) && MpScoreValues.Contains(parsedScore))
                Select(cbMpScoreLimit, parsedScore.ToString(CultureInfo.InvariantCulture));
            _mpScoreCard = MpCard(ref iy, Theme.GlyphGame, "Score Limit", "Target score to win the match.", cbMpScoreLimit, _mpHostItems);

            var timePairs = new string[MpTimeValues.Length * 2];
            for (int i = 0; i < MpTimeValues.Length; i++)
            {
                timePairs[i * 2] = MpTimeValues[i].ToString(CultureInfo.InvariantCulture);
                timePairs[i * 2 + 1] = MpTimeValues[i] == 0 ? "Mode Default" : (MpTimeValues[i] / 60) + " minutes";
            }
            cbMpTimeLimit = Options(timePairs);
            cbMpTimeLimit.Width = Theme.S(180);
            int parsedTime;
            if (prefs.TryGetValue("time_limit", out value) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsedTime) && MpTimeValues.Contains(parsedTime))
                Select(cbMpTimeLimit, parsedTime.ToString(CultureInfo.InvariantCulture));
            _mpTimeCard = MpCard(ref iy, Theme.GlyphGame, "Time Limit", "Maximum match length.", cbMpTimeLimit, _mpHostItems);

            var livesPairs = new string[MpLivesValues.Length * 2];
            for (int i = 0; i < MpLivesValues.Length; i++)
            {
                livesPairs[i * 2] = MpLivesValues[i].ToString(CultureInfo.InvariantCulture);
                livesPairs[i * 2 + 1] = MpLivesValues[i] == 0 ? "Mode Default (3)" : MpLivesValues[i].ToString(CultureInfo.InvariantCulture);
            }
            cbMpLives = Options(livesPairs);
            cbMpLives.Width = Theme.S(180);
            int parsedLives;
            if (prefs.TryGetValue("lives", out value) && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsedLives) && MpLivesValues.Contains(parsedLives))
                Select(cbMpLives, parsedLives.ToString(CultureInfo.InvariantCulture));
            _mpLivesCard = MpCard(ref iy, Theme.GlyphGame, "Lives", "Lives per player in Elimination.", cbMpLives, _mpHostItems);

            chkMpAllowMods = Toggle(_mpContent, ref iy, Theme.GlyphPuzzle, "Allow Mods", "Off turns off everyone's mod packs while in multiplayer. On lets players keep their own mods.");
            chkMpAllowMods.Checked = prefs.TryGetValue("allow_mods", out value) && value == "1";
            TrackMpItem(chkMpAllowMods.Parent, _mpHostItems);

            chkMpFriendlyFire = Toggle(_mpContent, ref iy, Theme.GlyphGame, "Friendly Fire", "Players' shots hurt each other. Off disables team damage.");
            chkMpFriendlyFire.Checked = prefs.TryGetValue("friendly_fire", out value) && value == "1";
            _mpFriendlyCard = chkMpFriendlyFire.Parent;
            TrackMpItem(_mpFriendlyCard, _mpHostItems);

            chkMpCoopEnemies = Toggle(_mpContent, ref iy, Theme.GlyphGame, "Twice the Enemies", "Each enemy a level adds comes twice in every player's game.");
            chkMpCoopEnemies.Checked = prefs.TryGetValue("coop_enemies", out value) && value == "1";
            _mpEnemiesCard = chkMpCoopEnemies.Parent;
            TrackMpItem(_mpEnemiesCard, _mpHostItems);

            // --- Catch Up (always visible) ---
            _btnMpCatchup = Theme.Button("Teleport to Player", false, null).Fit(170);
            _btnMpCatchup.Enabled = playing != null && !playing.HasExited;
            _btnMpCatchup.Click += (o, e) =>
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
            MpCard(ref iy, Theme.GlyphPerson, "Catch Up", "Go to where another player is, such as past a door that closed behind you. Or press F10 in the game.", _btnMpCatchup, null);

            // Lifecycle wiring for timers and resize
            lobbyTimer = new Timer { Interval = 500 };
            lobbyTimer.Tick += (o, e) =>
            {
                int wait = Form.ActiveForm != null ? 5000 : 15000;
                if (!snapshot && playing == null && !_mpIsHost && WindowState != FormWindowState.Minimized && !tbMpServer.ContainsFocus &&
                    (!lobbyAsked.IsRunning || lobbyAsked.ElapsedMilliseconds >= wait))
                    RefreshPublicRooms(false);
            };
            _lanTimer = new Timer { Interval = 500 };
            _lanTimer.Tick += (o, e) => PollLanDiscovery();

            _mpPagePanel.VisibleChanged += (o, e) => UpdateMultiplayerTimers();
            _mpPagePanel.Resize += (o, e) => LayoutMultiplayerPage();
            _mpPagePanel.Disposed += (o, e) =>
            {
                if (lobbyTimer != null) { lobbyTimer.Dispose(); lobbyTimer = null; }
                if (_lanTimer != null) { _lanTimer.Dispose(); _lanTimer = null; }
                StopLanDiscovery();
            };

            SetMultiplayerTab(_mpIsHost);
            return _mpPagePanel;
        }

        /// <summary>The Public Games list: the rooms on the PsyNet server, each with its own Join. It updates while the page shows.</summary>
        void BuildPublicGames(Panel p, ref int y)
        {
            var refresh = Theme.Button("Refresh", false, null).Fit(90);
            refresh.Click += (o, e) => RefreshPublicRooms(true);
            var headerCard = Card(p, ref y, Theme.GlyphGamepad, "Public Games", "Rooms that hosts listed on the PsyNet server. Joining one needs no address. The list updates by itself.", refresh, out _lblMpLobbyDesc);
            TrackMpItem(headerCard, _mpJoinItems);
            lobbyGrid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                ColumnHeadersVisible = false,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ScrollBars = ScrollBars.Vertical,
                AccessibleName = "Public Games",
            };
            lobbyGrid.DefaultCellStyle.Font = Theme.Body;
            lobbyGrid.DefaultCellStyle.Padding = new Padding(Theme.S(8), 0, Theme.S(4), 0);
            int[] weights = { 34, 22, 36 };
            for (int c = 0; c < weights.Length; c++)
                lobbyGrid.Columns.Add(new DataGridViewTextBoxColumn { AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weights[c], SortMode = DataGridViewColumnSortMode.NotSortable, Tag = c == 0 ? "value" : null });
            lobbyGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = Theme.S(56), AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
            lobbyGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = Theme.S(120), AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
            lobbyGrid.CellPainting += (o, e) =>
            {
                if (e.ColumnIndex != 4 || e.RowIndex < 0)
                    return;
                var room = lobbyGrid.Rows[e.RowIndex].Tag as PublicRoom;
                if (room == null || !room.Joinable)
                    return;
                e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
                var box = Rectangle.Inflate(e.CellBounds, -Theme.S(8), -Theme.S(4));
                using (var fill = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(fill, box);
                TextRenderer.DrawText(e.Graphics, "Join", Theme.Body, box, Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                e.Handled = true;
            };
            lobbyGrid.Paint += (o, e) =>
            {
                if (lobbyGrid.RowCount == 0)
                    TextRenderer.DrawText(e.Graphics, lobbyText, Theme.Body, Rectangle.Inflate(lobbyGrid.ClientRectangle, -Theme.S(16), -Theme.S(8)), Theme.TextSecondary,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            };
            lobbyGrid.CellClick += (o, e) => { if (e.ColumnIndex == 4 && e.RowIndex >= 0) JoinPublicRoom(e.RowIndex); };
            lobbyGrid.CellDoubleClick += (o, e) => { if (e.ColumnIndex != 4 && e.RowIndex >= 0) JoinPublicRoom(e.RowIndex); };
            lobbyGrid.KeyDown += (o, e) =>
            {
                if ((e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) || lobbyGrid.CurrentRow == null)
                    return;
                e.Handled = true;
                JoinPublicRoom(lobbyGrid.CurrentRow.Index);
            };
            var gridCard = GridCard(p, ref y, lobbyGrid, 160);
            TrackMpItem(gridCard, _mpJoinItems);
            grids.Add(new KeyValuePair<DataGridView, bool>(lobbyGrid, false));
            StyleGrid(lobbyGrid, false);
            lobbyGrid.RowTemplate.Height = Math.Max(TextRenderer.MeasureText("Ag", Theme.Body).Height + Theme.S(14), Theme.S(36));
            lobbyGrid.HandleCreated += (o, e) => StyleGrid(lobbyGrid, false);
            foreach (Control c in lobbyGrid.Controls)
                c.HandleCreated += (o, e) => Theme.StyleScrollBars((Control)o);
        }

        /// <summary>The Local Network (LAN) list: hosts broadcasting DCOTELAN1 on UDP port 39742.</summary>
        void BuildLanGames(Panel p, ref int y)
        {
            var headerCard = Card(p, ref y, Theme.GlyphOpen, "Local Network (LAN)", "Games hosted on your local network appear here automatically while this tab is open.", null);
            TrackMpItem(headerCard, _mpJoinItems);
            lanGrid = new DataGridView
            {
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                AllowUserToResizeColumns = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                RowHeadersVisible = false,
                ColumnHeadersVisible = false,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ScrollBars = ScrollBars.Vertical,
                AccessibleName = "Local Network (LAN)",
            };
            lanGrid.DefaultCellStyle.Font = Theme.Body;
            lanGrid.DefaultCellStyle.Padding = new Padding(Theme.S(8), 0, Theme.S(4), 0);
            int[] weights = { 34, 22, 36 };
            for (int c = 0; c < weights.Length; c++)
                lanGrid.Columns.Add(new DataGridViewTextBoxColumn { AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FillWeight = weights[c], SortMode = DataGridViewColumnSortMode.NotSortable, Tag = c == 0 ? "value" : null });
            lanGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = Theme.S(56), AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
            lanGrid.Columns.Add(new DataGridViewTextBoxColumn { Width = Theme.S(120), AutoSizeMode = DataGridViewAutoSizeColumnMode.None, SortMode = DataGridViewColumnSortMode.NotSortable });
            lanGrid.CellPainting += (o, e) =>
            {
                if (e.ColumnIndex != 4 || e.RowIndex < 0)
                    return;
                var host = lanGrid.Rows[e.RowIndex].Tag as LanHost;
                if (host == null)
                    return;
                e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);
                if (host.Joinable)
                {
                    var box = Rectangle.Inflate(e.CellBounds, -Theme.S(8), -Theme.S(4));
                    using (var fill = new SolidBrush(Theme.Accent))
                        e.Graphics.FillRectangle(fill, box);
                    TextRenderer.DrawText(e.Graphics, "Join", Theme.Body, box, Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                else
                {
                    TextRenderer.DrawText(e.Graphics, host.Action, Theme.Body, e.CellBounds, Theme.TextDisabled, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                e.Handled = true;
            };
            lanGrid.Paint += (o, e) =>
            {
                if (lanGrid.RowCount == 0)
                {
                    string emptyText = _lanBindFailed
                        ? "Could not listen on UDP " + MultiplayerLanPort + ". You can still join by address below."
                        : "Listening for games on your local network (UDP " + MultiplayerLanPort + ")...";
                    TextRenderer.DrawText(e.Graphics, emptyText, Theme.Body, Rectangle.Inflate(lanGrid.ClientRectangle, -Theme.S(16), -Theme.S(8)), Theme.TextSecondary,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                }
            };
            lanGrid.CellClick += (o, e) => { if (e.ColumnIndex == 4 && e.RowIndex >= 0) JoinLanHost(e.RowIndex); };
            lanGrid.CellDoubleClick += (o, e) => { if (e.ColumnIndex != 4 && e.RowIndex >= 0) JoinLanHost(e.RowIndex); };
            lanGrid.KeyDown += (o, e) =>
            {
                if ((e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space) || lanGrid.CurrentRow == null)
                    return;
                e.Handled = true;
                JoinLanHost(lanGrid.CurrentRow.Index);
            };
            var gridCard = GridCard(p, ref y, lanGrid, 120);
            TrackMpItem(gridCard, _mpJoinItems);
            grids.Add(new KeyValuePair<DataGridView, bool>(lanGrid, false));
            StyleGrid(lanGrid, false);
            lanGrid.RowTemplate.Height = Math.Max(TextRenderer.MeasureText("Ag", Theme.Body).Height + Theme.S(14), Theme.S(36));
            lanGrid.HandleCreated += (o, e) => StyleGrid(lanGrid, false);
            foreach (Control c in lanGrid.Controls)
                c.HandleCreated += (o, e) => Theme.StyleScrollBars((Control)o);
        }

        void JoinLanHost(int row)
        {
            var host = lanGrid.Rows[row].Tag as LanHost;
            if (host == null)
                return;
            if (!host.Joinable)
            {
                MessageDialog.Show(this, Text, "That game can't be joined: " + host + ".", Severity.Warning);
                return;
            }
            tbMpAddress.Box.Text = host.Endpoint;
            PlayMultiplayer(false);
        }

        void JoinPublicRoom(int row)
        {
            var room = lobbyGrid.Rows[row].Tag as PublicRoom;
            if (room == null)
                return;
            if (!room.Joinable)
            {
                MessageDialog.Show(this, Text, "That room can't be joined: " + room + ".", Severity.Warning);
                return;
            }
            // with the server the list came from: the PsyNet Server field may have changed since
            tbMpAddress.Box.Text = room.Code + "@" + lobbyServer;
            PlayMultiplayer(false);
        }

        /// <summary>Asks the PsyNet server for its rooms in the background, one question at a time. asked: with the Refresh button.</summary>
        void RefreshPublicRooms(bool asked)
        {
            if (lobbyAsking)
                return;
            string server = tbMpServer.Box.Text.Trim();
            if (server.Length == 0)
                server = PsyNetServer;
            lobbyAsking = true;
            lobbyAsked.Restart();
            System.Threading.ThreadPool.QueueUserWorkItem(ignored =>
            {
                string problem;
                List<PublicRoom> rooms;
                try { rooms = QueryPublicRooms(server, out problem); }
                catch (Exception ex)
                {
                    rooms = new List<PublicRoom>();
                    problem = "Can't list public games: " + ex.Message;
                }
                try { BeginInvoke(new Action(() => ShowPublicRooms(server, rooms, problem, asked))); }
                catch (InvalidOperationException) { }       // the launcher was closed meanwhile
            });
        }

        void ShowPublicRooms(string server, List<PublicRoom> rooms, string problem, bool asked)
        {
            lobbyAsking = false;
            if (IsDisposed || lobbyGrid.IsDisposed)
                return;
            lobbyMisses = problem == null ? 0 : lobbyMisses + 1;
            // one lost answer doesn't empty the list
            if (problem != null && !asked && lobbyMisses < 2 && lobbyGrid.RowCount > 0 && server == lobbyServer)
                return;
            lobbyServer = server;
            int totalPlayers = rooms.Sum(r => Math.Max(0, r.Players));
            string roomWord = rooms.Count == 1 ? "room" : "rooms";
            lobbyText = problem ?? (rooms.Count == 0
                ? "Connected to PsyNet (" + server + "). No public games right now. Host one and it shows here."
                : "Connected to PsyNet (" + server + "). " + HomePagePanel.FormatOnlinePlayers(totalPlayers) + " in " + rooms.Count + " " + roomWord + ".");
            if (_lblMpLobbyDesc != null && !_lblMpLobbyDesc.IsDisposed)
            {
                _lblMpLobbyDesc.Text = problem != null
                    ? "Rooms that hosts listed on the PsyNet server. Joining one needs no address. The list updates by itself."
                    : rooms.Count == 0
                        ? "Connected to PsyNet (" + server + "). No players online right now."
                        : "Connected to PsyNet (" + server + "). " + HomePagePanel.FormatOnlinePlayers(totalPlayers) + " in " + rooms.Count + " " + roomWord + ".";
            }
            if (_homePanel != null && !_homePanel.IsDisposed)
                _homePanel.SetOnlinePlayers(problem == null ? (int?)totalPlayers : null);
            var sorted = rooms.OrderByDescending(r => r.Joinable).ThenBy(r => r.Code, StringComparer.Ordinal).ToList();
            string shown = string.Join("\n", sorted.Select(r => r.Code + "|" + r).ToArray());
            if (shown != lobbyShown)        // leave the selection and the scroll position alone when nothing changed
            {
                lobbyShown = shown;
                var current = lobbyGrid.CurrentRow != null ? lobbyGrid.CurrentRow.Tag as PublicRoom : null;
                int top = lobbyGrid.FirstDisplayedScrollingRowIndex;
                lobbyGrid.Rows.Clear();
                foreach (var room in sorted)
                {
                    int mode = Array.IndexOf(MpModeIds, room.Mode), map = Array.IndexOf(MpMapIds, room.Level);
                    int row = lobbyGrid.Rows.Add(room.Name.Length > 0 ? room.Name : room.Code, room.Host,
                                                 (map >= 0 ? MpMapNames[map] : room.Level) + ", " + (mode >= 0 ? MpModeNames[mode] : room.Mode),
                                                 room.Players + "/" + room.MaxPlayers, room.Action);
                    lobbyGrid.Rows[row].Tag = room;
                    if (room.Joinable)
                        lobbyGrid.Rows[row].Cells[4] = new DataGridViewButtonCell { Value = room.Action, FlatStyle = FlatStyle.Flat };
                    lobbyGrid.Rows[row].Cells[0].ToolTipText = "Room " + room.Code;
                    if (current != null && current.Code == room.Code)
                        lobbyGrid.CurrentCell = lobbyGrid.Rows[row].Cells[0];
                }
                if (top > 0 && top < lobbyGrid.RowCount)
                    lobbyGrid.FirstDisplayedScrollingRowIndex = top;
            }
            lobbyGrid.Invalidate();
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
        static string CheckHost(string address, int port, out HostPingInfo info)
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
            var to = new IPEndPoint(ip, port);
            byte[] ping = { (byte)'D', (byte)'C', (byte)'M', (byte)'P', MultiplayerProtocol, 7, 0xFF, 0, 0, 0, 0, 0, 1, 0, 0, 0 };
            using (var udp = new UdpClient(AddressFamily.InterNetwork))
            {
                // without this, a "port unreachable" answer makes every later read fail
                udp.Client.IOControl(-1744830452, new byte[] { 0, 0, 0, 0 }, null);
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
            return "No answer from a host at " + address + ". Check that the host has clicked Host and its game is running, that the address is right, that everyone has this version of the launcher, and that the host's firewall lets the game use UDP port " + port + ". Over the internet, the host forwards that port, or both use a VPN such as Tailscale.";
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
            string whoId = Value(cbMpWho);
            bool isOnline = whoId != "network";
            bool isListed = whoId == "anyone";
            // PsyNet (#244): an online host gets a new room code; a room code or invite in Join goes through the server
            string roomServer = server;
            string room = hosting ? (isOnline ? NewRoomCode() : null) : ParseRoom(address, server, out roomServer);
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
            string weaponSet = Value(cbMpWeaponSet);
            if (!MpWeaponIds.Contains(weaponSet)) weaponSet = "default";
            int scoreLimit = 0, timeLimit = 0, lives = 0;
            int.TryParse(Value(cbMpScoreLimit), NumberStyles.None, CultureInfo.InvariantCulture, out scoreLimit);
            int.TryParse(Value(cbMpTimeLimit), NumberStyles.None, CultureInfo.InvariantCulture, out timeLimit);
            int.TryParse(Value(cbMpLives), NumberStyles.None, CultureInfo.InvariantCulture, out lives);
            try
            {
                var prefsText = new StringBuilder();
                prefsText.Append("name=").Append(name).Append("\r\n");
                prefsText.Append("address=").Append(address).Append("\r\n");
                prefsText.Append("mode=").Append(modeId).Append("\r\n");
                prefsText.Append("level=").Append(mapId).Append("\r\n");
                prefsText.Append("difficulty=").Append(Value(cbMpDifficulty)).Append("\r\n");
                prefsText.Append("coop_slot=").Append(Value(cbMpCoopSlot)).Append("\r\n");
                prefsText.Append("who_can_join=").Append(whoId).Append("\r\n");
                prefsText.Append("online=").Append(isOnline ? "1" : "0").Append("\r\n");
                prefsText.Append("listed=").Append(isListed ? "1" : "0").Append("\r\n");
                prefsText.Append("room_name=").Append(roomName).Append("\r\n");
                prefsText.Append("server=").Append(tbMpServer.Box.Text.Trim()).Append("\r\n");
                prefsText.Append("room_server=").Append(room != null ? server : "").Append("\r\n");
                prefsText.Append("weapon_set=").Append(weaponSet).Append("\r\n");
                prefsText.Append("score_limit=").Append(scoreLimit.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                prefsText.Append("time_limit=").Append(timeLimit.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                prefsText.Append("lives=").Append(lives.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                prefsText.Append("allow_mods=").Append(chkMpAllowMods.Checked ? "1" : "0").Append("\r\n");
                prefsText.Append("friendly_fire=").Append(chkMpFriendlyFire.Checked ? "1" : "0").Append("\r\n");
                prefsText.Append("coop_enemies=").Append(chkMpCoopEnemies.Checked ? "1" : "0").Append("\r\n");
                File.WriteAllText(MultiplayerPrefs, prefsText.ToString(), new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            string targetHost = address;
            int targetPort = MultiplayerPort;
            if (!hosting && room == null)
            {
                if (!ParseHostAddress(address, out targetHost, out targetPort))
                {
                    tbMpAddress.Box.Focus();
                    SetStatus("Enter a host address (with optional :port between 1024 and 65535) or a room code to join.", Ink.Warn);
                    return;
                }
            }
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
                try { problem = CheckHost(targetHost, targetPort, out info); }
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
            else
                SetStatus("Hosting on your local network. Friends can find you in Join a Game, Local Network (LAN).", Ink.Good);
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
                    session.Append("listed=").Append(isListed ? '1' : '0').Append('\n');
            }
            else if (!hosting)
                session.Append("address=").Append(targetHost).Append('\n');
            session.Append("port=").Append(hosting || room != null ? MultiplayerPort : targetPort).Append('\n');
            session.Append("name=").Append(name).Append('\n');
            session.Append("level=").Append(hosting ? mapId : (info != null ? info.Level : "01_HOUSE")).Append('\n');
            session.Append("mode=").Append(hosting ? modeId : MpModeIds[info != null && info.Mode < MpModeIds.Length ? info.Mode : 0]).Append('\n');
            session.Append("mods_active=").Append(modsActive ? '1' : '0').Append('\n');
            if (hosting)
            {
                if (roomName.Length > 0)
                    session.Append("server_name=").Append(roomName).Append('\n');
                session.Append("difficulty=").Append(Value(cbMpDifficulty)).Append('\n');
                session.Append("allow_mods=").Append(allowMods ? '1' : '0').Append('\n');
                session.Append("friendly_fire=").Append(chkMpFriendlyFire.Checked ? '1' : '0').Append('\n');
                session.Append("coop_enemies=").Append(chkMpCoopEnemies.Checked ? '1' : '0').Append('\n');
                string coopSlot = Value(cbMpCoopSlot);
                if (modeId == "coop" && coopSlot.Length == 1 && coopSlot[0] >= '1' && coopSlot[0] <= '3')
                    session.Append("coop_slot=").Append(coopSlot).Append('\n');
                if (weaponSet != "default")
                    session.Append("weapon_set=").Append(weaponSet).Append('\n');
                if (MpScoreLimitModes.Contains(modeId) && scoreLimit > 0)
                    session.Append("score_limit=").Append(scoreLimit.ToString(CultureInfo.InvariantCulture)).Append('\n');
                if (modeId != "coop" && modeId != "last_stand" && timeLimit > 0)
                    session.Append("time_limit=").Append(timeLimit.ToString(CultureInfo.InvariantCulture)).Append('\n');
                if (modeId == "elimination" && lives > 0)
                    session.Append("lives=").Append(lives.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            session.Append("created=").Append((long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).Append('\n');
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
