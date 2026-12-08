using System;
using System.Threading;
using System.Windows;

namespace LimitTesting;

static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\LimitTesting.SingleInstance", out var isFirstInstance);
        if (!isFirstInstance) return;

        System.Windows.Forms.Application.EnableVisualStyles();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        TrayController? tray = null;

        void Exit()
        {
            tray?.Dispose();
            app.Shutdown();
        }

        app.Startup += (_, _) =>
        {
            var store = new UsageStore(app.Dispatcher);
            tray = new TrayController(store, Exit);
        };
        app.Exit += (_, _) => tray?.Dispose();
        app.Run();
    }
}
