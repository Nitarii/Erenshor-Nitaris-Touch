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
#if ENT_SIDE_BY_SIDE
        // Local UI test builds (-p:DefineConstants=ENT_SIDE_BY_SIDE) can run next to the user's own ENT.
        instance = new Mutex(false, @"Local\Nitari.ENT.ModManager.Test");
#else
        instance = new Mutex(false, @"Local\Nitari.ENT.ModManager");
#endif
        // A freshly updated copy may start while the previous one is finishing its shutdown.
        ReacquireInstance(e.Args is ["--updated", _] ? 10000 : 0);
        if (!ownsInstance) { Shutdown(); return; }

        // ENT.exe --apply-update <file> <sha256>: installs a downloaded version without opening the window.
        if (e.Args is ["--apply-update", var file, var hash])
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = ApplyFile(file, hash);
            return;
        }

        DispatcherUnhandledException += (_, failure) =>
        {
            Downloads.Log(Data, failure.Exception);
            MessageBox.Show(failure.Exception.Message, "ENT Mod Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            failure.Handled = true;
        };

        var window = new MainWindow();
        MainWindow = window;
        if (e.Args is ["--updated", var id])
            window.ContentRendered += (_, _) =>
            {
                Updater.Confirm(id);
                window.ReportUpdated();
            };
        window.Show();
    }

    private async Task ApplyFile(string file, string hash)
    {
        int code = 1;
        try
        {
            string staged = Updater.Stage(file, hash);
            await Updater.Swap(staged, ReleaseInstance, () => ReacquireInstance());
            code = 0;
        }
        catch (Exception ex) { Downloads.Log(Data, ex); }
        Shutdown(code);
    }

    /// <summary>Lets the updated copy take over the single-instance lock. Call on the UI thread.</summary>
    internal void ReleaseInstance()
    {
        if (!ownsInstance) return;
        instance?.ReleaseMutex();
        ownsInstance = false;
    }

    internal void ReacquireInstance(int timeout = 0)
    {
        if (ownsInstance || instance is null) return;
        try { ownsInstance = instance.WaitOne(timeout); }
        catch (AbandonedMutexException) { ownsInstance = true; }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ReleaseInstance();
        instance?.Dispose();
        base.OnExit(e);
    }
}

// Older settings files still contain the former channel preference.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Skip)]
// "auto" follows Windows: French on a French system, English otherwise.
// Version is the running ENT, saved at each start: the in-game Mods menu reads it to say when ENT is out of date.
internal record Settings(string? GamePath = null, string Language = "auto", bool AutoUpdate = false, string? Version = null);

