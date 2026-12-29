using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EasyDownload.Services;

namespace EasyDownload.Views;

public sealed class AboutLine
{
    public string Label { get; init; } = "";
    public string Value { get; init; } = "";
    public string? Url { get; init; }
    public string Display => string.IsNullOrWhiteSpace(Value) ? Label : Label + " " + Value;
}

public partial class HelpWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;

    private static readonly (string LocKey, string Url)[] Links =
    {
        ("LinkFacebookContact", AppInfo.FacebookUrl),
        ("LinkTelegramContact", AppInfo.TelegramUrl),
        ("LinkGithubRepo", AppInfo.GitHubUrl),
        ("LinkBlog", AppInfo.BlogUrl),
        ("LinkYoutube", AppInfo.YouTubeUrl),
        ("LinkGithubProfile", AppInfo.DeveloperGitHubUrl),
        ("LinkX", AppInfo.XUrl),
        ("LinkTiktok", AppInfo.TikTokUrl),
        ("LinkFiverr", AppInfo.FiverrUrl),
        ("LinkAcademy", AppInfo.AcademyUrl)
    };

    public HelpWindow(int initialTab)
    {
        InitializeComponent();
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ApplyLanguage();
        Tabs.SelectedIndex = Math.Clamp(initialTab, 0, 2);
        Loaded += (_, _) =>
        {
            SelectFirstRows();
            FocusCurrentTab();
        };
    }

    private void SelectFirstRows()
    {
        if (InfoList.Items.Count > 0 && InfoList.SelectedIndex < 0) InfoList.SelectedIndex = 0;
        if (LinksListBox.Items.Count > 0 && LinksListBox.SelectedIndex < 0) LinksListBox.SelectedIndex = 0;
    }

    private void FocusCurrentTab()
    {
        switch (Tabs.SelectedIndex)
        {
            case 0:
                HowToText.Focus();
                break;
            case 1:
                if (InfoList.Items.Count > 0)
                    FocusSelectedRow(InfoList);
                break;
            case 2:
                LicenseText.Focus();
                break;
        }
    }

    private static void FocusSelectedRow(ListBox list)
    {
        if (list.Items.Count == 0) return;
        if (list.SelectedIndex < 0) list.SelectedIndex = 0;
        if (list.SelectedItem != null) list.ScrollIntoView(list.SelectedItem);
        list.UpdateLayout();
        if (list.SelectedItem != null && list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) is ListBoxItem item)
        {
            item.Focus();
            return;
        }
        list.Focus();
    }

    private void ApplyLanguage()
    {
        Title = L["AppShortName"];
        HeaderTitle.Text = L["AppTitle"];
        HeaderSubtitle.Text = L["AboutDesc"];
        HowToTab.Header = L["HowToTitle"];
        AboutTab.Header = L["AboutTitle"];
        LicenseTab.Header = L["LicenseTitle"];
        HowToText.Text = L["HelpBody"];
        AutomationProperties.SetName(HowToText, L["HowToTitle"]);
        AutomationProperties.SetHelpText(HowToText, L["ArrowHint"]);
        LicenseText.Text = L["LicenseBody"];
        AutomationProperties.SetName(LicenseText, L["LicenseTitle"]);
        AutomationProperties.SetHelpText(LicenseText, L["ArrowHint"]);

        AboutAppName.Text = L["AppShortName"];
        AboutDesc.Text = L["AboutDesc"];
        AboutInfoHint.Text = L["AboutInfoHint"];
        AutomationProperties.SetName(InfoList, L["AboutTitle"]);
        AutomationProperties.SetHelpText(InfoList, L["AboutInfoHint"]);

        InfoList.ItemsSource = new[]
        {
            new AboutLine { Label = L["AboutVersion"], Value = L["Version"] },
            new AboutLine { Label = L["AboutDeveloper"], Value = L["DeveloperFull"] },
            new AboutLine { Label = L["AboutBlog"], Value = AppInfo.BlogUrl, Url = AppInfo.BlogUrl },
            new AboutLine { Label = L["AboutContact"] + " " + L["LinkFacebook"], Value = AppInfo.FacebookUrl, Url = AppInfo.FacebookUrl },
            new AboutLine { Label = L["AboutContact"] + " " + L["LinkTelegram"], Value = AppInfo.TelegramUrl, Url = AppInfo.TelegramUrl },
            new AboutLine { Label = L["AboutGithub"], Value = AppInfo.GitHubUrl, Url = AppInfo.GitHubUrl }
        };

        DeveloperTitle.Text = L["SettingsAboutHeader"];
        DeveloperNameText.Text = L["DeveloperName"] + " — " + L["AppShortName"];
        DeveloperBio.Text = L["DeveloperBio"];

        LinksTitle.Text = L["AboutLinksTitle"];
        LinksHint.Text = L["ArrowHint"];
        AutomationProperties.SetName(LinksListBox, L["AboutLinksTitle"]);
        AutomationProperties.SetHelpText(LinksListBox, L["ArrowHint"]);
        var rows = new List<AboutLine>();
        foreach (var (locKey, url) in Links)
            rows.Add(new AboutLine { Label = L[locKey], Value = url, Url = url });
        LinksListBox.ItemsSource = rows;

        ComponentsTitle.Text = L["SectionComponents"];
        AboutFFmpeg.Text = L["ComponentsFFmpeg"];
        AboutYtDlp.Text = L["ComponentsYtDlp"];

        var ffmpeg = Tools.FindFfmpeg();
        AboutFFmpegState.Text = ffmpeg != null ? L["Available"] : L["Missing"];
        AboutFFmpegState.SetResourceReference(TextBlock.ForegroundProperty, ffmpeg != null ? "SuccessBrush" : "WarningBrush");
        AboutFFmpegPath.Text = ffmpeg ?? "—";

        var ytDlp = Tools.FindYtDlp();
        AboutYtDlpState.Text = ytDlp != null ? L["Available"] : L["Missing"];
        AboutYtDlpState.SetResourceReference(TextBlock.ForegroundProperty, ytDlp != null ? "SuccessBrush" : "WarningBrush");
        AboutYtDlpPath.Text = ytDlp ?? "—";

        CloseButton.Content = L["Close"];
        HelpStatus.SetSilently(L["ArrowHint"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        FocusCurrentTab();
    }

    private void InfoList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (InfoList.SelectedItem is AboutLine line) HelpStatus.SetSilently(line.Display);
    }

    private void LinksListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LinksListBox.SelectedItem is AboutLine line) HelpStatus.SetSilently(line.Display);
    }

    private void AboutList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        if (sender is ListBox { SelectedItem: AboutLine { Url: { Length: > 0 } url } })
        {
            e.Handled = true;
            OpenUrl(url);
        }
    }

    private void AboutList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is ListBox { SelectedItem: AboutLine { Url: { Length: > 0 } url } })
        {
            e.Handled = true;
            OpenUrl(url);
        }
    }

    private void OpenUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            HelpStatus.Announce(L["OpenLinkError"]);
            MessageBox.Show(this, L["OpenLinkError"] + "\n" + url, L["AppTitle"], MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
