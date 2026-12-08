using System.ServiceProcess;
using FileTrace.App.Hosting;

namespace FileTrace.App;

/// <summary>
/// Entry point of FileTrace.exe. The same file is the user interface and, started by the Service Control Manager with
/// <c>--service</c>, the background tracking service. One file means Windows checks one file: there are no separate
/// DLLs or helper programs that Smart App Control could block on their own.
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Contains("--service"))
        {
            ServiceBase.Run(new FileTraceService());
            return 0;
        }
        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}
