using System;
using System.Text.RegularExpressions;

namespace SA_PlayerCodes
{
    internal static class PlayerLogParser
    {
        private static readonly Regex Incoming = new Regex(
            @"^\d{2}\.\d{2}\.\s+\d{2}:\d{2}:\d{2}(?:\.\d+)?\s+RMP:\s+(?<prefix>\S+)\s+(?<command>[A-Z]+|[0-9]{3})(?:\s+(?<args>.*))?$",
            RegexOptions.CultureInvariant);
        private static readonly Regex MachineCode = new Regex(
            @"^~?(?<code>(?:MO|CnCNet)\.[0-9a-f]{6})$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex PlayerId = new Regex(@"^[^\s\p{C}!,@:]+$", RegexOptions.CultureInvariant);

        internal static void Parse(string line, Action<string, string> record)
        {
            Match entry = Incoming.Match(line);
            if (!entry.Success)
                return;

            string command = entry.Groups["command"].Value;
            string prefix = entry.Groups["prefix"].Value;
            string args = entry.Groups["args"].Value;
            if (command == "352" || command == "311")
            {
                string[] fields = args.Split(new[] { ',' }, 8);
                int playerIndex = command == "352" ? 5 : 1;
                int minimumFields = command == "352" ? 8 : 6;
                if (fields.Length >= minimumFields)
                    Record(fields[playerIndex], fields[2], record);
                return;
            }

            string player, code;
            if (!TryReadPrefix(prefix, out player, out code) || code == null)
                return;

            record(player, code);
            if (command == "NICK")
                Record(args.Split(',')[0], code, record);
        }

        internal static bool TryReadPrefix(string prefix, out string player, out string code)
        {
            player = null;
            code = null;
            int bang = prefix.IndexOf('!');
            int at = prefix.IndexOf('@', bang + 1);
            if (bang <= 0 || at <= bang + 1 || at == prefix.Length - 1)
                return false;
            player = prefix.Substring(0, bang).TrimStart(':');
            code = NormalizeCode(prefix.Substring(bang + 1, at - bang - 1));
            return IsPlayerId(player);
        }

        internal static bool IsPlayerId(string value)
        {
            return PlayerId.IsMatch(value);
        }

        internal static string NormalizeCode(string ident)
        {
            Match match = MachineCode.Match(ident);
            return match.Success ? match.Groups["code"].Value.ToUpperInvariant() : null;
        }

        private static void Record(string player, string ident, Action<string, string> record)
        {
            string code = NormalizeCode(ident);
            if (code != null && IsPlayerId(player))
                record(player, code);
        }
    }
}
