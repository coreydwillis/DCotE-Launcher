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
        TextField tbMpName, tbMpAddress;
        FluentCombo cbMpMode, cbMpMap, cbMpDifficulty;
        CheckBox chkMpAllowMods;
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

        string MultiplayerPrefs { get { return Path.Combine(dir, Game.PatchDir, "multiplayer.txt"); } }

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
            Card(p, ref y, Theme.GlyphGame, "Host Address", "To join: the address the host's launcher shows.", tbMpAddress);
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

        /// <summary>What happened at the last Host or Join, from the files the game left, or null.</summary>
        string LastMultiplayerStart()
        {
            string engine = Path.Combine(dir, Game.EngineDir);
            if (File.Exists(Path.Combine(engine, "multiplayer-session.txt")))
                return "Last start: the game did not pick up the session. Check that the patch is installed (Settings page), then try again.";
            var status = ReadKeyValues(Path.Combine(engine, "multiplayer-status.txt"));
            string state, reason;
            if (!status.TryGetValue("state", out state))
                return null;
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
            if (name.Length == 0)
                name = "Player";
            if (!hosting && (address.Length == 0 || address.Any(ch => char.IsWhiteSpace(ch) || ch == '=')))
            {
                tbMpAddress.Box.Focus();
                SetStatus("Type the host's address to join.", Ink.Warn);
                return;
            }
            string modeId = Value(cbMpMode);
            string mapId = Value(cbMpMap);
            try
            {
                File.WriteAllText(MultiplayerPrefs, "name=" + name + "\r\naddress=" + address + "\r\nmode=" + modeId + "\r\nlevel=" + mapId + "\r\ndifficulty=" + Value(cbMpDifficulty) + "\r\nallow_mods=" + (chkMpAllowMods.Checked ? "1" : "0") + "\r\nfriendly_fire=" + (chkMpFriendlyFire.Checked ? "1" : "0") + "\r\ncoop_enemies=" + (chkMpCoopEnemies.Checked ? "1" : "0") + "\r\n", new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            string problem;
            HostPingInfo info = null;
            if (hosting)
                problem = CheckHostPort();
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
            bool modsActive = false;
            if (allowMods)
            {
                try { modsActive = new ModLibrary(dir).EnabledPacks().Count > 0; }
                catch (Exception) { }
            }
            var session = new StringBuilder();
            session.Append("role=").Append(hosting ? "host" : "join").Append('\n');
            if (!hosting)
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
