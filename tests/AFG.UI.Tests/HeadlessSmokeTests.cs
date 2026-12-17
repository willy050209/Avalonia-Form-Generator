using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FluentAssertions;

namespace AFG.UI.Tests;

public class HeadlessSmokeTests
{
    [AvaloniaFact]
    public void HeadlessWindow_ShouldInitializeAndRender()
    {
        var window = new Window
        {
            Width = 300,
            Height = 200,
            Content = new TextBlock { Text = "Headless OK" }
        };

        window.Show();
        window.IsVisible.Should().BeTrue();
        window.Close();
    }
}
