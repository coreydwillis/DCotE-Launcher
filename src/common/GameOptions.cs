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
}
