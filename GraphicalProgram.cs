using System;
using System.IO;
using System.Windows.Forms;

namespace SA_PlayerCodes
{
    internal static class GraphicalProgram
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if (args.Length > 2 || (args.Length > 0 && args[0].StartsWith("--", StringComparison.Ordinal)))
                    throw new ArgumentException("用法：SA_PlayerCodes.GUI.exe [client.log] [output.tsv]");

                string input, output;
                Program.ResolvePaths(args, 0, out input, out output);
                string listsPath = output + ".lists.tsv";
                if (string.Equals(input, listsPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(input, listsPath + ".tmp", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("监测日志和名单文件必须使用不同路径。");

                using (var monitor = new PlayerCodeMonitor(input, output))
                using (var window = new MonitorWindow(monitor, new PlayerLists(listsPath), input))
                    Application.Run(window);
            }
            catch (IOException error) { ShowError(error); }
            catch (UnauthorizedAccessException error) { ShowError(error); }
            catch (ArgumentException error) { ShowError(error); }
        }

        private static void ShowError(Exception error)
        {
            MessageBox.Show(error.Message, "无法启动 SA_PlayerCodes", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
