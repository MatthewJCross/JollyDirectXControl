using System.IO;
using System.Windows;

namespace Jolly3DLevelEditor
{
    public partial class App : Application
    {
        public static string LogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jolly3DLevelEditor", "Logs", "startup.log");

        internal static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, $"{DateTime.Now:O} {message}{Environment.NewLine}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            Log("Editor startup 2.8.0 RC1");
            AppDomain.CurrentDomain.UnhandledException += (_, args) => Log($"Unhandled: {args.ExceptionObject}");
            DispatcherUnhandledException += (_, args) =>
            {
                Log(args.Exception.ToString());
                MessageBox.Show($"{args.Exception.Message}\n\nLog: {LogPath}", "Editor error");
            };
            base.OnStartup(e);
        }
    }
}
