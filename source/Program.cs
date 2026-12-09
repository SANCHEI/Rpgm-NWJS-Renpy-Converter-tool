using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RpgmvpConverterWinForms
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int processId);

        [STAThread]
        private static int Main(string[] args)
        {
            if (CliRunner.IsCliInvocation(args))
                return RunCli(args);

            try { SetProcessDPIAware(); }
            catch { }
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, System.Threading.ThreadExceptionEventArgs e)
            {
                ApplicationErrorLog.Write(e.Exception);
                MessageBox.Show(
                    "Game Asset Tool hit an unexpected error.\n\nA diagnostic log was written to:\n"
                    + ApplicationErrorLog.LogPath,
                    "Game Asset Tool",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                ApplicationErrorLog.Write(e.ExceptionObject as Exception);
            };
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string startupPath = args != null && args.Length > 0 ? args[0] : null;
                Application.Run(new RpgmvpConverterForm(startupPath));
            }
            catch (Exception ex)
            {
                ApplicationErrorLog.Write(ex);
                MessageBox.Show(
                    "Game Asset Tool could not continue.\n\nA diagnostic log was written to:\n"
                    + ApplicationErrorLog.LogPath,
                    "Game Asset Tool",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                PortableRuntime.Cleanup();
                ToolRuntime.Cleanup();
            }
            return 0;
        }

        private static int RunCli(string[] args)
        {
            // The exe is a WinExe: attach to the parent console so output shows in the terminal that started it.
            try { AttachConsole(-1); }
            catch (Exception) { }
            System.IO.StreamWriter output = new System.IO.StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
            System.IO.StreamWriter error = new System.IO.StreamWriter(Console.OpenStandardError(), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
            bool cancelled = false;
            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { cancelled = true; e.Cancel = true; };
            BackgroundErrors.SetSink(delegate(string line) { error.WriteLine(line); });
            try
            {
                return CliRunner.Run(args, output, error, delegate { return cancelled; });
            }
            catch (Exception ex)
            {
                ApplicationErrorLog.Write(ex);
                error.WriteLine("Unexpected error: " + ex.Message);
                return 1;
            }
            finally
            {
                PortableRuntime.Cleanup();
                ToolRuntime.Cleanup();
            }
        }
    }
}
