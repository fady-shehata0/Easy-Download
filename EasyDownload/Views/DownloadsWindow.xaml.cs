using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EasyDownload.Models;
using EasyDownload.Services;

namespace EasyDownload.Views;

public sealed class DownloadEntry
{
    public string Name { get; init; } = "";
    public string Url { get; init; } = "";
    public string Folder { get; init; } = "";
    public string FilePath { get; init; } = "";
    public string Status { get; init; } = "";
    public string CategoryLabel { get; init; } = "";
    public DownloadJob? Job { get; init; }
    public HistoryEntry? History { get; init; }
    public string DirectUrl => Url;
    public string Title => Name;
    public bool CanOpenFile => !string.IsNullOrWhiteSpace(FilePath) && File.Exists(FilePath);
    public string AccessibleName
    {
        get
        {
            var L = AppLocalization.Instance;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Name)) parts.Add(Name);
            if (!string.IsNullOrWhiteSpace(Status)) parts.Add(Status);
            if (!string.IsNullOrWhiteSpace(CategoryLabel)) parts.Add(L["CategoryLabel"] + " " + CategoryLabel);
            if (!string.IsNullOrWhiteSpace(Folder)) parts.Add(L["FolderLabel"] + " " + Folder);
            if (!string.IsNullOrWhiteSpace(Url)) parts.Add(Url);
            return string.Join(" — ", parts);
        }
    }
}

public sealed class TreeNode : INotifyPropertyChanged
{
    private bool _expanded = true;
    public string Title { get; init; } = "";
    public string? FolderPath { get; init; }
    public DownloadEntry? Entry { get; init; }
    public TreeNode? Parent { get; set; }
    public ObservableCollection<TreeNode> Children { get; } = new();
    public bool IsFolder => Entry == null;
    public bool Expanded
    {
        get => _expanded;
        set
        {
            if (_expanded == value) return;
            _expanded = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Expanded)));
        }
    }
    public string Display => (IsFolder ? "📁 " : "📄 ") + Title;
    public string AccessibleName => Title;
    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class DownloadsWindow : Window
{
    private readonly AppLocalization L = AppLocalization.Instance;
    private readonly List<DownloadEntry> _entries;
    private readonly Action<DownloadEntry> _redownload;
    private readonly Action<DownloadEntry> _removeJob;
    private readonly ContextMenu _listMenu = new();
    private readonly ContextMenu _treeMenu = new();
    private string _rootFolder = "";
    private bool _autoOrganize;

    public DownloadsWindow(IEnumerable<DownloadEntry> entries, string rootFolder, bool autoOrganize,
        Action<DownloadEntry> redownload, Action<DownloadEntry> removeJob)
    {
        InitializeComponent();
        _entries = entries.ToList();
        _redownload = redownload;
        _removeJob = removeJob;
        _rootFolder = rootFolder;
        _autoOrganize = autoOrganize;

        var area = SystemParameters.WorkArea;
        if (Height > area.Height - 20) Height = Math.Max(MinHeight, area.Height - 20);
        if (Width > area.Width - 20) Width = Math.Max(MinWidth, area.Width - 20);

        FlowDirection = L.IsArabic ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        ApplyLanguage();
        BuildTree(rootFolder, autoOrganize);
        DownloadsList.ItemsSource = _entries;

        FoldersTree.PreviewMouseRightButtonDown += FoldersTree_PreviewMouseRightButtonDown;

        Loaded += (_, _) =>
        {
            SelectFirstTreeItem();
            if (_entries.Count > 0) DownloadsList.SelectedIndex = 0;
            DaysFocus();
        };
    }

    private void ApplyLanguage()
    {
        Title = L["DownloadsBrowserTitle"];
        HeaderTitle.Text = L["DownloadsBrowserTitle"];
        HeaderSubtitle.Text = L["DownloadsBrowserSubtitle"];
        FoldersTab.Header = L["TabFolders"];
        AllDownloadsTab.Header = L["TabAllDownloads"];
        CloseButton.Content = L["Close"];
        BrowserStatus.SetSilently(L["DownloadsBrowserHint"]);
        AutomationProperties.SetName(FoldersTree, L["TabFolders"]);
        AutomationProperties.SetHelpText(FoldersTree, L["FoldersTreeHint"]);
        AutomationProperties.SetName(DownloadsList, L["TabAllDownloads"]);
        AutomationProperties.SetHelpText(DownloadsList, L["DownloadsListHint"]);
        AutomationProperties.SetName(CloseButton, L["Close"]);
    }

    private void DaysFocus()
    {
        if (Tabs.SelectedIndex == 0) FocusTree();
        else FocusList();
    }

    private void BuildTree(string rootFolder, bool autoOrganize)
    {
        if (string.IsNullOrWhiteSpace(rootFolder))
            rootFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        rootFolder = rootFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var root = new TreeNode { Title = rootFolder, FolderPath = rootFolder };
        FolderIndex = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase) { [rootFolder] = root };

        if (autoOrganize)
        {
            foreach (var cat in FileCategorizer.AllCategories)
            {
                var folder = Path.Combine(rootFolder, FileCategorizer.GetFolderName(cat, L.Language));
                GetOrCreateFolderNode(folder, rootFolder, root);
            }
        }

        foreach (var entry in _entries)
        {
            var folder = string.IsNullOrWhiteSpace(entry.Folder) ? rootFolder : entry.Folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            TreeNode parent;
            if (IsUnder(folder, rootFolder))
                parent = GetOrCreateFolderNode(folder, rootFolder, root);
            else
            {
                // Downloads saved outside the default folder each get their own root branch.
                if (!FolderIndex.TryGetValue(folder, out var outside))
                {
                    outside = new TreeNode { Title = folder, FolderPath = folder };
                    FolderIndex[folder] = outside;
                    ExtraRoots.Add(outside);
                }
                parent = outside;
            }
            parent.Children.Add(new TreeNode
            {
                Title = string.IsNullOrWhiteSpace(entry.Name) ? entry.Url : entry.Name,
                Entry = entry,
                Parent = parent
            });
        }

        var roots = new List<TreeNode> { root };
        roots.AddRange(ExtraRoots);
        FoldersTree.ItemsSource = roots;
    }

    private readonly List<TreeNode> ExtraRoots = new();
    private Dictionary<string, TreeNode> FolderIndex = new(StringComparer.OrdinalIgnoreCase);

    private static bool IsUnder(string folder, string root)
    {
        if (string.Equals(folder, root, StringComparison.OrdinalIgnoreCase)) return true;
        var prefix = root + Path.DirectorySeparatorChar;
        return folder.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private TreeNode GetOrCreateFolderNode(string folder, string rootFolder, TreeNode root)
    {
        var relative = folder.Length > rootFolder.Length
            ? folder[(rootFolder.Length + 1)..]
            : folder;
        var segments = relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        var currentPath = rootFolder;
        foreach (var segment in segments)
        {
            currentPath = Path.Combine(currentPath, segment);
            if (!FolderIndex.TryGetValue(currentPath, out var node))
            {
                node = new TreeNode { Title = segment, FolderPath = currentPath, Parent = current };
                FolderIndex[currentPath] = node;
                current.Children.Add(node);
            }
            current = node;
        }
        return current;
    }

    private void SelectFirstTreeItem()
    {
        if (FoldersTree.Items.Count == 0) return;
        FoldersTree.UpdateLayout();
        if (FoldersTree.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem item)
        {
            item.IsSelected = true;
            item.IsExpanded = true;
        }
    }

    private void FocusTree()
    {
        FoldersTree.Focus();
        if (FoldersTree.ItemContainerGenerator.ContainerFromIndex(0) is TreeViewItem item)
        {
            item.Focus();
        }
    }

    private void FocusList()
    {
        if (DownloadsList.Items.Count == 0)
        {
            CloseButton.Focus();
            return;
        }
        if (DownloadsList.SelectedIndex < 0) DownloadsList.SelectedIndex = 0;
        if (DownloadsList.SelectedItem != null) DownloadsList.ScrollIntoView(DownloadsList.SelectedItem);
        DownloadsList.UpdateLayout();
        if (DownloadsList.SelectedItem != null && DownloadsList.ItemContainerGenerator.ContainerFromItem(DownloadsList.SelectedItem) is ListBoxItem item)
        {
            item.Focus();
            return;
        }
        DownloadsList.Focus();
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        DaysFocus();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }
        // Tab / Shift+Tab switch between the Folders tab and the All downloads tab.
        if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None && Tabs.IsKeyboardFocusWithin && !FocusInContent())
        {
            e.Handled = true;
            Tabs.SelectedIndex = (Tabs.SelectedIndex + 1) % Math.Max(1, Tabs.Items.Count);
        }
    }

    private bool FocusInContent()
    {
        var focused = Keyboard.FocusedElement as DependencyObject;
        return focused != null && (FoldersTree.IsKeyboardFocusWithin || DownloadsList.IsKeyboardFocusWithin);
    }

    // ---------------------------------------------------------------------
    // Folders tree
    // ---------------------------------------------------------------------

    private void FoldersTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is TreeNode node)
            BrowserStatus.SetSilently(node.AccessibleName);
    }

    private void FoldersTree_KeyDown(object sender, KeyEventArgs e)
    {
        if (FoldersTree.SelectedItem is not TreeNode node) return;
        if (e.Key == Key.Right)
        {
            e.Handled = true;
            node.Expanded = true;
        }
        else if (e.Key == Key.Left)
        {
            e.Handled = true;
            if (node.Children.Count > 0 && node.Expanded)
                node.Expanded = false;
            else if (node.Parent != null)
                SelectNode(node.Parent);
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (node.IsFolder) OpenFolder(node.FolderPath);
            else if (node.Entry != null) OpenEntryFile(node.Entry);
        }
        else if (e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift))
        {
            e.Handled = true;
            OpenMenuForNode(node, FoldersTree);
        }
    }

    private void SelectNode(TreeNode target) => SelectContainer(FoldersTree, target);

    private static bool SelectContainer(ItemsControl parent, TreeNode target)
    {
        foreach (var item in parent.Items)
        {
            if (item is not TreeNode node) continue;
            parent.UpdateLayout();
            if (parent.ItemContainerGenerator.ContainerFromItem(node) is not TreeViewItem container) continue;
            if (ReferenceEquals(node, target))
            {
                container.IsSelected = true;
                container.Focus();
                return true;
            }
            if (node.Expanded && SelectContainer(container, target)) return true;
        }
        return false;
    }

    private void FoldersTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var container = FindAncestor<TreeViewItem>(e.OriginalSource as DependencyObject);
        if (container?.DataContext is TreeNode node)
        {
            container.IsSelected = true;
            container.Focus();
            OpenMenuForNode(node, FoldersTree);
        }
    }

    private void FoldersTree_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (FoldersTree.SelectedItem is TreeNode node)
        {
            OpenMenuForNode(node, FoldersTree);
            e.Handled = true;
        }
    }

    private void OpenMenuForNode(TreeNode node, UIElement target)
    {
        _treeMenu.Items.Clear();
        if (node.IsFolder)
        {
            var path = node.FolderPath ?? "";
            var open = new MenuItem { Header = L["OpenFolder"] };
            open.Click += (_, _) => OpenFolder(path);
            _treeMenu.Items.Add(open);
            if (!string.IsNullOrWhiteSpace(path))
            {
                var copyPath = new MenuItem { Header = L["CopyFolderPath"] };
                copyPath.Click += (_, _) => CopyText(path);
                _treeMenu.Items.Add(copyPath);
            }
        }
        else if (node.Entry != null)
        {
            _treeMenu.Items.Add(BuildMenuItem(L["OpenFile"], () => OpenEntryFile(node.Entry), node.Entry.CanOpenFile));
            _treeMenu.Items.Add(BuildMenuItem(L["OpenFolder"], () => OpenFolder(node.Entry.Folder)));
            _treeMenu.Items.Add(BuildMenuItem(L["CopyDirectLink"], () => CopyText(node.Entry.DirectUrl), !string.IsNullOrWhiteSpace(node.Entry.Url)));
            _treeMenu.Items.Add(new Separator());
            _treeMenu.Items.Add(BuildMenuItem(L["Redownload"], () => Redownload(node.Entry), !string.IsNullOrWhiteSpace(node.Entry.Url)));
            if (node.Entry.Job != null)
            {
                _treeMenu.Items.Add(new Separator());
                _treeMenu.Items.Add(BuildMenuItem(L["RemoveFromList"], () => RemoveEntry(node.Entry)));
            }
        }
        _treeMenu.PlacementTarget = target;
        _treeMenu.IsOpen = true;
    }

    // ---------------------------------------------------------------------
    // All downloads list
    // ---------------------------------------------------------------------

    private void DownloadsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DownloadsList.SelectedItem is DownloadEntry entry)
            BrowserStatus.SetSilently(entry.AccessibleName);
    }

    private void DownloadsList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var container = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
        if (container != null)
        {
            container.IsSelected = true;
            container.Focus();
        }
    }

    private void DownloadsList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (DownloadsList.SelectedItem is DownloadEntry entry)
        {
            OpenMenuForEntry(entry, DownloadsList);
            e.Handled = true;
        }
        else
        {
            e.Handled = true;
        }
    }

    private void DownloadsList_KeyDown(object sender, KeyEventArgs e)
    {
        if (DownloadsList.SelectedItem is not DownloadEntry entry) return;
        if (e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift))
        {
            e.Handled = true;
            OpenMenuForEntry(entry, DownloadsList);
        }
        else if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OpenEntryFile(entry);
        }
    }

    private void OpenMenuForEntry(DownloadEntry entry, UIElement target)
    {
        _listMenu.Items.Clear();
        _listMenu.Items.Add(BuildMenuItem(L["Redownload"], () => Redownload(entry), !string.IsNullOrWhiteSpace(entry.Url)));
        _listMenu.Items.Add(BuildMenuItem(L["OpenFolder"], () => OpenFolder(entry.Folder)));
        _listMenu.Items.Add(BuildMenuItem(L["OpenFile"], () => OpenEntryFile(entry), entry.CanOpenFile));
        _listMenu.Items.Add(BuildMenuItem(L["CopyDirectLink"], () => CopyText(entry.DirectUrl), !string.IsNullOrWhiteSpace(entry.Url)));
        if (entry.Job != null)
        {
            _listMenu.Items.Add(new Separator());
            _listMenu.Items.Add(BuildMenuItem(L["RemoveFromList"], () => RemoveEntry(entry)));
        }
        _listMenu.PlacementTarget = target;
        _listMenu.IsOpen = true;
    }

    private static MenuItem BuildMenuItem(string header, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = header, IsEnabled = enabled };
        item.Click += (_, _) => action();
        return item;
    }

    // ---------------------------------------------------------------------
    // Actions
    // ---------------------------------------------------------------------

    private void Redownload(DownloadEntry entry)
    {
        _redownload(entry);
        BrowserStatus.Announce(L["Added"]);
    }

    private void RemoveEntry(DownloadEntry entry)
    {
        if (entry.Job == null) return;
        _removeJob(entry);
        _entries.Remove(entry);
        DownloadsList.ItemsSource = null;
        DownloadsList.ItemsSource = _entries;
        ExtraRoots.Clear();
        FolderIndex.Clear();
        BuildTree(_rootFolder, _autoOrganize);
        if (_entries.Count > 0) DownloadsList.SelectedIndex = 0;
        SelectFirstTreeItem();
        BrowserStatus.Announce(L["JobRemoved"]);
    }

    private void OpenEntryFile(DownloadEntry entry)
    {
        if (entry.CanOpenFile)
        {
            try
            {
                Process.Start(new ProcessStartInfo(entry.FilePath) { UseShellExecute = true });
                return;
            }
            catch (Exception ex)
            {
                ErrorLogService.Instance.LogException(ex, "FileSystem", entry.Name, entry.FilePath, L["OpenFileError"]);
            }
        }
        BrowserStatus.Announce(L["OpenFileError"]);
    }

    private void OpenFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            BrowserStatus.Announce(L["OpenFolderError"]);
            return;
        }
        try
        {
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            ErrorLogService.Instance.LogException(ex, "FileSystem", "", folder, L["OpenFolderError"]);
            BrowserStatus.Announce(L["OpenFolderError"]);
        }
    }

    private void CopyText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            Clipboard.SetText(text);
            BrowserStatus.Announce(L["CopyDirectLinkDone"]);
        }
        catch
        {
            BrowserStatus.Announce(L["CopyError"]);
        }
    }

    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        while (source != null)
        {
            if (source is T match) return match;
            source = VisualTreeHelper.GetParent(source);
        }
        return null;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
