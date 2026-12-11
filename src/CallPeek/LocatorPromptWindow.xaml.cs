using System.Windows;
using CallPeek.Core.Geo;
using CallPeek.Core.Localization;
using CallPeek.Core.Stations;

namespace CallPeek;

/// <summary>Asked once when N1MM reports an operating call without a station profile (e.g. OR80WLD).</summary>
public partial class LocatorPromptWindow : Window
{
    private readonly string _call;

    public LocatorPromptWindow(string call)
    {
        InitializeComponent();
        _call = call;
        PromptText.Text = Loc.Format("UnknownStationPrompt", call);
        Loaded += (_, _) => LocatorBox.Focus();
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var locator = LocatorBox.Text.Trim();
        if (!Maidenhead.IsValid(locator) || locator.Length < 4)
        {
            ErrorText.Text = Loc.Get("InvalidLocator");
            return;
        }
        App.Instance.Profiles.Upsert(new StationProfile { Call = _call, Locator = locator, Label = LabelBox.Text.Trim() });
        DialogResult = true;
    }
}
