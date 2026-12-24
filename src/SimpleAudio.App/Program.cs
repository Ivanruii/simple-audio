using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace SimpleAudio.App;

/// <summary>
/// Custom WinUI 3 entry point executing Velopack install/update hooks before initializing WinUI XAML.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main()
    {
        VelopackApp.Build().Run();

        WinRT.ComWrappersSupport.InitializeComWrappers();

        Application.Start(static callbackParams =>
        {
            _ = callbackParams;
            DispatcherQueueSynchronizationContext context = new(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}
