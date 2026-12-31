using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using EasyDownload.Models;
using EasyDownload.Services;
using Microsoft.Win32;

namespace EasyDownload.Views;

public partial class ErrorLogWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;
    private readonly ErrorLogService _logService;
    private List<ErrorLogEntry> _allEntries = [];
    private bool _suppressFilter;

    public ErrorLogWindow(ErrorLogService? logService = null)
    {
        InitializeComponent();
        _logService = logService ?? ErrorLogService.Instance;
        var area = SystemParameters.WorkArea;
        if (Height > area.Height - 20) Height = Math.Max(MinHeight, area.Height - 20);
        if (Width > area.Width - 20) Width = Math.Max(MinWidth, area.Width - 20);

        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ApplyLanguage();
        ReloadEntries();

        Loaded += (_, _) =>
        {
            if (LogList.Items.Count > 0)
            {
                LogList.SelectedIndex = 0;
                FocusSelectedRow();
            }
            else
            {
                CloseButton.Focus();
            }
        };
    }

    private void ApplyLanguage()
    {
        Title = L["ErrorLogTitle"];
        HeaderTitle.Text = L["ErrorLogTitle"];
        HeaderSubtitle.Text = L["ErrorLogSubtitle"];
        LevelLabel.Text = L["ErrorLogLevelLabel"];
        SearchLabel.Text = L["ErrorLogSearchLabel"];
        DetailsLabel.Text = L["ErrorLogDetailsLabel"];
        EmptyText.Text = L["ErrorLogEmpty"];
        ClearButton.Content = L["ErrorLogClear"];
        CopyButton.Content = L["CopyDetails"];
        ExportButton.Content = L["ErrorLogExport"];
        OpenFolderButton.Content = L["OpenLogsFolder"];
        CloseButton.Content = L["Close"];

        _suppressFilter = true;
        LevelFilterCombo.Items.Clear();
        LevelFilterCombo.Items.Add(new ComboBoxItem { Content = L["ErrorLogLevelAll"], Tag = "all" });
        LevelFilterCombo.Items.Add(new ComboBoxItem { Content = L["ErrorLogLevelErrors"], Tag = "error" });
        LevelFilterCombo.Items.Add(new ComboBoxItem { Content = L["ErrorLogLevelWarnings"], Tag = "warning" });
        LevelFilterCombo.SelectedIndex = 0;
        _suppressFilter = false;

        AutomationProperties.SetName(LevelFilterCombo, L["ErrorLogLevelLabel"]);
        AutomationProperties.SetName(SearchTextBox, L["ErrorLogSearchLabel"]);
        AutomationProperties.SetName(LogList, L["ErrorLogTitle"]);
        AutomationProperties.SetHelpText(LogList, L["ErrorLogSubtitle"]);
        AutomationProperties.SetName(DetailsTextBox, L["ErrorLogDetailsLabel"]);
        AutomationProperties.SetName(ClearButton, L["ErrorLogClear"]);
        AutomationProperties.SetName(CopyButton, L["CopyDetails"]);
        AutomationProperties.SetName(ExportButton, L["ErrorLogExport"]);
        AutomationProperties.SetName(OpenFolderButton, L["OpenLogsFolder"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
    }

    private void ReloadEntries()
    {
        _allEntries = _logService.GetEntries().ToList();
        var errorCount = _allEntries.Count(e => e.Level == ErrorLogLevel.Error);
        var warningCount = _allEntries.Count(e => e.Level == ErrorLogLevel.Warning);
        CountSummaryText.Text = L.Format("ErrorLogCountSummary", _allEntries.Count, errorCount, warningCount);
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var levelTag = (LevelFilterCombo.SelectedItem as ComboBoxItem)?.Tag as string ?? "all";
        var query = (SearchTextBox.Text ?? "").Trim();

        IEnumerable<ErrorLogEntry> filtered = _allEntries;
        if (levelTag == "error")
            filtered = filtered.Where(e => e.Level == ErrorLogLevel.Error);
        else if (levelTag == "warning")
            filtered = filtered.Where(e => e.Level == ErrorLogLevel.Warning);

        if (!string.IsNullOrWhiteSpace(query))
        {
            filtered = filtered.Where(e =>
                e.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.Message.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.Source.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.Url.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                e.TechnicalDetails.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        LogList.ItemsSource = list;
        EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LogList.Visibility = list.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (list.Count > 0)
        {
            LogList.SelectedIndex = 0;
            UpdateDetails(list[0]);
        }
        else
        {
            DetailsTextBox.Text = "";
        }
        CopyButton.IsEnabled = list.Count > 0;
    }

    private void UpdateDetails(ErrorLogEntry? entry)
    {
        DetailsTextBox.Text = entry == null ? "" : ErrorLogService.FormatEntry(entry);
    }

    private void FocusSelectedRow()
    {
        if (LogList.Items.Count == 0)
        {
            CloseButton.Focus();
            return;
        }
        if (LogList.SelectedIndex < 0) LogList.SelectedIndex = 0;
        if (LogList.SelectedItem != null) LogList.ScrollIntoView(LogList.SelectedItem);
        LogList.UpdateLayout();
        if (LogList.SelectedItem != null && LogList.ItemContainerGenerator.ContainerFromItem(LogList.SelectedItem) is ListBoxItem item)
        {
            item.Focus();
            return;
        }
        LogList.Focus();
    }

    private void Filter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressFilter) return;
        ApplyFilters();
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilters();

    private void LogList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var entry = LogList.SelectedItem as ErrorLogEntry;
        UpdateDetails(entry);
        CopyButton.IsEnabled = entry != null;
        if (entry != null)
            LogStatus.Announce(entry.AccessibleSummary);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(DetailsTextBox.Text)) return;
        Clipboard.SetText(DetailsTextBox.Text);
        LogStatus.Announce(L["Copied"]);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = L["ErrorLogExport"],
            Filter = "Text log (*.txt)|*.txt|Log file (*.log)|*.log",
            FileName = $"EasyDownload-ErrorLog-{DateTime.Now:yyyy-MM-dd}.txt"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            _logService.ExportText(dialog.FileName);
            LogStatus.Announce(L.Format("ErrorLogExported", dialog.FileName));
        }
        catch (Exception ex)
        {
            LogStatus.Announce(L.Format("ErrorLogExportError", ex.Message));
        }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_logService.LogDirectory);
            Process.Start(new ProcessStartInfo(_logService.LogDirectory) { UseShellExecute = true });
        }
        catch
        {
            LogStatus.Announce(L["OpenLogsError"]);
        }
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this, L["ErrorLogClearConfirm"], L["ErrorLogTitle"],
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        _logService.Clear();
        ReloadEntries();
        LogStatus.Announce(L["ErrorLogCleared"]);
        CloseButton.Focus();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
        }
    }
}
