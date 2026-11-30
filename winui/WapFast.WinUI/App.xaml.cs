using System.Diagnostics;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using WapFast.WinUI.Interop;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI;

public sealed partial class App : Application
{
    private CoreService? _core;
    private AppState? _state;
    private TrayAndNotifyService? _notifications;
    private MainWindow? _window;

    public App()
    {
        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            WriteCrashLog("App.InitializeComponent", ex);
            throw;
        }
        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var config = ParseCommandLine(UpdateLaunch.Arguments);
            var dispatcher = DispatcherQueue.GetForCurrentThread();

            _core = new CoreService();
            _state = new AppState(_core);
            _state.UpdateInstalling += OnUpdateInstalling;
            _state.Initialize(config, dispatcher);

            _notifications = new TrayAndNotifyService();
            _notifications.Initialize();

            _window = new MainWindow(_state, _notifications);
            _window.Closed += (_, _) => ShutdownServices();
            _window.Activate();

            // The window is up: the relaunch after an update may tell the
            // waiting helper to keep it, and a restored previous version may
            // say why the update did not finish.
            if (UpdateLaunch.HasReceipt)
            {
                UpdateLaunch.AcknowledgeReceipt();
            }
            if (UpdateLaunch.Error is { Length: > 0 } updateError)
            {
                _state.ShowToast(updateError, isError: true);
                if (UpdateLaunch.Failure is { Length: > 0 } failure)
                {
                    Debug.WriteLine($"WapFast update failed: {failure}");
                }
            }
        }
        catch (Exception ex)
        {
            WriteCrashLog("App.OnLaunched", ex);
            throw;
        }
    }

    /// <summary>
    /// The update helper is watching this process and installs the moment it
    /// exits. Quit right away: the helper gives up after one minute. The
    /// window's close is the normal shutdown path; the delayed hard exit is
    /// the fuse for a close that never finishes, since nothing else may keep
    /// the process (and with it the update) waiting.
    /// </summary>
    private void OnUpdateInstalling()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            Environment.Exit(0);
        });
        try
        {
            _window?.Close();
        }
        catch
        {
            // A window that refuses to close must not keep the update waiting.
            Environment.Exit(0);
        }
    }

    private static void WriteCrashLog(string stage, Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WapFast");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "winui-startup-error.log"), $"[{DateTimeOffset.Now:O}] {stage}\n{ex}\n");
        }
        catch { }
    }

    private static InitConfigDto ParseCommandLine(IEnumerable<string> args)
    {
        var config = new InitConfigDto();
        var positional = new List<string>();

        using var enumerator = args.GetEnumerator();
        while (enumerator.MoveNext())
        {
            var arg = enumerator.Current;
            switch (arg)
            {
                case "--verbose":
                    config.Verbose = true;
                    break;
                default:
                    if (!arg.StartsWith("--", StringComparison.Ordinal)) positional.Add(arg);
                    break;
            }
        }

        config.Target = positional.FirstOrDefault();
        return config;
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Debug.WriteLine($"WapFast WinUI unhandled exception: {e.Exception}");
        try
        {
            _state?.ShowToast("WapFast hit an unexpected error. The application is still running.", isError: true);
            e.Handled = true;
        }
        catch
        {
            // If the visual layer itself is broken, let the platform apply its default failure path.
        }
    }

    private void ShutdownServices()
    {
        try { _notifications?.Dispose(); } catch { }
        try { _core?.Dispose(); } catch { }
        _notifications = null;
        _core = null;
        _state = null;
        _window = null;
    }
}
