using System.Collections.Immutable;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using FluentAssertions;

namespace AFG.Core.Tests;

public class CoreCatalogAndModelsCoverageTests
{
    [Fact]
    public void ControlBindingCatalog_AllControlTypesAndProperties_ShouldBeCovered()
    {
        foreach (var ct in Enum.GetValues<ControlType>())
        {
            var props = ControlBindingCatalog.GetSupportedProperties(ct);
            props.Should().NotBeEmpty();
            ControlBindingCatalog.IsPropertySupported(ct, props[0]).Should().BeTrue();
        }

        // Unknown fallback
        ControlBindingCatalog.GetSupportedProperties((ControlType)999).Should().Contain("Text");
        ControlBindingCatalog.IsPropertySupported(ControlType.Button, "").Should().BeFalse();
        ControlBindingCatalog.IsPropertySupported(ControlType.Button, "   ").Should().BeFalse();
        ControlBindingCatalog.IsPropertySupported(ControlType.Button, " text ").Should().BeTrue();

        // Default data types
        ControlBindingCatalog.GetDefaultDataType(" ", ControlType.Button).Should().Be("string");
        ControlBindingCatalog.GetDefaultDataType("CurrentFrame", ControlType.MediaPlayer).Should().Contain("Bitmap?");
        ControlBindingCatalog.GetDefaultDataType("Source", ControlType.MediaPlayer).Should().Be("string");
        ControlBindingCatalog.GetDefaultDataType("Source", ControlType.Image).Should().Contain("IImage?");
        ControlBindingCatalog.GetDefaultDataType("Background", ControlType.Border).Should().Be("string");
        ControlBindingCatalog.GetDefaultDataType("Foreground", ControlType.TextBlock).Should().Be("string");
        ControlBindingCatalog.GetDefaultDataType("BorderBrush", ControlType.Border).Should().Be("string");
        ControlBindingCatalog.GetDefaultDataType("ItemsSource", ControlType.ListBox).Should().Be("ObservableCollection<string>");
        ControlBindingCatalog.GetDefaultDataType("LogEntries", ControlType.DebugConsole).Should().Be("ObservableCollection<LogEntry>");
        ControlBindingCatalog.GetDefaultDataType("SelectedItem", ControlType.ComboBox).Should().Be("string?");
        ControlBindingCatalog.GetDefaultDataType("SelectedDate", ControlType.DatePicker).Should().Be("DateTime?");
        ControlBindingCatalog.GetDefaultDataType("SelectedTime", ControlType.TimePicker).Should().Be("TimeSpan");
        ControlBindingCatalog.GetDefaultDataType("State", ControlType.MediaPlayer).Should().Be("AFG.Core.Enums.MediaState");
        ControlBindingCatalog.GetDefaultDataType("Stretch", ControlType.PictureBox).Should().Be("Avalonia.Media.Stretch");
        ControlBindingCatalog.GetDefaultDataType("SelectedIndex", ControlType.ComboBox).Should().Be("int");
        ControlBindingCatalog.GetDefaultDataType("Value", ControlType.Slider).Should().Be("double");
        ControlBindingCatalog.GetDefaultDataType("IsChecked", ControlType.CheckBox).Should().Be("bool");
        ControlBindingCatalog.GetDefaultDataType("UnknownProp", ControlType.Button).Should().Be("string");

        // Compatible data types
        string[] allProps =
        [
            "", "IsChecked", "IsEnabled", "IsVisible", "AutoPlay", "IsLooping", "WorkerReportsProgress",
            "WorkerSupportsCancellation", "IsBusy", "IsConnected", "IsOpen", "AutoScroll",
            "Value", "Volume", "Opacity", "SpeedRatio", "FontSize", "Width", "Height",
            "SelectedIndex", "MaxLines", "BaudRate", "Interval",
            "Position", "Duration", "SelectedTime", "SelectedDate", "State", "Stretch",
            "CurrentFrame", "Background", "Foreground", "BorderBrush", "ItemsSource", "LogEntries",
            "SelectedItem", "Content", "Text"
        ];
        foreach (var prop in allProps)
        {
            ControlBindingCatalog.GetCompatibleDataTypes(prop, ControlType.Button).Should().NotBeEmpty();
        }
        ControlBindingCatalog.GetCompatibleDataTypes("Source", ControlType.MediaPlayer).Should().Contain("Uri?");
        ControlBindingCatalog.GetCompatibleDataTypes("Source", ControlType.Image).Should().Contain("Avalonia.Media.IImage?");

        // IsDataTypeCompatible across all constraint families
        ControlBindingCatalog.IsDataTypeCompatible("", "string", ControlType.Button).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("Text", "", ControlType.Button).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("CurrentFrame", "global::Avalonia.Media.Imaging.Bitmap?", ControlType.MediaPlayer).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("CurrentFrame", "string", ControlType.MediaPlayer).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("IsChecked", "System.Boolean", ControlType.CheckBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("IsChecked", "int", ControlType.CheckBox).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("Value", "decimal?", ControlType.Slider).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Value", "string", ControlType.Slider).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("Position", "System.TimeSpan?", ControlType.MediaPlayer).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Position", "double", ControlType.MediaPlayer).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("SelectedDate", "DateTimeOffset?", ControlType.DatePicker).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("SelectedDate", "int", ControlType.DatePicker).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("State", "AFG.Core.Enums.MediaState", ControlType.MediaPlayer).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("State", "int", ControlType.MediaPlayer).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("Stretch", "Avalonia.Media.Stretch", ControlType.PictureBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Stretch", "string", ControlType.PictureBox).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("ItemsSource", "ObservableCollection<User.Dto>", ControlType.ListBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("ItemsSource", "List<string>", ControlType.ListBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("ItemsSource", "IEnumerable<int>", ControlType.ListBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("ItemsSource", "ICollection<int>", ControlType.ListBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("ItemsSource", "int", ControlType.ListBox).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("Text", "string?", ControlType.TextBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Text", "DateTime", ControlType.TextBox).Should().BeFalse();
        ControlBindingCatalog.IsDataTypeCompatible("Source", "Avalonia.Media.IImage?", ControlType.Image).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Source", "Uri?", ControlType.MediaPlayer).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Background", "Avalonia.Media.IBrush?", ControlType.Border).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Content", "object?", ControlType.Button).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("Width", "int?", ControlType.Button).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("SelectedIndex", "long", ControlType.ComboBox).Should().BeTrue();
        ControlBindingCatalog.IsDataTypeCompatible("SelectedItem", "object?", ControlType.ComboBox).Should().BeTrue();
    }

    [Fact]
    public void ControlEventCatalog_AllEventsAndParameters_ShouldBeCovered()
    {
        ControlEventCatalog.GetSupportedFormEvents().Should().Contain("Loaded");
        ControlEventCatalog.IsFormEventSupported(null).Should().BeFalse();
        ControlEventCatalog.IsFormEventSupported("  ").Should().BeFalse();
        ControlEventCatalog.IsFormEventSupported(" Loaded ").Should().BeTrue();
        ControlEventCatalog.IsFormEventSupported("NonExistent").Should().BeFalse();

        foreach (var ct in Enum.GetValues<ControlType>())
        {
            var events = ControlEventCatalog.GetSupportedEvents(ct);
            events.Should().NotBeEmpty();
            ControlEventCatalog.GetDefaultEvent(ct).Should().NotBeNullOrWhiteSpace();
            ControlEventCatalog.IsSupported(ct, events[0]).Should().BeTrue();
        }
        ControlEventCatalog.GetSupportedEvents((ControlType)999).Should().Contain("Tapped");
        ControlEventCatalog.IsSupported(ControlType.Button, null).Should().BeFalse();
        ControlEventCatalog.IsSupported(ControlType.Button, "Click").Should().BeTrue();

        string?[] allEvents =
        [
            "Click", "Checked", "Unchecked", "IsCheckedChanged", "Loaded", "Unloaded", "Initialized",
            "SizeChanged", "Tapped", "DoubleTapped", "PointerPressed", "PointerReleased", "PointerMoved",
            "KeyDown", "KeyUp", "TextChanged", "SelectionChanged", "ScrollChanged",
            "SelectedDateChanged", "SelectedTimeChanged", "ValueChanged",
            "DoWork", "ProgressChanged", "RunWorkerCompleted", "DataReceived",
            "Tick", "FileOk", "Confirmed", "Cleared",
            "MediaOpened", "MediaEnded", "StateChanged", "MediaFailed",
            "PositionChanged", "VolumeChanged", "FrameCaptured", "UnknownEvt", null
        ];
        foreach (var evt in allEvents)
        {
            ControlEventCatalog.GetDefaultEventArgsType(evt).Should().NotBeNullOrWhiteSpace();
            ControlEventCatalog.GetDefaultParameters(evt).Should().NotBeEmpty();
            ControlEventCatalog.GetSupportedParameterTypes(evt).Should().NotBeEmpty();
        }

        ControlEventCatalog.GetDefaultParameterName(null).Should().Be("parameter");
        ControlEventCatalog.GetDefaultParameterName("", "item").Should().Be("item");
        ControlEventCatalog.GetDefaultParameterName("RoutedEventArgs").Should().Be("e");
        ControlEventCatalog.GetDefaultParameterName("EventArgs").Should().Be("e");
        ControlEventCatalog.GetDefaultParameterName("object").Should().Be("sender");
        ControlEventCatalog.GetDefaultParameterName("object?").Should().Be("sender");
        ControlEventCatalog.GetDefaultParameterName("Control").Should().Be("sender");
        ControlEventCatalog.GetDefaultParameterName("Control?").Should().Be("sender");
        ControlEventCatalog.GetDefaultParameterName("int", "id").Should().Be("id");
        ControlEventCatalog.GetDefaultParameterName("int", null).Should().Be("parameter");
    }

    [Fact]
    public void LayoutModels_ShouldFormatAndParseAllVariants()
    {
        ThicknessModel.Zero.ToString().Should().Be("0,0,0,0");
        ThicknessModel.Uniform(8).ToString().Should().Be("8,8,8,8");
        ThicknessModel.Symmetric(10, 4).ToString().Should().Be("10,4,10,4");

        CornerRadiusModel.Zero.ToString().Should().Be("0,0,0,0");
        CornerRadiusModel.Uniform(6).ToString().Should().Be("6,6,6,6");

        GridLengthModel.Auto.ToString().Should().Be("Auto");
        GridLengthModel.Star().ToString().Should().Be("*");
        GridLengthModel.Star(2.5).ToString().Should().Be("2.5*");
        GridLengthModel.Pixel(120).ToString().Should().Be("120");
        new GridLengthModel(1, (GridUnitType)99).ToString().Should().Be("Auto");

        BoxShadowModel.Default.ToString().Should().Be("0 4 8 0 #40000000");
        new BoxShadowModel(1, 2, 3, 4, "#FF0000", true).ToString().Should().Be("inset 1 2 3 4 #FF0000");
        BoxShadowModel.Parse(null).Should().BeNull();
        BoxShadowModel.Parse("   ").Should().BeNull();

        var p1 = BoxShadowModel.Parse("inset 1, 2, 3, 4 #11223344");
        p1.Should().Be(new BoxShadowModel(1, 2, 3, 4, "#11223344", true));

        var p2 = BoxShadowModel.Parse("5 rgb(10) ignored");
        p2.Should().Be(new BoxShadowModel(5, 4, 8, 0, "rgb(10)", false));

        var p3 = BoxShadowModel.Parse("#FFFFFF");
        p3.Should().Be(new BoxShadowModel(0, 4, 8, 0, "#FFFFFF", false));
    }

    [Fact]
    public void BindingAndEventDefinitions_ShouldCoverConstructorsParametersAndEquality()
    {
        var b = new BindingDefinition();
        b.TargetProperty.Should().BeEmpty();

        var s = new ServiceDependencyDefinition();
        s.Lifetime.Should().Be("Singleton");

        var ep = new EventParameterDefinition();
        ep.Name.Should().Be("parameter");

        var eEmpty = new EventMappingDefinition();
        eEmpty.GetEffectiveParameters().Should().BeEmpty();

        var p = new EventParameterDefinition("id", "int", "SelectedId", false);
        var eExplicit = new EventMappingDefinition("Click", "RunCommand", Parameters: [p]);
        eExplicit.GetEffectiveParameters().Should().ContainSingle().Which.Should().Be(p);

        var eLegacyProp = new EventMappingDefinition("Click", "RunCommand", CommandParameterProperty: "UserId");
        eLegacyProp.GetEffectiveParameters().Should().ContainSingle().Which.Name.Should().Be("sender");

        var eLegacyPropInt = new EventMappingDefinition("Click", "RunCommand", CommandParameterProperty: "UserId", ParameterType: "int");
        eLegacyPropInt.GetEffectiveParameters().Should().ContainSingle().Which.Name.Should().Be("UserId");

        var eLegacyType = new EventMappingDefinition("Click", "RunCommand", ParameterType: "RoutedEventArgs");
        eLegacyType.GetEffectiveParameters().Should().ContainSingle().Which.Name.Should().Be("e");

        Assert.False(eExplicit.Equals(null));
        Assert.True(eExplicit.Equals(eExplicit));
        eExplicit.Equals(eExplicit with { EventName = "Tapped" }).Should().BeFalse();
        eExplicit.Equals(eExplicit with { Parameters = [new EventParameterDefinition("other", "string")] }).Should().BeFalse();

        var eNullParams = new EventMappingDefinition("Click", "Cmd", Parameters: null);
        var eEmptyParams = new EventMappingDefinition("Click", "Cmd", Parameters: []);
        eNullParams.Equals(eEmptyParams).Should().BeTrue();
        eNullParams.GetHashCode().Should().NotBe(eExplicit.GetHashCode());
        eExplicit.GetHashCode().Should().Be((eExplicit with { Parameters = [p] }).GetHashCode());
    }
}
