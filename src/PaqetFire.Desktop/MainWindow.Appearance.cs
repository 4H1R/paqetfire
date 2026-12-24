using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using PaqetFire.Desktop.ViewModels;
using Windows.ApplicationModel.DataTransfer;

namespace PaqetFire.Desktop;

/// <summary>The theme chosen in Settings, and small conveniences on the Overview page.</summary>
public sealed partial class MainWindow
{
    // The theme on screen, for brushes set from code. There is only one window.
    private static ElementTheme shownTheme = ElementTheme.Dark;

    private Microsoft.UI.Dispatching.DispatcherQueueTimer? copyFeedbackTimer;

    private void ApplyTheme(AppTheme theme)
    {
        RootGrid.RequestedTheme = theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
        // Minimize, maximize and close are drawn by Windows, outside the page.
        AppWindow.TitleBar.PreferredTheme = theme switch
        {
            AppTheme.Light => TitleBarTheme.Light,
            AppTheme.Dark => TitleBarTheme.Dark,
            _ => TitleBarTheme.UseDefaultAppMode,
        };
    }

    /// <summary>Repaints what was coloured from code; {ThemeResource} brushes follow by themselves.</summary>
    private void OnThemeChanged()
    {
        shownTheme = RootGrid.ActualTheme;
        UpdateConnectionVisuals();
        LatencyQualityText.Foreground = QualityBrush(ViewModel.Live.Quality);
        foreach (var (_, _, error) in fieldErrors)
        {
            error.Foreground = ThemeBrush("PaqetFireToneCriticalBrush");
        }

        FilterActivity();
        var checks = VerificationEntries.ToArray();
        VerificationEntries.Clear();
        foreach (var check in checks)
        {
            VerificationEntries.Add(check);
        }
    }

    private async void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (applyingAppSettings || !initialized || ThemeBox.SelectedIndex < 0)
        {
            return;
        }

        await appSettingsLock.WaitAsync();
        try
        {
            var previous = preferences.Theme;
            var theme = (AppTheme)ThemeBox.SelectedIndex;
            if (theme == previous)
            {
                return;
            }

            preferences.Theme = theme;
            ApplyTheme(theme);
            if (!await TrySavePreferencesAsync(SettingsInfoBar))
            {
                preferences.Theme = previous;
                applyingAppSettings = true;
                ThemeBox.SelectedIndex = (int)previous;
                applyingAppSettings = false;
                ApplyTheme(previous);
            }
        }
        finally
        {
            appSettingsLock.Release();
        }
    }

    /// <summary>Copies the exit address; the activity log says so without repeating the address.</summary>
    private void CopyExitAddressButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.Live.HasPublicAddress)
        {
            return;
        }

        var package = new DataPackage();
        package.SetText(ViewModel.Live.PublicAddressText);
        try
        {
            Clipboard.SetContent(package);
        }
        catch (System.Runtime.InteropServices.COMException exception)
        {
            ShowInfo(OverviewInfoBar, InfoBarSeverity.Warning, "Clipboard unavailable", exception.Message);
            return;
        }

        AddActivity("Exit IP copied to the clipboard.");
        CopyExitAddressIcon.Glyph = "\uE73E";
        if (copyFeedbackTimer is null)
        {
            copyFeedbackTimer = DispatcherQueue.CreateTimer();
            copyFeedbackTimer.Interval = TimeSpan.FromSeconds(1.5);
            copyFeedbackTimer.IsRepeating = false;
            copyFeedbackTimer.Tick += (_, _) => CopyExitAddressIcon.Glyph = "\uE8C8";
        }

        copyFeedbackTimer.Start();
        if (sender is UIElement button && FrameworkElementAutomationPeer.FromElement(button) is { } peer)
        {
            peer.RaiseNotificationEvent(
                AutomationNotificationKind.ActionCompleted,
                AutomationNotificationProcessing.MostRecent,
                "Exit IP copied",
                "PaqetFireStatus");
        }
    }
}
