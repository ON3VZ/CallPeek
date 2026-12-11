using Velopack;

namespace CallPeek;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must run first: handles install, update and uninstall hooks (shortcuts on desktop and Start menu).
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
