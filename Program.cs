using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Velopack;

namespace nutri;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Must run first: handles install/uninstall/update hooks (and exits for those),
        // and applies an update that was downloaded but not yet installed.
        VelopackApp.Build().Run();

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
    }
}
