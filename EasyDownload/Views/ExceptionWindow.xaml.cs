using System.Windows;
using System.Windows.Automation;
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
        AutomationProperties.SetName(CloseButton, L["Close"]);
        CopyDetailsButton.Focus();
    }

    private void CopyDetails_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(DetailsText.Text);
        CopyStatus.Visibility = Visibility.Visible;
        CopyStatus.Announce(L["Copied"]);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void Continue_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void CloseProgram_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
