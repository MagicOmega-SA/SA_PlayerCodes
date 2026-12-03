using System;
using System.IO;
using System.Threading;

namespace SA_PlayerCodes
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                bool once = args.Length > 0 && args[0] == "--once";
                int firstPath = once ? 1 : 0;
                if (args.Length - firstPath > 2 || (args.Length > firstPath && args[firstPath].StartsWith("--", StringComparison.Ordinal)))
                {
                    Console.Error.WriteLine("Usage: SA_PlayerCodes.exe [--once] [client.log] [output.tsv]");
                    return 2;
                }

                string input, output;
                ResolvePaths(args, firstPath, out input, out output);
                using (var stop = new ManualResetEvent(false))
                using (var monitor = new PlayerCodeMonitor(input, output))
                {
                    if (once)
                    {
                        monitor.Poll(requireLog: true);
                        return 0;
                    }

                    Console.WriteLine("Monitoring " + input);
                    Console.WriteLine("Records: " + output);
                    Console.WriteLine("Press Ctrl+C to stop.");
                    ConsoleCancelEventHandler onCancel = (sender, eventArgs) =>
                    {
                        eventArgs.Cancel = true;
                        stop.Set();
                    };
                    Console.CancelKeyPress += onCancel;
                    try
                    {
                        do
                        {
                            try
                            {
                                int added = monitor.Poll();
#if SA_LOG
                                if (added > 0)
                                    Console.WriteLine("New ID / machine code pairs: " + added);
#endif
                            }
                            catch (IOException error) { Console.Error.WriteLine(error.Message); }
                            catch (UnauthorizedAccessException error) { Console.Error.WriteLine(error.Message); }
                        } while (!stop.WaitOne(1000));
                    }
                    finally
                    {
                        Console.CancelKeyPress -= onCancel;
                    }
                }
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error.Message);
                return 1;
            }
        }

        internal static void ResolvePaths(string[] args, int firstPath, out string input, out string output)
        {
            input = args.Length > firstPath ? Path.GetFullPath(args[firstPath]) : DefaultLog();
            output = args.Length > firstPath + 1 ? Path.GetFullPath(args[firstPath + 1])
                : Path.Combine(Path.GetDirectoryName(input), "SA_PlayerCodes.tsv");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
        }

        private static string DefaultLog()
        {
            string directory = AppDomain.CurrentDomain.BaseDirectory;
            string adjacent = Path.Combine(directory, "Client", "client.log");
            if (Directory.Exists(Path.GetDirectoryName(adjacent)))
                return adjacent;

            string workspace = Path.GetFullPath(Path.Combine(directory, "..", "..", "Mental Omega", "Client", "client.log"));
            return Directory.Exists(Path.GetDirectoryName(workspace)) ? workspace : adjacent;
        }
    }
}
