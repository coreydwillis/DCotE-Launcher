// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.IO;
using System.Text;

namespace CoCHD
{
    /// <summary>Reads and updates the game's Configuration.Data options file.</summary>
    public sealed class GameOptions
    {
        public string Path { get; private set; }
        public byte[] Raw { get; private set; }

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
                if (File.Exists(target)) opt.Raw = File.ReadAllBytes(target);
            }
            catch (Exception)
            {
            }
            return opt;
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
