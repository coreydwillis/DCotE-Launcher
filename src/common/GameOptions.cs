// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CoCHD
{
    /// <summary>Reads and updates the game's Configuration.Data options file.</summary>
    public sealed class GameOptions
    {
        const int RecordSize = 17;
        const int HeaderMagicOffset = 4;
        const uint HeaderMagic = 0x87654321u;

        public string Path { get; private set; }
        public byte[] Raw { get; private set; }
        readonly List<int> _records = new List<int>();

        public struct ActionDef
        {
            public readonly string Id;
            public readonly string Label;
            public readonly uint[] TextIds;
            public readonly GameKey Original;
            public readonly GameKey Modern;

            public ActionDef(string id, string label, uint[] textIds, GameKey original, GameKey modern)
            {
                Id = id;
                Label = label;
                TextIds = textIds;
                Original = original;
                Modern = modern;
            }
        }

        public static readonly ActionDef[] ActionDefs =
        {
            new ActionDef("fwd",    "Move forward",   new uint[] { 400 },      GameKey.Key(0x11), GameKey.Key(0x11)),
            new ActionDef("back",   "Move backward",  new uint[] { 401 },      GameKey.Key(0x2D), GameKey.Key(0x1F)),
            new ActionDef("left",   "Strafe left",    new uint[] { 402 },      GameKey.Key(0x1E), GameKey.Key(0x1E)),
            new ActionDef("right",  "Strafe right",   new uint[] { 403 },      GameKey.Key(0x20), GameKey.Key(0x20)),
            new ActionDef("crouch", "Crouch",         new uint[] { 410 },      GameKey.Key(0x2E), GameKey.Key(0x2E)),
            new ActionDef("jump",   "Jump",           new uint[] { 408 },      GameKey.Key(0x39), GameKey.Key(0x39)),
            new ActionDef("sneak",  "Sneak",          new uint[] { 526, 596 }, GameKey.Key(0x2A), GameKey.Key(0x2A)),
            new ActionDef("leanl",  "Lean left",      new uint[] { 416 },      GameKey.Key(0x10), GameKey.Key(0x10)),
            new ActionDef("leanr",  "Lean right",     new uint[] { 417 },      GameKey.Key(0x12), GameKey.Key(0x12)),
            new ActionDef("look",   "Look around",    new uint[] { 595 },      GameKey.Key(0x21), GameKey.Key(0x2F)),
            new ActionDef("action", "Action / Use",   new uint[] { 418 },      GameKey.Key(0x1F), GameKey.Key(0x21)),
            new ActionDef("inv",    "Inventory",      new uint[] { 586 },      GameKey.Key(0x17), GameKey.Key(0x0F)),
            new ActionDef("heal",   "Heal",           new uint[] { 585 },      GameKey.Key(0x23), GameKey.Key(0x23)),
            new ActionDef("skip",   "Skip / Journal", new uint[] { 566 },      GameKey.Key(0x0E), GameKey.Key(0x0E)),
            new ActionDef("aim",    "Aim",            new uint[] { 411, 412 }, GameKey.Button(GameKey.MouseRight), GameKey.Button(GameKey.MouseRight)),
            new ActionDef("fire",   "Fire / Attack",  new uint[] { 413, 510 }, GameKey.Button(GameKey.MouseLeft), GameKey.Button(GameKey.MouseLeft)),
            new ActionDef("reload", "Reload",         new uint[] { 424 },      GameKey.Key(0x13), GameKey.Key(0x13)),
            new ActionDef("weapon", "Holster / Next", new uint[] { 605 },      GameKey.Key(0x2C), GameKey.Key(0x2D)),
        };

        static readonly Dictionary<uint, string> SpecialKeyNames = new Dictionary<uint, string>
        {
            { 0x01, "Esc" }, { 0x0E, "Backspace" }, { 0x0F, "Tab" }, { 0x1C, "Enter" },
            { 0x1D, "Ctrl" }, { 0x2A, "Shift" }, { 0x36, "Right Shift" }, { 0x38, "Alt" },
            { 0x39, "Space" }, { 0x3A, "Caps Lock" }, { 0x45, "Num Lock" }, { 0x46, "Scroll Lock" },
            { 0x57, "F11" }, { 0x58, "F12" }, { 0x9C, "Num Enter" }, { 0x9D, "Right Ctrl" },
            { 0xB8, "Right Alt" }, { 0xC5, "Pause" }, { 0xC7, "Home" }, { 0xC8, "Up" },
            { 0xC9, "Page Up" }, { 0xCB, "Left" }, { 0xCD, "Right" }, { 0xCF, "End" },
            { 0xD0, "Down" }, { 0xD1, "Page Down" }, { 0xD2, "Insert" }, { 0xD3, "Delete" },
            { 0x37, "Num *" }, { 0x4A, "Num -" }, { 0x4E, "Num +" }, { 0x53, "Num ." },
            { 0xB5, "Num /" }, { 0x52, "Num 0" }, { 0x4F, "Num 1" }, { 0x50, "Num 2" },
            { 0x51, "Num 3" }, { 0x4B, "Num 4" }, { 0x4C, "Num 5" }, { 0x4D, "Num 6" },
            { 0x47, "Num 7" }, { 0x48, "Num 8" }, { 0x49, "Num 9" },
            { 0x56, "<" },
        };

        static readonly Dictionary<uint, char> TypingKeyChars = BuildTypingMap();

        static Dictionary<uint, char> BuildTypingMap()
        {
            var map = new Dictionary<uint, char>();
            string row1 = "1234567890-=";
            for (int i = 0; i < row1.Length; i++) map[(uint)(0x02 + i)] = row1[i];
            string row2 = "QWERTYUIOP[]";
            for (int i = 0; i < row2.Length; i++) map[(uint)(0x10 + i)] = row2[i];
            string row3 = "ASDFGHJKL;'`";
            for (int i = 0; i < row3.Length; i++) map[(uint)(0x1E + i)] = row3[i];
            string row4 = "\\ZXCVBNM,./";
            for (int i = 0; i < row4.Length; i++) map[(uint)(0x2B + i)] = row4[i];
            return map;
        }

        const int BlockStart = 0x24;
        const int BlockEnd = 0x59;
        const byte BlockMarker = 0x2A;
        const int InvertAt = 0x35;

        public bool IsValid { get { return _records.Count > 0; } }

        public bool HasSettingsBlock
        {
            get
            {
                return IsValid && Raw != null && Raw.Length > BlockEnd &&
                       Raw[BlockStart] == BlockMarker && Raw[BlockEnd] == BlockMarker;
            }
        }

        public bool InvertMouse
        {
            get { return HasSettingsBlock && BitConverter.ToInt32(Raw, InvertAt) == 1; }
            set
            {
                if (HasSettingsBlock)
                    BitConverter.GetBytes(value ? 1 : 0).CopyTo(Raw, InvertAt);
            }
        }

        public static string DefaultPath()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return System.IO.Path.Combine(docs, @"Bethesda\Call of Cthulhu\Options\Configuration.Data");
        }

        public static GameOptions Load(string path = null)
        {
            string target = string.IsNullOrEmpty(path) ? DefaultPath() : path;
            var opt = new GameOptions { Path = target, Raw = new byte[0] };
            try
            {
                if (File.Exists(target))
                {
                    opt.Raw = File.ReadAllBytes(target);
                    opt.IndexRecords();
                }
            }
            catch (Exception)
            {
            }
            return opt;
        }

        void IndexRecords()
        {
            _records.Clear();
            if (Raw == null || Raw.Length <= 0x59) return;
            if (BitConverter.ToUInt32(Raw, 0) != (uint)Raw.Length) return;
            if (BitConverter.ToUInt32(Raw, HeaderMagicOffset) != HeaderMagic) return;

            var known = new HashSet<uint>();
            foreach (var def in ActionDefs)
                foreach (var tid in def.TextIds)
                    known.Add(tid);

            for (int start = 8; start + RecordSize <= Raw.Length; start++)
            {
                if (!IsRecord(start)) continue;
                if (!known.Contains(BitConverter.ToUInt32(Raw, start + 13))) continue;
                var found = new List<int>();
                int at = start;
                while (IsRecord(at))
                {
                    found.Add(at);
                    at += RecordSize;
                }
                int matched = 0;
                foreach (int r in found)
                    if (known.Contains(BitConverter.ToUInt32(Raw, r + 13)))
                        matched++;
                if (matched >= ActionDefs.Length / 2)
                {
                    _records.AddRange(found);
                    return;
                }
            }
        }

        bool IsRecord(int at)
        {
            if (at < 8 || at + RecordSize > Raw.Length) return false;
            if (Raw[at + 4] > 2) return false;
            uint idx = BitConverter.ToUInt32(Raw, at);
            uint tid = BitConverter.ToUInt32(Raw, at + 13);
            return idx < 256 && tid >= 100 && tid < 2000;
        }

        GameKey ReadKeyForDef(ActionDef def)
        {
            uint primary = def.TextIds[0];
            foreach (int r in _records)
            {
                if (BitConverter.ToUInt32(Raw, r + 13) == primary)
                    return new GameKey(Raw[r + 4], BitConverter.ToUInt32(Raw, r + 5));
            }
            return GameKey.None;
        }

        void WriteKeyForDef(ActionDef def, GameKey key)
        {
            foreach (int r in _records)
            {
                uint tid = BitConverter.ToUInt32(Raw, r + 13);
                for (int i = 0; i < def.TextIds.Length; i++)
                {
                    if (def.TextIds[i] == tid)
                    {
                        Raw[r + 4] = key.Device;
                        BitConverter.GetBytes(key.Code).CopyTo(Raw, r + 5);
                        break;
                    }
                }
            }
        }

        public List<GameAction> ReadActions()
        {
            var list = new List<GameAction>();
            if (!IsValid) return list;
            for (int i = 0; i < ActionDefs.Length; i++)
            {
                var def = ActionDefs[i];
                list.Add(new GameAction
                {
                    Index = i,
                    TextId = def.TextIds[0],
                    Name = def.Label,
                    Binding = ReadKeyForDef(def),
                });
            }
            return list;
        }

        public void SetAction(GameAction action, GameKey newKey)
        {
            if (!IsValid || action == null || action.Index < 0 || action.Index >= ActionDefs.Length)
                return;
            var def = ActionDefs[action.Index];
            GameKey oldKey = ReadKeyForDef(def);
            if (!newKey.IsNone && !oldKey.IsNone && !newKey.Equals(oldKey))
            {
                for (int i = 0; i < ActionDefs.Length; i++)
                {
                    if (i == action.Index) continue;
                    if (ReadKeyForDef(ActionDefs[i]).Equals(newKey))
                        WriteKeyForDef(ActionDefs[i], oldKey);
                }
            }
            WriteKeyForDef(def, newKey);
            action.Binding = newKey;
        }

        public void ApplyLayout(bool modern)
        {
            if (!IsValid) return;
            foreach (var def in ActionDefs)
                WriteKeyForDef(def, modern ? def.Modern : def.Original);
        }

        public static string FormatKey(GameKey key)
        {
            if (key.IsNone) return "Unbound";
            if (key.Device == 0)
            {
                switch ((int)key.Code)
                {
                    case GameKey.WheelDown: return "Wheel Down";
                    case GameKey.WheelUp: return "Wheel Up";
                    case GameKey.MouseLeft: return "Mouse Left";
                    case GameKey.MouseRight: return "Mouse Right";
                    case GameKey.MouseMiddle: return "Mouse Middle";
                    case GameKey.Mouse4: return "Mouse 4";
                    default: return "Mouse " + key.Code;
                }
            }
            if (key.Code >= 0x3B && key.Code <= 0x44)
                return "F" + (key.Code - 0x3A);
            string name;
            if (SpecialKeyNames.TryGetValue(key.Code, out name))
                return name;
            char ch;
            if (TypingKeyChars.TryGetValue(key.Code, out ch))
                return ch.ToString();
            return string.Format("#{0:X2}", key.Code);
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(Path) || Raw == null || Raw.Length == 0) return;
            string dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path, Raw);
        }

        public string AsUtf8()
        {
            return Raw == null || Raw.Length == 0 ? "" : Encoding.UTF8.GetString(Raw);
        }
    }

    public struct GameKey : IEquatable<GameKey>
    {
        public const int WheelDown = 2;
        public const int WheelUp = 5;
        public const int MouseLeft = 6;
        public const int MouseRight = 7;
        public const int MouseMiddle = 8;
        public const int Mouse4 = 9;

        public readonly byte Device; // 0 = mouse, 1 = keyboard, 255 = none
        public readonly uint Code;

        public static readonly GameKey None = new GameKey(1, 0);

        public GameKey(byte device, uint code)
        {
            Device = device;
            Code = code;
        }

        public static GameKey Key(int dik) { return new GameKey(1, (uint)dik); }
        public static GameKey Button(int mouseButton) { return new GameKey(0, (uint)mouseButton); }

        public bool IsNone { get { return Device == 255 || (Device == 1 && Code == 0); } }
        public bool Equals(GameKey other) { return Device == other.Device && Code == other.Code; }
        public override bool Equals(object obj) { return obj is GameKey && Equals((GameKey)obj); }
        public override int GetHashCode() { return (Device << 16) ^ (int)Code; }
    }

    public sealed class GameAction
    {
        public int Index;
        public uint TextId;
        public string Name;
        public GameKey Binding;
    }
}
