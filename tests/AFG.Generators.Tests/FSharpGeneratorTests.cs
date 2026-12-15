// filepath: tests/AFG.Generators.Tests/FSharpGeneratorTests.cs
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Generators.FSharp;
using FluentAssertions;
using Xunit;

namespace AFG.Generators.Tests;

/// <summary>
/// 驗證 F# View 與 ViewModel 程式碼生成器正確性。
/// </summary>
public sealed class FSharpGeneratorTests
{
    private readonly FSharpViewGenerator _viewGen = new();
    private readonly FSharpViewModelGenerator _vmGen = new();

    [Fact]
    public void Generate_FSharpView_ShouldProduceValidTypeDefinitionAndControlTree()
    {
        // Arrange
        var doc = new FormDocument
        {
            ViewClassName = "OrderView",
            ViewModelClassName = "OrderViewModel",
            Title = "Order System",
            CanvasWidth = 800,
            CanvasHeight = 600,
            RootNode = new AstNode
            {
                Name = "RootCanvas",
                Type = ControlType.Canvas,
                Children = [
                    new AstNode
                    {
                        Name = "BtnSubmit",
                        Type = ControlType.Button,
                        Content = "Submit Order",
                        CanvasLeft = 100,
                        CanvasTop = 150,
                        Width = 120,
                        Height = 40,
                        Bindings = [new BindingDefinition { TargetProperty = "Content", ViewModelProperty = "SubmitButtonText" }],
                        Events = [new EventMappingDefinition { EventName = "Click", CommandProperty = "SubmitCommand" }]
                    }
                ]
            }
        };

        // Act
        var result = _viewGen.Generate(doc);

        // Assert
        result.Should().NotBeNull();
        result.FileName.Should().Be("OrderView.fs");
        result.Content.Should().Contain("type OrderView() as this =");
        result.Content.Should().Contain("inherit UserControl()");
        result.Content.Should().Contain("let mutable _btnSubmit : Button = null");
        result.Content.Should().Contain("this.Width <- 800");
        result.Content.Should().Contain("this.Height <- 600");
        result.Content.Should().Contain("let rootControl = Canvas()");
        result.Content.Should().Contain("rootControl.Children.Add(rootControl_child1) |> ignore");
        result.Content.Should().Contain("rootControl_child1.Bind(Button.ContentProperty, Binding(\"SubmitButtonText\")) |> ignore");
        result.Content.Should().Contain("rootControl_child1.Bind(Button.CommandProperty, Binding(\"SubmitCommand\")) |> ignore");
    }

    [Fact]
    public void Generate_FSharpViewModel_ShouldProduceObservablePropertiesAndCommands()
    {
        // Arrange
        var doc = new FormDocument
        {
            ViewClassName = "UserView",
            ViewModelClassName = "UserViewModel",
            InjectedServices = [new ServiceDependencyDefinition("IGreetingService")],
            RootNode = new AstNode
            {
                Type = ControlType.Canvas,
                Children = [
                    new AstNode
                    {
                        Type = ControlType.TextBox,
                        Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "UserName" }]
                    },
                    new AstNode
                    {
                        Type = ControlType.Button,
                        Events = [
                            new EventMappingDefinition { EventName = "Click", CommandProperty = "SaveCommand", IsAsync = true }
                        ]
                    }
                ]
            }
        };

        // Act
        var result = _vmGen.Generate(doc);

        // Assert
        result.Should().NotBeNull();
        result.FileName.Should().Be("UserViewModel.fs");
        result.Content.Should().Contain("type UserViewModel(greetingService: IGreetingService) as this =");
        result.Content.Should().Contain("inherit ObservableObject()");
        result.Content.Should().Contain("let mutable _userName : string = \"\"");
        result.Content.Should().Contain("member this.UserName");
        result.Content.Should().Contain("this.SetProperty(&_userName, value) |> ignore");
        result.Content.Should().Contain("member this.SaveCommand = AsyncRelayCommand(fun () -> this.SaveAsync())");
        result.Content.Should().Contain("member private this.SaveAsync() =");
    }

    [Fact]
    public void Generate_FSharpViewAndViewModel_PureMvvmCodeBehindAndNonVisualComponents_ShouldHandleEdgeCases()
    {
        // Arrange: 1. PureMvvm 模式不應宣告或指派未宣告的 Code-Behind 欄位，且正確處理 Border.Child / ScrollViewer.Content / DataGrid / DebugConsole
        var pureMvvmDoc = new FormDocument
        {
            ViewClassName = "MatrixView",
            ViewModelClassName = "MatrixViewModel",
            ArchitectureMode = ArchitectureMode.PureMvvm,
            RootNode = new AstNode
            {
                Id = "root",
                Type = ControlType.Border,
                Children = [
                    new AstNode
                    {
                        Id = "scroller",
                        Name = "MainScroll",
                        Type = ControlType.ScrollViewer,
                        Children = [
                            new AstNode
                            {
                                Id = "grid1",
                                Name = "RowsGrid",
                                Type = ControlType.DataGrid,
                                Bindings = [new BindingDefinition { TargetProperty = "ItemsSource", ViewModelProperty = "Rows" }]
                            },
                            new AstNode
                            {
                                Id = "dbg1",
                                Name = "AppConsole",
                                Type = ControlType.DebugConsole
                            }
                        ]
                    },
                    new AstNode
                    {
                        Id = "timer1",
                        Name = "HeartbeatTimer",
                        Type = ControlType.DispatcherTimer,
                        Interval = 50,
                        Events = [new EventMappingDefinition { EventName = "Tick", CommandProperty = "HeartbeatCommand" }]
                    }
                ]
            }
        };

        // Act
        var pureView = _viewGen.Generate(pureMvvmDoc);
        var pureVm = _vmGen.Generate(pureMvvmDoc);

        // Assert PureMvvm View
        pureView.Content.Should().NotContain("let mutable _mainScroll");
        pureView.Content.Should().NotContain("_mainScroll <- rootControl_child1");
        pureView.Content.Should().Contain("rootControl.Child <-");
        pureView.Content.Should().Contain("Content <-");
        pureView.Content.Should().Contain("DataGrid()");
        pureView.Content.Should().Contain("BorderBrush <- Color.Parse(\"#27272A\") |> SolidColorBrush");
        pureView.Content.Should().NotContain("DispatcherTimer()\r\n        rootControl.Children");

        // Assert PureMvvm ViewModel (Float interval + let command hoisting before do 避免 FS0072)
        pureVm.Content.Should().Contain("TimeSpan.FromMilliseconds(50.0)");
        pureVm.Content.Should().Contain("let _execHeartbeat()");
        pureVm.Content.Should().Contain("let _cmdHeartbeatCommand = AsyncRelayCommand(");
        pureVm.Content.Should().Contain("_heartbeatTimer.Tick.Add(fun e -> (_cmdHeartbeatCommand :> ICommand).Execute(box e))");

        // Arrange: 2. CodeBehind 模式應正確掛載可視與不可視事件與處理器 Stub
        var codeBehindDoc = pureMvvmDoc with { ArchitectureMode = ArchitectureMode.CodeBehind };
        var codeBehindView = _viewGen.Generate(codeBehindDoc);
        codeBehindView.Content.Should().Contain("_heartbeatTimer.Tick.Add(fun e -> this.HeartbeatCommand(_heartbeatTimer, e))");
        codeBehindView.Content.Should().Contain("member private this.HeartbeatCommand(sender: obj, e: EventArgs) =");
    }

    [Fact]
    public void Generate_FSharpViewModel_WithBoundAstInitialValues_ShouldInitializeBackingFieldsFromAst()
    {
        // Arrange
        var doc = new FormDocument
        {
            ViewClassName = "InitValuesView",
            ViewModelClassName = "InitValuesViewModel",
            RootNode = new AstNode
            {
                Type = ControlType.Canvas,
                Children = [
                    new AstNode
                    {
                        Type = ControlType.Button,
                        Content = "Submit",
                        Bindings = [new BindingDefinition { TargetProperty = "Content", ViewModelProperty = "ButtonTitle" }]
                    },
                    new AstNode
                    {
                        Type = ControlType.TextBox,
                        Text = "InitialText",
                        Bindings = [new BindingDefinition { TargetProperty = "Text", ViewModelProperty = "InputText" }]
                    },
                    new AstNode
                    {
                        Type = ControlType.CheckBox,
                        IsChecked = true,
                        Bindings = [new BindingDefinition { TargetProperty = "IsChecked", ViewModelProperty = "IsAgreed" }]
                    },
                    new AstNode
                    {
                        Type = ControlType.Slider,
                        Value = 50,
                        Bindings = [new BindingDefinition { TargetProperty = "Value", ViewModelProperty = "VolumeLevel" }]
                    }
                ]
            }
        };

        // Act
        var vm = _vmGen.Generate(doc);

        // Assert
        vm.Content.Should().Contain("let mutable _buttonTitle : string = \"Submit\"");
        vm.Content.Should().Contain("let mutable _inputText : string = \"InitialText\"");
        vm.Content.Should().Contain("let mutable _isAgreed : bool = true");
        vm.Content.Should().Contain("let mutable _volumeLevel : float = 50.0");
    }
}
