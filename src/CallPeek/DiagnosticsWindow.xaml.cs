using System.Text;
using System.Windows;
using System.Windows.Threading;
using CallPeek.Core.Localization;

namespace CallPeek;

/// <summary>Shows what arrives on the UDP port, so a setup problem is visible at once.</summary>
public partial class DiagnosticsWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private long _shownCount = -1;

    public DiagnosticsWindow()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
        Refresh();
    }

    private void Refresh()
    {
        var app = App.Instance;
        var l = app.Listener;
        if (l is null)
        {
            StatusText.Text = app.ListenerError;
            CountText.Text = "";
            return;
        }

        StatusText.Text = Loc.Format("DiagListening", l.EndPointText);
        CountText.Text = Loc.Format("DiagCounts", l.DatagramCount, l.ValidCount);
        if (l.DatagramCount == _shownCount) return;
        _shownCount = l.DatagramCount;
        var items = l.RecentDatagrams;
        if (items.Count == 0)
        {
            LogBox.Text = Loc.Get("DiagNoPackets");
            return;
        }
        var sb = new StringBuilder();
        foreach (var d in items)
        {
            sb.Append(d.Utc.ToLocalTime().ToString("HH:mm:ss")).Append("  ").Append(d.From).Append("  ")
              .Append(d.Bytes).Append(" B  ").AppendLine(d.Kind);
            sb.Append("    ").AppendLine(d.Preview.Length > 160 ? d.Preview[..160] + "..." : d.Preview);
        }
        LogBox.Text = sb.ToString();
    }

    private async void SendTest_Click(object sender, RoutedEventArgs e)
    {
        var l = App.Instance.Listener;
        if (l is null) return;
        TestResult.Text = "...";
        var before = l.ValidCount;
        await l.SendTestPacketAsync();
        await Task.Delay(700);
        TestResult.Text = l.ValidCount > before ? Loc.Get("TestOk") : Loc.Get("TestFailed");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
