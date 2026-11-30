using System.Text.Json;
using Microsoft.UI.Xaml;
using WapFast.WinUI.Interop;
using WapFast.WinUI.Models;

namespace WapFast.WinUI;

/// <summary>
/// The process entry point, in place of the XAML compiler's generated one
/// (DISABLE_XAML_GENERATED_MAIN in the project file). fastframe-update's
/// contract requires the update interception to be the very first thing the
/// process runs: started as <c>wapfast.exe --apply-update &lt;job&gt;</c> this
/// process is the update helper, and the interception call inside the Rust
/// core never returns. Nothing managed that touches XAML, single-instance
/// state or the core runtime may run before it.
/// </summary>
public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        UpdateLaunch.Capture();
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(callbackParams =>
        {
            var context = new Microsoft.UI.Dispatching.DispatcherQueueSynchronizationContext(
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread());
            System.Threading.SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}

/// <summary>
/// What the launch interception learned, for the rest of startup: the
/// command line without the update flags, whether the helper relaunched
/// this process after installing an update, and the message a restored
/// previous version carries.
/// </summary>
public static class UpdateLaunch
{
    private sealed class LaunchDto
    {
        public string[]? Arguments { get; set; }
        public bool Receipt { get; set; }
        public string? Error { get; set; }
        public string? Failure { get; set; }
    }

    /// <summary>The command line with <c>--update-receipt</c>,
    /// <c>--update-error</c> and <c>--update-failure</c> taken out, without
    /// the program name. Falls back to the process command line when the
    /// interception answer cannot be read.</summary>
    public static string[] Arguments { get; private set; } = Environment.GetCommandLineArgs().Skip(1).ToArray();

    /// <summary>Whether the helper relaunched this process after installing
    /// an update and a receipt waits to be acknowledged.</summary>
    public static bool HasReceipt { get; private set; }

    /// <summary>The user-facing message a restored previous version carries,
    /// when an update did not finish.</summary>
    public static string? Error { get; private set; }

    /// <summary>The technical reason the update failed, for diagnostics.</summary>
    public static string? Failure { get; private set; }

    public static void Capture()
    {
        try
        {
            var json = NativeCore.ConsumeUtf8(NativeCore.zf_update_intercept());
            if (json is null) return;
            var dto = JsonSerializer.Deserialize<LaunchDto>(json, CoreJson.Options);
            if (dto is null) return;
            if (dto.Arguments is { Length: > 0 } arguments)
            {
                Arguments = arguments.Skip(1).ToArray();
            }
            HasReceipt = dto.Receipt;
            Error = dto.Error;
            Failure = dto.Failure;
        }
        catch
        {
            // A broken interception answer must never stop the app from
            // starting; the update flags are simply left on the command line,
            // where the argument parser ignores them as unknown switches.
        }
    }

    /// <summary>Tells the waiting helper the updated app is up. Call once
    /// the window is visible; without it the helper rolls the update back
    /// after a minute.</summary>
    public static void AcknowledgeReceipt()
    {
        try
        {
            NativeCore.zf_update_acknowledge_receipt();
        }
        catch
        {
            // The helper treats a missing acknowledgement as a failed start;
            // nothing here can usefully retry.
        }
    }
}
