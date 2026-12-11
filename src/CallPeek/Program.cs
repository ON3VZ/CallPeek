using Velopack;

namespace CallPeek;

public static class Program
{
    private const string MutexName = @"Local\CallPeek.SingleInstance.v1";
    private const string ActivateEventName = @"Local\CallPeek.Activate.v1";

    [STAThread]
    public static void Main(string[] args)
    {
        // Must run first: handles install, update and uninstall hooks (shortcuts on desktop and Start menu).
        VelopackApp.Build().Run();

        // Only one CallPeek at a time: a second start brings the running window to the front.
        using var mutex = new Mutex(initiallyOwned: true, MutexName, out var isFirst);
        using var activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        if (!isFirst)
        {
            activate.Set();
            return;
        }

        var app = new App();
        app.InitializeComponent();

        var listener = new Thread(() =>
        {
            while (true)
            {
                activate.WaitOne();
                if (app.Dispatcher.HasShutdownStarted) return;
                app.Dispatcher.BeginInvoke(() => (app.MainWindow as MainWindow)?.BringToFront());
            }
        }) { IsBackground = true, Name = "CallPeek activation" };
        listener.Start();

        app.Run();
        GC.KeepAlive(mutex);
    }
}
