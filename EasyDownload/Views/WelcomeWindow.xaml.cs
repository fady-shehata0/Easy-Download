using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using EasyDownload.Services;

namespace EasyDownload.Views;

public partial class WelcomeWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;

    public AppLanguage SelectedLanguage { get; private set; }

    public WelcomeWindow(AppLanguage language)
    {
        InitializeComponent();
        SelectedLanguage = language;
        L.Language = language;
        LanguageCombo.SelectedIndex = language == AppLanguage.Arabic ? 0 : 1;
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = L["WelcomeTitle"];
        WelcomeTitle.Text = L["WelcomeTitle"];
        Description1.Text = L["WelcomeDescription1"];
        Description2.Text = L["WelcomeDescription2"];
        StepsHeader.Text = L["WelcomeStepsHeader"];
        Step1.Text = L["WelcomeStep1"];
        Step2.Text = L["WelcomeStep2"];
        Step3.Text = L["WelcomeStep3"];
        ShortcutsHeader.Text = L["WelcomeShortcutsHeader"];
        ShortcutHelp.Text = L["WelcomeShortcutHelp"];
        ShortcutMenu.Text = L["WelcomeShortcutMenu"];
        ShortcutStatus.Text = L["WelcomeShortcutStatus"];
        ShortcutSide.Text = L["WelcomeShortcutSide"];
        EscHint.Text = L["WelcomeEscHint"];
        LanguageLabel.Text = L["WelcomeLanguage"];
        StartButton.Content = L["WelcomeStart"];
        AutomationProperties.SetName(WelcomeTitle, L["WelcomeTitle"]);
        AutomationProperties.SetName(LanguageCombo, L["WelcomeLanguage"]);
        AutomationProperties.SetName(StartButton, L["WelcomeStart"]);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        WelcomeTitle.Focus();
        Keyboard.Focus(WelcomeTitle);
    }

    private void LanguageCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        SelectedLanguage = LanguageCombo.SelectedIndex == 0 ? AppLanguage.Arabic : AppLanguage.English;
        L.Language = SelectedLanguage;
        ApplyLanguage();
    }

    private void Start_Click(object sender, RoutedEventArgs e) => DialogResult = true;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        DialogResult = false;
    }
}
