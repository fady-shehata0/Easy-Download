using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using EasyDownload.Models;
using EasyDownload.Services;

namespace EasyDownload.Views;

public partial class HistoryWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;
    private readonly List<HistoryEntry> _items;
    private readonly Action _clearAll;
    private readonly Action<HistoryEntry> _redownload;

    public HistoryWindow(List<HistoryEntry> items, Action clearAll, Action<HistoryEntry> redownload)
    {
        InitializeComponent();
        _items = items;
        _clearAll = clearAll;
        _redownload = redownload;
        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ApplyLanguage();
        RefreshItems();
        Loaded += (_, _) =>
        {
            if (HistoryList.Items.Count > 0)
            {
                if (HistoryList.SelectedIndex < 0) HistoryList.SelectedIndex = 0;
                FocusSelectedRow();
            }
            else
            {
                CloseButton.Focus();
            }
        };
    }

    /// <summary>Focuses the selected row so Up/Down arrows navigate the history immediately.</summary>
    private void FocusSelectedRow()
    {
        if (HistoryList.Items.Count == 0)
        {
            CloseButton.Focus();
            return;
        }
        if (HistoryList.SelectedIndex < 0) HistoryList.SelectedIndex = 0;
        if (HistoryList.SelectedItem != null) HistoryList.ScrollIntoView(HistoryList.SelectedItem);
        HistoryList.UpdateLayout();
        if (HistoryList.SelectedItem != null && HistoryList.ItemContainerGenerator.ContainerFromItem(HistoryList.SelectedItem) is ListBoxItem item)
        {
            item.Focus();
            return;
        }
        HistoryList.Focus();
    }

    private void ApplyLanguage()
    {
        Title = L["HistoryTitle"];
        HeaderTitle.Text = L["HistoryTitle"];
        HeaderSubtitle.Text = L["HistoryArrowHint"];
        CloseButton.Content = L["Close"];
        ClearButton.Content = L["ClearHistory"];
        EmptyText.Text = L["HistoryEmpty"];

        AutomationProperties.SetName(HistoryList, L["HistoryTitle"]);
        AutomationProperties.SetHelpText(HistoryList, L["HistoryArrowHint"]);
        AutomationProperties.SetName(ClearButton, L["ClearHistory"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
        OpenFolderButton.Content = L["OpenFolder"];
        RedownloadButton.Content = L["Redownload"];
        AutomationProperties.SetName(OpenFolderButton, L["OpenFolder"]);
        AutomationProperties.SetName(RedownloadButton, L["Redownload"]);
        AutomationProperties.SetName(HistoryStatus, L["HistoryTitle"]);
    }

    private void RefreshItems()
    {
        var ordered = _items.OrderByDescending(h => h.Date).ToList();
        HistoryList.ItemsSource = ordered;
        EmptyText.Visibility = ordered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryList.Visibility = ordered.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void HistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryEntry entry)
            HistoryStatus.Announce(entry.AccessibleSummary);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(this, L["ClearHistoryConfirm"], L["HistoryTitle"], MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;
        _clearAll();
        RefreshItems();
        HistoryStatus.Announce(L["HistoryCleared"]);
        if (HistoryList.Items.Count == 0) CloseButton.Focus();
        else FocusSelectedRow();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => OpenSelectedFolder();

    private void OpenSelectedFolder()
    {
        if (HistoryList.SelectedItem is not HistoryEntry entry) return;
        try
        {
            if (!Directory.Exists(entry.Folder)) throw new DirectoryNotFoundException(entry.Folder);
            Process.Start(new ProcessStartInfo(entry.Folder) { UseShellExecute = true });
        }
        catch
        {
            HistoryStatus.Announce(L["OpenFolderError"]);
        }
    }

    private void Redownload_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is not HistoryEntry entry) return;
        _redownload(entry);
        HistoryStatus.Announce(L["Added"]);
    }

    private void HistoryList_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OpenSelectedFolder();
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
}
