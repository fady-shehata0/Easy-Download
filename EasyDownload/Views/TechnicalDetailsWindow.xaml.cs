using System.Windows;
using System.Windows.Automation;
using EasyDownload.Services;

namespace EasyDownload.Views;

public partial class TechnicalDetailsWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;

    public TechnicalDetailsWindow(string technicalDetails)
    {
        InitializeComponent();
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = L["TechnicalDetailsTitle"];
        CopyButton.Content = L["Copy"];
        CloseButton.Content = L["Close"];
        DetailsText.Text = technicalDetails;
        AutomationProperties.SetName(DetailsText, L["TechnicalDetailsTitle"]);
        AutomationProperties.SetName(CopyButton, L["Copy"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
        DetailsText.Focus();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(DetailsText.Text);
        CopyStatus.Announce(L["Copied"]);
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
