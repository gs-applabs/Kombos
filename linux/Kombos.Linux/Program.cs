using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Kombos.Services;

namespace Kombos.Linux;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsLinux()) return 2;
        try { _ = AppPaths.Root; }
        catch (Exception ex) { Console.Error.WriteLine("Private data directory unavailable: " + ex.GetType().Name); return 3; }
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<DesktopApp>().UsePlatformDetect();
}

public sealed class DesktopApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        RequestedThemeVariant = ThemeVariant.Light;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")=="true"&&desktop.Args?.Contains("--workflow-graph-smoke")==true)
            {
                var graph=new LinuxWorkflowGraphWindow(Kombos.Services.Lab.WorkflowTemplates.All.Single(t=>t.Id=="compare-lists"),false);
                graph.RunSmoke();
                graph.Title="Kombos Workflow Graph Smoke";
                desktop.MainWindow=graph;
            }
            else
            {
                var main=new MainWindow();
                desktop.MainWindow=main;
                main.AttachNativeTray(this);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
