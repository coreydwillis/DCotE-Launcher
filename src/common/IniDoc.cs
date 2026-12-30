// MIT License - Copyright (c) 2026 Corey Willis
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CoCHD
{
    /// <summary>Minimal INI file editor that preserves comments, blank lines, and section order.</summary>
    public sealed class IniDoc
    {
        readonly List<string> _lines = new List<string>();
        readonly string _newline;
        readonly string _path;

        public IniDoc(string path, IEnumerable<string> lines, string newline)
        {
            _path = path;
            _newline = string.IsNullOrEmpty(newline) ? "\r\n" : newline;
            if (lines != null) _lines.AddRange(lines);
        }

        public static IniDoc Load(string path)
        {
            return Load(path, Encoding.UTF8);
        }

        public static IniDoc Load(string path, Encoding encoding)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return new IniDoc(path, null, "\r\n");
            string text = File.ReadAllText(path, encoding ?? Encoding.UTF8);
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            var lines = text.Replace("\r\n", "\n").Split('\n');
            return new IniDoc(path, lines, nl);
        }

        int FindLine(string section, string key, out int sectionEnd)
        {
            bool inSection = string.IsNullOrEmpty(section);
            sectionEnd = _lines.Count;
            for (int i = 0; i < _lines.Count; i++)
            {
                string trimmed = _lines[i].Trim();
                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    if (inSection && !string.IsNullOrEmpty(section))
                    {
                        sectionEnd = i;
                        return -1;
                    }
                    string name = trimmed.Substring(1, trimmed.Length - 2).Trim();
                    inSection = string.Equals(name, section, StringComparison.OrdinalIgnoreCase);
                    continue;
                }
                if (!inSection || trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#')
                    continue;
                int eq = _lines[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = _lines[i].Substring(0, eq).Trim();
                if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public string Get(string section, string key, string fallback = "")
        {
            int end;
            int idx = FindLine(section, key, out end);
            if (idx < 0) return fallback;
            int eq = _lines[idx].IndexOf('=');
            return eq >= 0 ? _lines[idx].Substring(eq + 1).Trim() : fallback;
        }

        public void Set(string section, string key, string value)
        {
            int end;
            int idx = FindLine(section, key, out end);
            string entry = key + "=" + (value ?? "");
            if (idx >= 0)
            {
                _lines[idx] = entry;
                return;
            }
            if (end == _lines.Count && !string.IsNullOrEmpty(section))
            {
                bool hasSection = false;
                foreach (var l in _lines)
                {
                    string t = l.Trim();
                    if (t.StartsWith("[") && t.EndsWith("]") &&
                        string.Equals(t.Substring(1, t.Length - 2).Trim(), section, StringComparison.OrdinalIgnoreCase))
                    {
                        hasSection = true;
                        break;
                    }
                }
                if (!hasSection)
                {
                    if (_lines.Count > 0 && _lines[_lines.Count - 1].Length > 0) _lines.Add("");
                    _lines.Add("[" + section + "]");
                    end = _lines.Count;
                }
            }
            while (end > 0 && string.IsNullOrWhiteSpace(_lines[end - 1])) end--;
            _lines.Insert(end, entry);
        }

        public void Save(string path = null)
        {
            string target = string.IsNullOrEmpty(path) ? _path : path;
            if (string.IsNullOrEmpty(target)) return;
            string dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(target, string.Join(_newline, _lines) + _newline, new UTF8Encoding(false));
        }
    }
}
