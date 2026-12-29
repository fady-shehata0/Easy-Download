using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using EasyDownload;
using EasyDownload.Services;

namespace EasyDownload.Views;

public partial class ExceptionWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;

    public ExceptionWindow(Exception exception, string source, bool allowContinue = false)
    {
        InitializeComponent();
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = L["UnexpectedErrorTitle"];
        ReasonText.Text = L["UnexpectedErrorReason"];
        DetailsLabel.Text = L["ErrorDetails"];
        CopyDetailsButton.Content = L["CopyDetails"];
        CopySystemDetailsButton.Content = L["CopySystemDetails"];
        OpenLogsButton.Content = L["OpenLogsFolder"];
        CloseButton.Content = L["Close"];
        if (allowContinue)
        {
            ContinueButton.Content = L["Continue"];
            CloseProgramButton.Content = L["CloseProgram"];
            ContinueButton.Visibility = Visibility.Visible;
            CloseProgramButton.Visibility = Visibility.Visible;
            CloseButton.Visibility = Visibility.Collapsed;
            AutomationProperties.SetName(ContinueButton, L["Continue"]);
            AutomationProperties.SetName(CloseProgramButton, L["CloseProgram"]);
        }
        DetailsText.Text = $"{source}{Environment.NewLine}{exception}";
        AutomationProperties.SetName(ReasonText, L["UnexpectedErrorReason"]);
        AutomationProperties.SetName(DetailsText, L["ErrorDetails"]);
        AutomationProperties.SetName(CopyDetailsButton, L["CopyDetails"]);
        AutomationProperties.SetName(CopySystemDetailsButton, L["CopySystemDetails"]);
        AutomationProperties.SetName(OpenLogsButton, L["OpenLogsFolder"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
        CopyDetailsButton.Focus();
    }

    private void CopyDetails_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(DetailsText.Text);
        CopyStatus.Announce(L["Copied"]);
    }

    private void CopySystemDetails_Click(object sender, RoutedEventArgs e)
    {
        var details = $"Easy Download {AppInfo.Version}{Environment.NewLine}" +
                      $"{Environment.OSVersion}{Environment.NewLine}" +
                      $".NET {Environment.Version}{Environment.NewLine}{DetailsText.Text}";
        Clipboard.SetText(details);
        CopyStatus.Announce(L["Copied"]);
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(App.LogDirectory);
            Process.Start(new ProcessStartInfo(App.LogDirectory) { UseShellExecute = true });
        }
        catch
        {
            CopyStatus.Announce(L["OpenLogsError"]);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void Continue_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void CloseProgram_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
