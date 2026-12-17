// filepath: src/AFG.Desktop/Program.cs
using System;
using System.Diagnostics.CodeAnalysis;
using AFG.Shared;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace AFG.Desktop;

internal static class Program
{
    [STAThread]
    [ExcludeFromCodeCoverage]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace()
            .AfterSetup(OnAfterSetup);

    internal static void OnAfterSetup(AppBuilder _) =>
        ConfigureDesktopLifetime(Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime);

    internal static void ConfigureDesktopLifetime(IClassicDesktopStyleApplicationLifetime? desktop)
    {
        if (desktop is not null)
        {
            desktop.MainWindow = new MainWindow(desktop.Args is { Length: > 0 } ? desktop.Args[0] : null);
        }
    }
}
