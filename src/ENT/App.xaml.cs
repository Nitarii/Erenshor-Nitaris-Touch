using System.Diagnostics;
using System.IO;
using System.Text.Json.Serialization;
using System.Windows;
using Ent.Core;

namespace Ent.Desktop;

public partial class App : Application
{
    internal static readonly string Data = Path.Combine(
        Environment.GetEnvironmentVariable("LOCALAPPDATA") ??
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nitari", "ENT");
    internal static Version Version => typeof(App).Assembly.GetName().Version!;

    private Mutex? instance;
    private bool ownsInstance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--update-worker", var job])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            try { Updater.Apply(job); }
            catch (Exception ex) { Downloads.Log(Data, ex); }
            Shutdown();
            return;
        }

        instance = new Mutex(false, @"Local\Nitari.ENT.ModManager");
        try { ownsInstance = instance.WaitOne(0); }
        catch (AbandonedMutexException) { ownsInstance = true; }
        if (!ownsInstance) { Shutdown(); return; }

        DispatcherUnhandledException += (_, failure) =>
        {
            Downloads.Log(Data, failure.Exception);
            MessageBox.Show(failure.Exception.Message, "ENT Mod Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            failure.Handled = true;
        };

        var window = new MainWindow();
        MainWindow = window;
        if (e.Args is ["--updated", var id])
            window.ContentRendered += (_, _) => Updater.Confirm(id);
        else if (e.Args is ["--update-failed"])
            window.ContentRendered += (_, _) => window.ReportUpdateFailure();
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (ownsInstance) instance?.ReleaseMutex();
        instance?.Dispose();
        base.OnExit(e);
    }
}

// Older settings files still contain the former channel preference.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
internal record Settings(string? GamePath = null, string Language = "auto");

