using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using EasyDownload.Services;
using EasyDownload.Views;

namespace EasyDownload;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        TrimOldLogs();
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogException(e.Exception, "DispatcherUnhandledException");
        var closeProgram = ShowExceptionWindow(e.Exception, "DispatcherUnhandledException", allowContinue: true);
        e.Handled = !closeProgram;
        if (closeProgram) Application.Current?.Shutdown(-1);
    }

    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception ?? new Exception("Unhandled non-CLI exception.");
        LogException(exception, "AppDomain.UnhandledException");
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        var remaining = e.Exception.Flatten().InnerExceptions
            .Where(x => x is not OperationCanceledException and not TaskCanceledException)
            .ToArray();
        if (remaining.Length > 0)
            LogException(new AggregateException(remaining), "TaskScheduler.UnobservedTaskException");
    }

    public static string LogDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyDownload", "logs");

    private static void LogException(Exception exception, string source)
    {
        try
        {
            Directory.CreateDirectory(LogDirectory);
            var logPath = Path.Combine(LogDirectory, $"easy-download-{DateTime.Now:yyyy-MM-dd}.log");
            var details = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {source}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(logPath, details);
        }
        catch
        {
        }
    }

    private static void TrimOldLogs()
    {
        try
        {
            if (!Directory.Exists(LogDirectory)) return;
            var cutoff = DateTime.UtcNow.AddDays(-14);
            foreach (var file in Directory.EnumerateFiles(LogDirectory, "*.log"))
                if (File.GetCreationTimeUtc(file) < cutoff) File.Delete(file);
        }
        catch (IOException)
        {
        }
    }

    private static bool ShowExceptionWindow(Exception exception, string source, bool allowContinue = false)
    {
        bool closeProgram = false;
        void Show()
        {
            try
            {
                var window = new ExceptionWindow(exception, source, allowContinue);
                var result = window.ShowDialog();
                closeProgram = allowContinue && result == false;
            }
            catch
            {
                MessageBox.Show(AppLocalization.Instance["UnexpectedErrorReason"], AppLocalization.Instance["UnexpectedErrorTitle"], MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            Show();
        }
        else if (dispatcher.CheckAccess())
        {
            Show();
        }
        else
        {
            dispatcher.Invoke(Show);
        }
        return closeProgram;
    }
}
