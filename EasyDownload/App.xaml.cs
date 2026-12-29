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
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        HandleException(e.Exception, "DispatcherUnhandledException");
    }

    private static void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var exception = e.ExceptionObject as Exception ?? new Exception("Unhandled non-CLI exception.");
        HandleException(exception, "AppDomain.UnhandledException");
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        HandleException(e.Exception, "TaskScheduler.UnobservedTaskException");
    }

    private static void HandleException(Exception exception, string source)
    {
        LogException(exception, source);
        ShowExceptionWindow(exception, source);
    }

    private static void LogException(Exception exception, string source)
    {
        try
        {
            var logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EasyDownload", "logs");
            Directory.CreateDirectory(logDirectory);
            var logPath = Path.Combine(logDirectory, $"easy-download-{DateTime.Now:yyyy-MM-dd}.log");
            var details = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {source}{Environment.NewLine}{exception}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(logPath, details);
        }
        catch
        {
        }
    }

    private static void ShowExceptionWindow(Exception exception, string source)
    {
        void Show()
        {
            try
            {
                var window = new ExceptionWindow(exception, source);
                window.ShowDialog();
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
            dispatcher.BeginInvoke(new Action(Show));
        }
    }
}
