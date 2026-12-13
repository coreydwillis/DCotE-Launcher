using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace CoCHD
{
    /// <summary>One input: keyboard (DirectInput key code) or mouse (0..9: axes, wheel, buttons).</summary>
    struct GameKey : IEquatable<GameKey>
    {
        public const byte Mouse = 0, Keyboard = 1;
        public byte Device;
        public int Code;

        public GameKey(byte device, int code) { Device = device; Code = code; }
        public static GameKey Key(int dik) { return new GameKey(Keyboard, dik); }
        public static GameKey Button(int code) { return new GameKey(Mouse, code); }
        /// <summary>No key: keyboard code 0, which DirectInput never reports as pressed.</summary>
        public static readonly GameKey None = new GameKey(Keyboard, 0);
        public bool IsNone { get { return Device == Keyboard && Code == 0; } }

        public bool Equals(GameKey o) { return Device == o.Device && Code == o.Code; }
        public override bool Equals(object o) { return o is GameKey && Equals((GameKey)o); }
        public override int GetHashCode() { return Device << 16 | Code; }

        // mouse codes as the game's DirectInput mouse reports them
        public const int WheelDown = 2, WheelUp = 5, MouseLeft = 6, MouseRight = 7, MouseMiddle = 8, Mouse4 = 9;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetKeyNameText(int lParam, StringBuilder name, int size);

        /// <summary>Name in the current Windows keyboard layout (the game shows DIK_Z as "y" on a German one, too).</summary>
        public override string ToString()
        {
            if (Device == Mouse)
            {
                switch (Code)
                {
                    case MouseLeft: return T.Get("key_mouse_l");
                    case MouseRight: return T.Get("key_mouse_r");
                    case MouseMiddle: return T.Get("key_mouse_m");
                    case Mouse4: return T.Get("key_mouse_4");
                    case WheelUp: return T.Get("key_wheel_up");
                    case WheelDown: return T.Get("key_wheel_down");
                    default: return T.Get("key_mouse_axis", Code);
                }
            }
            if (IsNone) return T.Get("key_none");
            // Windows abbreviates these in German ("Rück", "Leer")
            if (Code == 0x0E) return T.Get("key_backspace");
            if (Code == 0x39) return T.Get("key_space");
            var sb = new StringBuilder(64);
            int lp = (Code & 0x7F) << 16 | ((Code & 0x80) != 0 ? 1 << 24 : 0);
            return GetKeyNameText(lp, sb, sb.Capacity) > 0 ? sb.ToString() : "#" + Code.ToString("X2");
        }
    }

    /// <summary>A line of the game's key configuration menu; some actions have two entries (press / hold).</summary>
    class GameAction
    {
        public readonly string Id;
        public readonly int[] TextIds;

        public GameAction(string id, params int[] textIds) { Id = id; TextIds = textIds; }
        public string Name { get { return T.Get("act_" + Id); } }
    }

    /// <summary>
    /// Documents\Bethesda\Call of Cthulhu\Options\Configuration.Data - the game's options. Plain binary:
    /// header, the settings block (mouse slider at 0x31, invert mouse at 0x35, subtitles at 0x45, u32 each), then
    /// (position varies) one 17-byte record per binding: u32 index, u8 device (0 mouse, 1 keyboard), u32 code, u32 trigger
    /// flags, u32 text id of the action. Only device, code, invert mouse and
    /// subtitles are ever changed here.
    /// </summary>
    class GameOptions
    {
        const int Magic = unchecked((int)0x87654321);
        const int InvertAt = 0x35, SubtitlesAt = 0x45, RecordSize = 17;
        // the game writes this byte before and after the settings block and checks it when loading
        const int BlockStart = 0x24, BlockEnd = 0x59;
        const byte Marker = 0x2A;

        // the 18 lines of the in-game key configuration menu; act_ in Text.cs has the names; the German and English ones are the game's own
        public static readonly GameAction[] Actions =
        {
            new GameAction("fwd", 400),
            new GameAction("back", 401),
            new GameAction("left", 402),
            new GameAction("right", 403),
            new GameAction("crouch", 410),
            new GameAction("jump", 408),
            new GameAction("sneak", 526, 596),
            new GameAction("leanl", 416),
            new GameAction("leanr", 417),
            new GameAction("look", 595),
            new GameAction("action", 418),
            new GameAction("inv", 586),
            new GameAction("heal", 585),
            new GameAction("skip", 566),
            new GameAction("aim", 411, 412),
            new GameAction("fire", 413, 510),
            new GameAction("reload", 424),
            new GameAction("weapon", 605),
        };

        public static GameAction Action(string id) { return Actions.First(a => a.Id == id); }

        public static Dictionary<string, GameKey> OriginalLayout()
        {
            return new Dictionary<string, GameKey>
            {
                { "fwd", GameKey.Key(0x11) }, { "back", GameKey.Key(0x2D) }, { "left", GameKey.Key(0x1E) }, { "right", GameKey.Key(0x20) },
                { "crouch", GameKey.Key(0x2E) }, { "jump", GameKey.Key(0x39) }, { "sneak", GameKey.Key(0x2A) },
                { "leanl", GameKey.Key(0x10) }, { "leanr", GameKey.Key(0x12) }, { "look", GameKey.Key(0x21) },
                { "action", GameKey.Key(0x1F) }, { "inv", GameKey.Key(0x17) }, { "heal", GameKey.Key(0x23) }, { "skip", GameKey.Key(0x0E) },
                { "aim", GameKey.Button(GameKey.MouseRight) }, { "fire", GameKey.Button(GameKey.MouseLeft) },
                { "reload", GameKey.Key(0x13) }, { "weapon", GameKey.Key(0x2C) },
            };
        }

        /// <summary>The default, today's shooter layout: WASD, F acts, Tab opens the inventory, X holsters, V looks around.
        /// src/asi/key_bindings.h (modern_keys) gives new players the same keys from the first start.</summary>
        public static Dictionary<string, GameKey> ModernLayout()
        {
            var m = OriginalLayout();
            m["back"] = GameKey.Key(0x1F);   // S
            m["action"] = GameKey.Key(0x21); // F
            m["look"] = GameKey.Key(0x2F);   // V
            m["inv"] = GameKey.Key(0x0F);    // Tab
            m["weapon"] = GameKey.Key(0x2D); // X
            return m;
        }

        public static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Bethesda\Call of Cthulhu\Options\Configuration.Data"); }
        }

        byte[] data;
        byte[] read;    // the file as it was read: only what differs from it is written. Null: everything is
        public bool Loaded { get { return data != null; } }

        public static GameOptions Load()
        {
            try { return Parse(File.ReadAllBytes(FilePath)); }
            catch (Exception) { return new GameOptions(); }
        }

        public static GameOptions Parse(byte[] b)
        {
            var o = new GameOptions();
            try
            {
                if (b.Length > 8 && BitConverter.ToInt32(b, 0) == b.Length && BitConverter.ToInt32(b, 4) == Magic)
                {
                    o.data = b;
                    o.records = FindRecords(b);
                    if (o.records.Count == 0)
                        o.data = null;
                    else
                        o.read = (byte[])b.Clone();
                }
            }
            catch (Exception)
            {
            }
            return o;
        }

        public bool InvertMouse
        {
            get { return data != null && BitConverter.ToInt32(data, InvertAt) == 1; }
            set { if (data != null) BitConverter.GetBytes(value ? 1 : 0).CopyTo(data, InvertAt); }
        }

        /// <summary>The game's own subtitle option; null when the file is missing or its settings block isn't where expected.</summary>
        public bool? Subtitles
        {
            get { return HasSettingsBlock ? BitConverter.ToInt32(data, SubtitlesAt) == 1 : (bool?)null; }
            set { if (HasSettingsBlock && value.HasValue) BitConverter.GetBytes(value.Value ? 1 : 0).CopyTo(data, SubtitlesAt); }
        }

        bool HasSettingsBlock
        {
            get { return data != null && data.Length > BlockEnd && data[BlockStart] == Marker && data[BlockEnd] == Marker; }
        }

        List<int> records = new List<int>();

        IEnumerable<int> Records() { return records; }

        /// <summary>A record: index (int), device (byte), key code (int), 4 bytes, text id (int).</summary>
        static bool IsRecord(byte[] b, int at)
        {
            if (at < 8 || at + RecordSize > b.Length || b[at + 4] > 2)
                return false;
            int id = BitConverter.ToInt32(b, at + 13), index = BitConverter.ToInt32(b, at);
            return id >= 100 && id < 2000 && index >= 0 && index < 256;
        }

        /// <summary>The key table: where it starts depends on the game version and on what else is saved before it,
        /// so it's found by the text ids of the actions instead of a fixed offset.</summary>
        static List<int> FindRecords(byte[] b)
        {
            var known = new HashSet<int>(Actions.SelectMany(a => a.TextIds));
            for (int start = 8; start + RecordSize <= b.Length; start++)
            {
                if (!known.Contains(BitConverter.ToInt32(b, start + 13)) || !IsRecord(b, start))
                    continue;
                var list = new List<int>();
                for (int at = start; IsRecord(b, at); at += RecordSize)
                    list.Add(at);
                if (list.Count(at => known.Contains(BitConverter.ToInt32(b, at + 13))) >= Actions.Length / 2)
                    return list;
            }
            return new List<int>();
        }

        /// <summary>The key of an action, or null if the file has no entry for it.</summary>
        public GameKey? Get(GameAction a)
        {
            if (data == null)
                return null;
            foreach (var at in Records())
                if (BitConverter.ToInt32(data, at + 13) == a.TextIds[0])
                    return new GameKey(data[at + 4], BitConverter.ToInt32(data, at + 5));
            return null;
        }

        public void Set(GameAction a, GameKey k)
        {
            if (data == null)
                return;
            foreach (var at in Records())
            {
                if (!a.TextIds.Contains(BitConverter.ToInt32(data, at + 13)))
                    continue;
                data[at + 4] = k.Device;
                BitConverter.GetBytes(k.Code).CopyTo(data, at + 5);
            }
        }

        /// <summary>Assign a key; an action that had it gets this action's old key (swap).</summary>
        public void Assign(GameAction a, GameKey k)
        {
            var old = Get(a);
            if (k.IsNone)
            {
                Set(a, k);
                return;
            }
            foreach (var other in Actions)
            {
                if (other == a)
                    continue;
                var ok = Get(other);
                if (ok.HasValue && ok.Value.Equals(k) && old.HasValue)
                    Set(other, old.Value);
            }
            Set(a, k);
        }

        public void Apply(Dictionary<string, GameKey> layout)
        {
            foreach (var a in Actions)
            {
                GameKey k;
                if (layout.TryGetValue(a.Id, out k))
                    Set(a, k);
            }
        }

        public string State() { return data == null ? "" : Convert.ToBase64String(data); }

        /// <summary>Save writes every value of the launcher, also unchanged ones (Reset all settings).</summary>
        public void WriteAll() { read = null; }

        /// <summary>The changes since the file was read, applied to what it has now. The game can have saved its own
        /// options in the meantime, and those stay.</summary>
        public GameOptions MergeInto(byte[] current)
        {
            var now = Parse((byte[])current.Clone());
            if (data == null || !now.Loaded)
                return this;
            var old = read != null ? Parse((byte[])read.Clone()) : null;
            if (old == null || old.InvertMouse != InvertMouse)
                now.InvertMouse = InvertMouse;
            if (old == null || old.Subtitles != Subtitles)
                now.Subtitles = Subtitles;
            foreach (var a in Actions)
            {
                var k = Get(a);
                if (k.HasValue && (old == null || !k.Equals(old.Get(a))))
                    now.Set(a, k.Value);
            }
            return now;
        }

        public void Save()
        {
            if (data == null)
                return;
            byte[] current = null;
            try { current = File.ReadAllBytes(FilePath); }
            catch (Exception) { }
            if (current != null)
            {
                var merged = MergeInto(current);
                data = merged.data;
                records = merged.records;
            }
            if (current == null || !current.SequenceEqual(data))
                FileUtil.WriteAtomic(FilePath, data);
            read = (byte[])data.Clone();
        }
    }
}
