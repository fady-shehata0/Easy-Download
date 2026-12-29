using System.Windows;
using System.Windows.Automation;
using EasyDownload.Services;

namespace EasyDownload.Views;

public partial class ExceptionWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;

    public ExceptionWindow(Exception exception, string source)
    {
        InitializeComponent();
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = L["UnexpectedErrorTitle"];
        ReasonText.Text = L["UnexpectedErrorReason"];
        DetailsLabel.Text = L["ErrorDetails"];
        CopyDetailsButton.Content = L["CopyDetails"];
        CloseButton.Content = L["Close"];
        DetailsText.Text = $"{source}{Environment.NewLine}{exception}";
        AutomationProperties.SetName(ReasonText, L["UnexpectedErrorReason"]);
        AutomationProperties.SetName(DetailsText, L["ErrorDetails"]);
        AutomationProperties.SetName(CopyDetailsButton, L["CopyDetails"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
        CopyDetailsButton.Focus();
    }

    private void CopyDetails_Click(object sender, RoutedEventArgs e)
        => Clipboard.SetText(DetailsText.Text);

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
