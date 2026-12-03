using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace SA_PlayerCodes
{
    public sealed class PlayerCodeMonitor : IDisposable
    {
        private const int BufferSize = 64 * 1024;
        private const string Header = "PlayerID\tMachineCode";
        private const string LegacyHeader = Header + "\tFirstLoggedAt";
        private readonly string logPath;
        private readonly string outputPath;
        private readonly FileStream outputLock;
        private readonly HashSet<string> records = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly byte[] buffer = new byte[BufferSize];
        private readonly byte[] line = new byte[BufferSize];
        private long position;
        private byte[] checkpoint = new byte[0];
        private int lineLength;
        private bool oversizedLine;

        public PlayerCodeMonitor(string logPath, string outputPath)
        {
            this.logPath = Path.GetFullPath(logPath);
            this.outputPath = Path.GetFullPath(outputPath);
            if (string.Equals(this.logPath, this.outputPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(this.logPath, this.outputPath + ".lock", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(this.logPath, this.outputPath + ".tmp", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The input and output files must be different.");

            outputLock = new FileStream(this.outputPath + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
            try
            {
                if (LoadRecords())
                    SaveRecords();
            }
            catch
            {
                outputLock.Dispose();
                throw;
            }
        }

        public int Poll(bool requireLog = false)
        {
            return Poll(null, requireLog);
        }

        public int Poll(HostedRoom room, bool requireLog = false)
        {
            room?.BeginPoll();
            var added = new List<string>();
            try
            {
                using (FileStream source = OpenLog(requireLog, room))
                {
                    if (source == null)
                        return 0;

                    long end = source.Length;
                    if (end < position || !MatchesCheckpoint(source))
                        Reset(room);

                    source.Position = position;
                    while (source.Position < end)
                    {
                        int count = source.Read(buffer, 0, (int)Math.Min(buffer.Length, end - source.Position));
                        if (count == 0)
                            break;
                        Consume(count, added, room);
                    }

                    byte[] nextCheckpoint = ReadCheckpoint(source, source.Position);
                    if (added.Count > 0 || !File.Exists(outputPath))
                        SaveRecords();

                    position = source.Position;
                    checkpoint = nextCheckpoint;
                }
                return added.Count;
            }
            catch
            {
                foreach (string key in added)
                    records.Remove(key);
                Reset(room);
                throw;
            }
        }

        public KeyValuePair<string, string>[] GetRecords()
        {
            return records.OrderBy(key => key, StringComparer.OrdinalIgnoreCase).Select(key =>
            {
                int tab = key.IndexOf('\t');
                return new KeyValuePair<string, string>(key.Substring(0, tab), key.Substring(tab + 1));
            }).ToArray();
        }

        private FileStream OpenLog(bool requireLog, HostedRoom room)
        {
            try
            {
                return new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (FileNotFoundException) when (!requireLog) { Reset(room); return null; }
            catch (DirectoryNotFoundException) when (!requireLog) { Reset(room); return null; }
        }

        private void Consume(int count, List<string> added, HostedRoom room)
        {
            for (int index = 0; index < count; index++)
            {
                byte next = buffer[index];
                if (next == '\n')
                {
                    if (!oversizedLine && lineLength > 0)
                    {
                        string entry = Encoding.UTF8.GetString(line, 0, lineLength).TrimStart('\uFEFF').TrimEnd('\r');
                        room?.ReadLine(entry);
                        PlayerLogParser.Parse(entry, (player, code) =>
                        {
                            string key = player + "\t" + code;
                            if (records.Add(key))
                                added.Add(key);
                        });
                    }
                    lineLength = 0;
                    oversizedLine = false;
                }
                else if (lineLength < line.Length)
                    line[lineLength++] = next;
                else
                    oversizedLine = true;
            }
        }

        private bool LoadRecords()
        {
            if (!File.Exists(outputPath))
                return false;
            using (var reader = new StreamReader(outputPath, Encoding.UTF8))
            {
                string header = reader.ReadLine();
                bool legacy = header == LegacyHeader;
                if (header != Header && !legacy)
                    throw new InvalidDataException("Unrecognized player records file: " + outputPath);
                int columnCount = legacy ? 3 : 2;
                string row;
                while ((row = reader.ReadLine()) != null)
                {
                    string[] fields = row.Split('\t');
                    if (fields.Length != columnCount || string.IsNullOrWhiteSpace(fields[0]) ||
                        string.IsNullOrWhiteSpace(fields[1]))
                        throw new InvalidDataException("Invalid player record in: " + outputPath);
                    records.Add(fields[0] + "\t" + fields[1]);
                }
                return legacy;
            }
        }

        private void SaveRecords()
        {
            SaveTable(outputPath, Header, records.OrderBy(key => key, StringComparer.OrdinalIgnoreCase));
        }

        internal static void SaveTable(string path, string header, IEnumerable<string> rows)
        {
            string temporary = path + ".tmp";
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(true)))
            {
                writer.WriteLine(header);
                foreach (string row in rows)
                    writer.WriteLine(row);
                writer.Flush();
                stream.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }

        private bool MatchesCheckpoint(FileStream source)
        {
            return checkpoint.SequenceEqual(ReadCheckpoint(source, position));
        }

        private static byte[] ReadCheckpoint(FileStream source, long end)
        {
            int count = (int)Math.Min(end, 64);
            long savedPosition = source.Position;
            var bytes = new byte[count];
            source.Position = end - count;
            int read = 0;
            while (read < count)
            {
                int next = source.Read(bytes, read, count - read);
                if (next == 0)
                    throw new IOException("The client log changed while it was being read.");
                read += next;
            }
            source.Position = savedPosition;
            return bytes;
        }

        private void Reset(HostedRoom room)
        {
            room?.Reset();
            position = 0;
            checkpoint = new byte[0];
            lineLength = 0;
            oversizedLine = false;
        }

        public void Dispose()
        {
            outputLock.Dispose();
        }
    }
}
