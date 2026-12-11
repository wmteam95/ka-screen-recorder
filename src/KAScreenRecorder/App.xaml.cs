using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using KAScreenRecorder.Recording;

namespace KAScreenRecorder;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log.Write("Fatal: " + ev.ExceptionObject);
        base.OnStartup(e);

        // Oldingi safar dastur kutilmaganda yopilgan bo'lsa — ikonka va bildirishnomalarni qaytaramiz
        FocusMode.Restore();

        if (e.Args.Contains("--selftest"))
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var code = await SelfTest.RunAsync();
            Shutdown(code);
            return;
        }

        var w = new MainWindow();
        MainWindow = w;
        w.Show();
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Write("Unhandled: " + e.Exception);
        MessageBox.Show("Kutilmagan xato yuz berdi:\n\n" + e.Exception.Message,
            "KA Screen Recorder", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
