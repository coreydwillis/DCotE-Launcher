using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace CoCHD
{
    // The Multiplayer (Preview) page: Host or Join start the game the way Play does, with the player's settings, fixes
    // and mods. The same page, with the same fields, is in the macOS and Linux launchers.
    // The launcher writes Engine\multiplayer-session.txt first; the game hook reads and deletes it, goes straight to
    // the level and writes Engine\multiplayer-status.txt. See docs/multiplayer.md.
    partial class LauncherForm
    {
        const int MultiplayerPort = 39741;
        TextField tbMpName, tbMpAddress;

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
            Note(p, ref y, "Up to 4 players, on a local network or over the internet. Everyone starts in 01 House and sees the others walk around. The story, enemies and doors are not shared yet. After Host or Join, the game shows its main menu for a moment and then goes into 01 House by itself: don't choose anything there.");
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
                return "Last start failed: " + (status.TryGetValue("reason", out reason) ? reason : "no reason given") + ".";
            return null;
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
            var session = new StringBuilder();
            try
            {
                File.WriteAllText(MultiplayerPrefs, "name=" + name + "\r\naddress=" + address + "\r\n", new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            session.Append("role=").Append(hosting ? "host" : "join").Append('\n');
            if (!hosting)
                session.Append("address=").Append(address).Append('\n');
            session.Append("port=").Append(MultiplayerPort).Append('\n');
            session.Append("name=").Append(name).Append('\n');
            session.Append("level=01_HOUSE\n");
            session.Append("created=").Append((long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds).Append('\n');
            Play(session.ToString(), false);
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
