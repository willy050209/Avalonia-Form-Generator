using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(AFG.UI.Tests.TestAppBuilder))]

namespace AFG.UI.Tests;

public class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<AFG.Shared.App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false
            })
            .UseSkia()
            .WithInterFont();
}
