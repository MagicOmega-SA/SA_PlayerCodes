using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace SA_PlayerCodes
{
    public sealed class HostedRoom
    {
        private static readonly Regex LogEntry = new Regex(
            @"^\d{2}\.\d{2}\.\s+\d{2}:\d{2}:\d{2}(?:\.\d+)?\s+(?<text>.*)$",
            RegexOptions.CultureInvariant);
        private static readonly Regex GameChannel = new Regex(@"^#cncnet-mo-game[0-9]+$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private readonly Dictionary<string, string> players =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<KeyValuePair<string, string>> joined = new List<KeyValuePair<string, string>>();
        private string localId;
        private string channel;
        public string Channel { get; private set; }
        public long Revision { get; private set; }

        public KeyValuePair<string, string>[] GetPlayers()
        {
            return Channel == null ? new KeyValuePair<string, string>[0]
                : players.OrderBy(player => player.Key, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public KeyValuePair<string, string>[] GetJoinedPlayers()
        {
            return joined.ToArray();
        }

        internal void BeginPoll()
        {
            joined.Clear();
        }

        internal void Reset()
        {
            localId = null;
            Leave();
        }

        private void Leave()
        {
            if (Channel != null)
                Revision++;
            Channel = null;
            channel = null;
            players.Clear();
        }

        internal void ReadLine(string line)
        {
            Match entry = LogEntry.Match(line);
            if (!entry.Success)
                return;
            string text = entry.Groups["text"].Value;
            if (text.StartsWith("SRM: QUIT", StringComparison.Ordinal) ||
                text.StartsWith("Attempting connection to ", StringComparison.Ordinal) ||
                text.StartsWith("Disconnected from CnCNet", StringComparison.Ordinal))
            {
                Reset();
                return;
            }

            if (text.StartsWith("SRM: MODE ", StringComparison.Ordinal))
            {
                string[] mode = text.Substring(10).Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
                if (channel != null && mode.Length == 3 && Same(mode[0], channel) &&
                    mode[1] == "+klnNs" && Channel == null)
                {
                    Channel = channel;
                    Revision++;
                }
                return;
            }

            if (!text.StartsWith("RMP: ", StringComparison.Ordinal))
                return;
            string[] message = text.Substring(5).Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
            if (message.Length < 2)
                return;
            string[] fields = message.Length == 3 ? message[2].Split(new[] { ',' }, 8) : new string[0];
            string first = fields.Length > 0 ? fields[0] : "";
            string command = message[1];
            if (command == "001")
            {
                Reset();
                localId = first;
                return;
            }
            if (localId == null)
                return;

            string id, code;
            bool hasUser = PlayerLogParser.TryReadPrefix(message[0], out id, out code);
            bool isLocal = hasUser && Same(id, localId);
            if (command == "JOIN" && isLocal && GameChannel.IsMatch(first))
            {
                if (!Same(first, channel))
                    Leave();
                channel = first;
                return;
            }
            if (command == "NICK" && isLocal && first.Length > 0)
            {
                localId = first;
                return;
            }
            if (channel == null)
                return;

            if (command == "KICK" && Same(first, channel) && fields.Length > 1)
                Remove(fields[1]);
            else if (hasUser && (command == "QUIT" || (command == "PART" && Same(first, channel))))
                Remove(id);
            else if (command == "JOIN" && hasUser && Same(first, channel))
            {
                if (Channel != null && !players.ContainsKey(id))
                    joined.Add(new KeyValuePair<string, string>(id, code));
                SetPlayer(id, code);
            }
            else if (command == "NICK" && hasUser && first.Length > 0 && players.ContainsKey(id))
            {
                string previous = players[id];
                players.Remove(id);
                SetPlayer(first, code ?? previous);
                Revision++;
            }
            else if (command == "352" && fields.Length >= 8 && players.ContainsKey(fields[5]) &&
                (Same(fields[1], channel) || fields[1] == "*"))
                UpdateCode(fields[5], fields[2]);
            else if (command == "311" && fields.Length >= 6 && players.ContainsKey(fields[1]))
                UpdateCode(fields[1], fields[2]);
        }

        private void UpdateCode(string id, string ident)
        {
            string code = PlayerLogParser.NormalizeCode(ident);
            if (code != null)
                SetPlayer(id, code);
        }

        private void SetPlayer(string id, string code)
        {
            string previous;
            if (players.TryGetValue(id, out previous) && (code == null || Same(code, previous)))
                return;
            players[id] = code;
            Revision++;
        }

        private void Remove(string id)
        {
            if (Same(id, localId))
                Leave();
            else if (players.Remove(id))
                Revision++;
        }

        private static bool Same(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }
    }
}
