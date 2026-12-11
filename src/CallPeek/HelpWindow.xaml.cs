using System.Windows;
using CallPeek.Core.Localization;

namespace CallPeek;

public partial class HelpWindow : Window
{
    public HelpWindow()
    {
        InitializeComponent();
        HelpBox.Text = Loc.Format("HelpText", App.Instance.Settings.UdpPort);
        VersionText.Text = $"CallPeek {App.VersionText}";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Diagnostics_Click(object sender, RoutedEventArgs e) =>
        new DiagnosticsWindow { Owner = Owner ?? this }.Show();
}
