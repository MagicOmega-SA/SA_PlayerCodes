using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SA_PlayerCodes
{
    public enum PlayerList { None, Allow, Block }
    public enum MatchBy { PlayerId, MachineCode }

    public sealed class PlayerLists
    {
        private const string LegacyHeader = "List\tMatchBy\tValue";
        private const string Header = LegacyHeader + "\tNote";
        private readonly string path;
        private readonly Dictionary<string, Entry> entries =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        private sealed class Entry
        {
            internal readonly PlayerList List;
            internal readonly string Note;

            internal Entry(PlayerList list, string note)
            {
                List = list;
                Note = note;
            }
        }

        public PlayerLists(string path)
        {
            this.path = path;
            if (!File.Exists(path))
                return;
            using (var reader = new StreamReader(path))
            {
                string header = reader.ReadLine();
                if (header != Header && header != LegacyHeader)
                    throw new InvalidDataException("无法识别名单文件：" + path);
                int columnCount = header == Header ? 4 : 3;
                string row;
                while ((row = reader.ReadLine()) != null)
                {
                    string[] fields = row.Split('\t');
                    PlayerList list;
                    MatchBy match;
                    if (fields.Length != columnCount ||
                        !Enum.TryParse(fields[0], out list) || (list != PlayerList.Allow && list != PlayerList.Block) ||
                        list.ToString() != fields[0] ||
                        !Enum.TryParse(fields[1], out match) || !Enum.IsDefined(typeof(MatchBy), match) ||
                        match.ToString() != fields[1] ||
                        string.IsNullOrWhiteSpace(fields[2]))
                        throw new InvalidDataException("名单文件有无效条目：" + path);
                    string key = Key(match, fields[2]);
                    if (entries.ContainsKey(key))
                        throw new InvalidDataException("名单文件有重复条目：" + path);
                    entries.Add(key, new Entry(list, columnCount == 4 ? fields[3] : ""));
                }
            }
        }

        public PlayerList GetStatus(string playerId, string machineCode)
        {
            PlayerList idStatus = GetEntry(MatchBy.PlayerId, playerId);
            PlayerList codeStatus = GetEntry(MatchBy.MachineCode, machineCode);
            return (PlayerList)Math.Max((int)idStatus, (int)codeStatus);
        }

        public PlayerList GetEntry(MatchBy match, string value)
        {
            return FindEntry(match, value)?.List ?? PlayerList.None;
        }

        public string GetNote(MatchBy match, string value)
        {
            return FindEntry(match, value)?.Note ?? "";
        }

        private Entry FindEntry(MatchBy match, string value)
        {
            Entry entry;
            entries.TryGetValue(Key(match, value), out entry);
            return entry;
        }

        public static string NormalizeEntry(MatchBy match, string value)
        {
            string trimmed = value?.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return null;
            if (match == MatchBy.MachineCode)
                return PlayerLogParser.NormalizeCode(trimmed);
            return match == MatchBy.PlayerId && PlayerLogParser.IsPlayerId(trimmed) ? trimmed : null;
        }

        public KeyValuePair<MatchBy, string>[] GetEntries(PlayerList list)
        {
            return entries.Where(entry => entry.Value.List == list)
                .OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                .Select(entry =>
                {
                    int tab = entry.Key.IndexOf('\t');
                    return new KeyValuePair<MatchBy, string>(
                        (MatchBy)Enum.Parse(typeof(MatchBy), entry.Key.Substring(0, tab)),
                        entry.Key.Substring(tab + 1));
                }).ToArray();
        }

        public void Set(MatchBy match, string value, PlayerList list)
        {
            if (!Enum.IsDefined(typeof(MatchBy), match) || !Enum.IsDefined(typeof(PlayerList), list) ||
                string.IsNullOrWhiteSpace(value) || value.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0)
                throw new ArgumentException("无效的名单条目。");

            Entry previous = FindEntry(match, value);
            if ((previous?.List ?? PlayerList.None) == list)
                return;
            Entry next = list == PlayerList.None ? null : new Entry(list, previous?.Note ?? "");
            SaveEntry(Key(match, value), previous, next);
        }

        public void SetNote(MatchBy match, string value, string note)
        {
            string text = (note ?? "").Trim();
            if (text.IndexOfAny(new[] { '\t', '\r', '\n' }) >= 0)
                throw new ArgumentException("备注请输入单行文字。");
            Entry previous = FindEntry(match, value);
            if (previous == null)
                throw new ArgumentException("这条记录已不在名单中。");
            if (previous.Note != text)
                SaveEntry(Key(match, value), previous, new Entry(previous.List, text));
        }

        private void SaveEntry(string key, Entry previous, Entry next)
        {
            SetEntry(key, next);
            try
            {
                PlayerCodeMonitor.SaveTable(path, Header,
                    entries.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(entry => entry.Value.List + "\t" + entry.Key + "\t" + entry.Value.Note));
            }
            catch
            {
                SetEntry(key, previous);
                throw;
            }
        }

        private void SetEntry(string key, Entry entry)
        {
            if (entry == null)
                entries.Remove(key);
            else
                entries[key] = entry;
        }

        private static string Key(MatchBy match, string value)
        {
            return match + "\t" + value;
        }
    }
}
