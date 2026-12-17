using System.Collections.Immutable;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Common;
using AFG.Core.Models.Logic;
using AFG.Shared.Controls;
using AFG.Shared.Models;
using AFG.Shared.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using FluentAssertions;
using CoreStretch = AFG.Core.Enums.Stretch;

namespace AFG.UI.Tests.Shared;

public class DesignCanvasCoverageTests
{
    private static AstNode Node(ControlType type) => new() { Type = type };

    private static PointerPressedEventArgs MakePointerPressed(IInputElement src, Point pt, KeyModifiers mods = KeyModifiers.None)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        return new PointerPressedEventArgs(src, pointer, (Visual)src, pt, 0, props, mods);
    }

    private static PointerEventArgs MakePointerMoved(IInputElement src, Point pt, KeyModifiers mods = KeyModifiers.None)
    {
        var pointer = new Avalonia.Input.Pointer(1, PointerType.Mouse, true);
        var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
        return new PointerEventArgs(InputElement.PointerMovedEvent, src, pointer, (Visual)src, pt, 0, props, mods);
    }

    private static PointerReleasedEventArgs MakePointerReleased(IInputElement src, Point pt, KeyModifiers mods = KeyModifiers.None)
    {
        var pointer = new Pointer(1, PointerType.Mouse, true);
        var props = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);
        return new PointerReleasedEventArgs(src, pointer, (Visual)src, pt, 0, props, mods, MouseButton.Left);
    }

    private static KeyEventArgs MakeKeyDown(Key key, KeyModifiers mods = KeyModifiers.None)
        => new() { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = mods };

    [AvaloniaFact]
    public void DesignCanvas_ShouldRenderAllControlsAndPatchElements()
    {
        var canvas = new DesignCanvas { Width = 800, Height = 600 };
        var win = new Window { Width = 820, Height = 620, Content = canvas };
        win.Show();
        try
        {
            // Null ViewModel early-return paths
            canvas.RebuildElements();
            canvas.RaiseEvent(MakePointerPressed(canvas, new Point(10, 10)));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(20, 20)));
            canvas.RaiseEvent(MakeKeyDown(Key.Delete));

            var vm = new CanvasViewModel();
            canvas.ViewModel = vm;

            var pngPath = Path.Combine(Path.GetTempPath(), $"afg_dc_{Guid.NewGuid():N}.png");
            try
            {
                using (var wb = BitmapExtensions.CreateInitializedBitmap(16, 16, Avalonia.Media.Colors.Coral))
                {
#pragma warning disable CS0618
                    wb.Save(pngPath);
#pragma warning restore CS0618
                }

                var richNodes = ImmutableList.Create(
                    Node(ControlType.Button) with
                    {
                        Id = "btn1", Name = "Btn1", Text = "Click", Content = "Go", CanvasLeft = 20, CanvasTop = 20, Width = 100, Height = 36,
                        BorderBrush = "#FF0000", BorderThickness = ThicknessModel.Uniform(2), CornerRadius = CornerRadiusModel.Uniform(4),
                        BoxShadow = new BoxShadowModel(0, 2, 4, 0, "#40000000", false)
                    },
                    Node(ControlType.TextBox) with { Id = "txt1", Name = "Txt1", Text = "hello", Watermark = "hint", CanvasLeft = 140, CanvasTop = 20, Width = 140, Height = 32 },
                    Node(ControlType.TextBlock) with { Id = "lbl1", Name = "Lbl1", Text = "Label", CanvasLeft = 300, CanvasTop = 20, Width = 90, Height = 24 },
                    Node(ControlType.CheckBox) with { Id = "chk1", Name = "Chk1", Content = "Agree", IsChecked = true, CanvasLeft = 410, CanvasTop = 20, Width = 90, Height = 28 },
                    Node(ControlType.RadioButton) with { Id = "rad1", Name = "Rad1", Content = "Opt", IsChecked = false, CanvasLeft = 510, CanvasTop = 20, Width = 90, Height = 28 },
                    Node(ControlType.ComboBox) with { Id = "cbo1", Name = "Cbo1", CanvasLeft = 610, CanvasTop = 20, Width = 120, Height = 32 },
                    Node(ControlType.DatePicker) with { Id = "dtp1", Name = "Dtp1", CanvasLeft = 20, CanvasTop = 70, Width = 160, Height = 32 },
                    Node(ControlType.Slider) with { Id = "sld1", Name = "Sld1", Value = 40, CanvasLeft = 200, CanvasTop = 70, Width = 140, Height = 30 },
                    Node(ControlType.ProgressBar) with { Id = "prg1", Name = "Prg1", Value = 65, CanvasLeft = 360, CanvasTop = 70, Width = 140, Height = 20 },
                    Node(ControlType.PictureBox) with { Id = "pic1", Source = pngPath, Stretch = CoreStretch.Fill, CanvasLeft = 20, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picUniform", Source = pngPath, Stretch = CoreStretch.Uniform, CanvasLeft = 20, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picNone", Source = pngPath, Stretch = CoreStretch.None, CanvasLeft = 20, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picUFill", Source = pngPath, Stretch = CoreStretch.UniformToFill, CanvasLeft = 20, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.Image) with { Id = "img1", InitBitmap = true, BitmapBackgroundColor = "bad-color", CanvasLeft = 110, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picTxt", Text = "TxtOnly", CanvasLeft = 110, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picCnt", Content = "CntOnly", CanvasLeft = 110, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picEmpty", CanvasLeft = 110, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.PictureBox) with { Id = "picBad", Source = "C:\\missing_img_xyz.png", CanvasLeft = 200, CanvasTop = 120, Width = 80, Height = 60 },
                    Node(ControlType.MediaPlayer) with { Id = "mp1", Source = pngPath, CanvasLeft = 290, CanvasTop = 120, Width = 120, Height = 80 },
                    Node(ControlType.Border) with
                    {
                        Id = "brd1", CanvasLeft = 420, CanvasTop = 120, Width = 100, Height = 80,
                        BorderBrush = "#FFFFFF", BorderThickness = ThicknessModel.Uniform(1), CornerRadius = CornerRadiusModel.Uniform(4),
                        BoxShadow = new BoxShadowModel(0, 1, 2, 0, "#40000000", false),
                        Children = [Node(ControlType.Button) with { Id = "brd_c1" }]
                    },
                    Node(ControlType.Border) with
                    {
                        Id = "brdMulti", CanvasLeft = 530, CanvasTop = 120, Width = 100, Height = 80,
                        Children = [Node(ControlType.Button), Node(ControlType.TextBlock)]
                    },
                    Node(ControlType.StackPanel) with
                    {
                        Id = "stkV", CanvasLeft = 20, CanvasTop = 210, Width = 140, Height = 120, Orientation = AFG.Core.Enums.Orientation.Vertical,
                        Children = [Node(ControlType.Button) with { Id = "stkV_1", Height = 30 }, Node(ControlType.Button) with { Id = "stkV_2", Height = 30 }]
                    },
                    Node(ControlType.StackPanel) with
                    {
                        Id = "stkH", CanvasLeft = 170, CanvasTop = 210, Width = 180, Height = 60, Orientation = AFG.Core.Enums.Orientation.Horizontal,
                        Children = [Node(ControlType.Button) with { Id = "stkH_1", Width = 60 }, Node(ControlType.Button) with { Id = "stkH_2", Width = 60 }]
                    },
                    Node(ControlType.Grid) with
                    {
                        Id = "grd1", CanvasLeft = 360, CanvasTop = 210, Width = 140, Height = 100,
                        RowDefinitions = [new GridLengthModel(1, AFG.Core.Enums.GridUnitType.Star)],
                        ColumnDefinitions = [new GridLengthModel(1, AFG.Core.Enums.GridUnitType.Star)],
                        Children = [Node(ControlType.Button) with { Id = "grd_c", GridRow = 1, GridColumn = 1, GridRowSpan = 2, GridColumnSpan = 2 }]
                    },
                    Node(ControlType.Canvas) with { Id = "cvs1", CanvasLeft = 510, CanvasTop = 210, Width = 100, Height = 80, Children = [Node(ControlType.Button)] },
                    Node(ControlType.DockPanel) with { Id = "dck1", CanvasLeft = 20, CanvasTop = 340, Width = 140, Height = 80, Children = [Node(ControlType.Button) with { Dock = DockPosition.Top }] },
                    Node(ControlType.WrapPanel) with { Id = "wrp1", Orientation = AFG.Core.Enums.Orientation.Vertical, CanvasLeft = 170, CanvasTop = 340, Width = 120, Height = 80, Children = [Node(ControlType.Button)] },
                    Node(ControlType.ScrollViewer) with { Id = "scr1", CanvasLeft = 300, CanvasTop = 340, Width = 120, Height = 80, Children = [Node(ControlType.TextBlock)] },
                    Node(ControlType.DispatcherTimer) with { Id = "tmr1", Name = "Timer1", CanvasLeft = 440, CanvasTop = 340, Width = 140, Height = 40 },
                    Node(ControlType.BackgroundWorker) with { Id = "bgw1", Name = "Bgw1", CanvasLeft = 440, CanvasTop = 385, Width = 140, Height = 40 },
                    Node(ControlType.BluetoothClient) with { Id = "ble1", Name = "Ble1", CanvasLeft = 590, CanvasTop = 340, Width = 140, Height = 40 },
                    Node(ControlType.SerialPortService) with { Id = "com1", Name = "Com1", CanvasLeft = 590, CanvasTop = 385, Width = 140, Height = 40 },
                    Node(ControlType.OpenFileDialog) with { Id = "ofd1", Name = "Ofd1", CanvasLeft = 20, CanvasTop = 435, Width = 140, Height = 40 },
                    Node(ControlType.SaveFileDialog) with { Id = "sfd1", Name = "Sfd1", CanvasLeft = 170, CanvasTop = 435, Width = 140, Height = 40 },
                    Node(ControlType.MessageBox) with { Id = "msg1", Name = "Msg1", CanvasLeft = 320, CanvasTop = 435, Width = 140, Height = 40 },
                    Node(ControlType.LogicFunction) with { Id = "fn1", Name = "Fn1", TargetLanguage = TargetLanguage.FSharp, LogicFunction = new LogicFunctionDefinition { Name = "Calc", ReturnType = "int", IsAsync = true }, CanvasLeft = 470, CanvasTop = 435, Width = 160, Height = 50 },
                    Node(ControlType.LogicFunction) with { Id = "fnVb", Name = "FnVb", TargetLanguage = TargetLanguage.VisualBasic, Text = "RunVb", CanvasLeft = 470, CanvasTop = 435, Width = 160, Height = 50 },
                    Node(ControlType.LogicFunction) with { Id = "fnCpp", Name = "FnCpp", TargetLanguage = TargetLanguage.Cpp, CanvasLeft = 470, CanvasTop = 435, Width = 160, Height = 50 },
                    Node(ControlType.LogicFunction) with { Id = "fnCs", Name = "FnCs", TargetLanguage = TargetLanguage.CSharp, CanvasLeft = 470, CanvasTop = 435, Width = 160, Height = 50 },
                    Node(ControlType.DebugConsole) with { Id = "dbg1", Name = "Dbg1", CanvasLeft = 20, CanvasTop = 490, Width = 200, Height = 90 },
                    new AstNode { Id = "unk1", Type = (ControlType)999, CanvasLeft = 230, CanvasTop = 490, AutoSize = true }
                );

                var doc = FormDocument.CreateDefault("RichForm") with
                {
                    BackgroundColor = "#222233",
                    RootNode = Node(ControlType.Canvas) with { Id = "root", Children = richNodes }
                };

                vm.LoadDocument(doc);
                Dispatcher.UIThread.RunJobs();

                // Update properties in-place to exercise TryPatchElements fast path (without changing child count or non-empty containers)
                var simpleDoc = FormDocument.CreateDefault("SimpleForm") with
                {
                    BackgroundColor = "not-a-color",
                    RootNode = Node(ControlType.Canvas) with
                    {
                        Id = "root",
                        Children = [
                            Node(ControlType.TextBox) with { Id = "t1", Text = null, CanvasLeft = 100, CanvasTop = 10, Width = 80, Height = 30 },
                    Node(ControlType.TextBlock) with { Id = "l1", Text = null, CanvasLeft = 190, CanvasTop = 10, Width = 80, Height = 30 },
                    Node(ControlType.CheckBox) with { Id = "c1", Content = null, IsChecked = null, CanvasLeft = 280, CanvasTop = 10, Width = 80, Height = 30 },
                    Node(ControlType.RadioButton) with { Id = "r1", Content = null, IsChecked = null, CanvasLeft = 370, CanvasTop = 10, Width = 80, Height = 30 },
                    Node(ControlType.ComboBox) with { Id = "cboNullW", Width = null, CanvasLeft = 460, CanvasTop = 10, Height = 30 },
                    Node(ControlType.Image) with { Id = "imgInitDefault", InitBitmap = true, BitmapBackgroundColor = null, Width = null, Height = null, CanvasLeft = 110, CanvasTop = 120 },
                    Node(ControlType.LogicFunction) with { Id = "fnNull", LogicFunction = null, TargetLanguage = null, Text = null, CanvasLeft = 470, CanvasTop = 435, Width = 160, Height = 50 },
                    Node(ControlType.DebugConsole) with { Id = "dbgNull", Text = null, CanvasLeft = 20, CanvasTop = 490, Width = 200, Height = 90 },
                    Node(ControlType.WrapPanel) with
                    {
                        Id = "wrpH", Orientation = null, CanvasLeft = 170, CanvasTop = 340, Width = 120, Height = 80,
                        Children = [Node(ControlType.Button) with { Id = "wp1", Height = 30 }, Node(ControlType.Button) with { Id = "wp2", Height = 30 }]
                    },
                    Node(ControlType.Button) with { Id = "b1", Name = "B1", CanvasLeft = 10, CanvasTop = 10, Width = 80, Height = 30 },
                            Node(ControlType.TextBox) with { Id = "t1", Text = "a", CanvasLeft = 100, CanvasTop = 10, Width = 80, Height = 30 },
                            Node(ControlType.TextBlock) with { Id = "l1", Text = "b", CanvasLeft = 190, CanvasTop = 10, Width = 80, Height = 30 },
                            Node(ControlType.CheckBox) with { Id = "c1", Content = "c", IsChecked = true, CanvasLeft = 280, CanvasTop = 10, Width = 80, Height = 30 },
                            Node(ControlType.RadioButton) with { Id = "r1", Content = "r", IsChecked = true, CanvasLeft = 370, CanvasTop = 10, Width = 80, Height = 30 },
                            Node(ControlType.Slider) with { Id = "s1", Value = 20, CanvasLeft = 10, CanvasTop = 60, Width = 80, Height = 30 },
                            Node(ControlType.ProgressBar) with { Id = "p1", Value = 50, CanvasLeft = 100, CanvasTop = 60, Width = 80, Height = 30 },
                            Node(ControlType.DispatcherTimer) with { Id = "d1", Name = "D1", CanvasLeft = 190, CanvasTop = 60, Width = 100, Height = 35 }
                        ]
                    }
                };
                vm.LoadDocument(simpleDoc);
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[0] with { AutoSize = true, Text = "B1b", Content = null });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[1] with { Text = null });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[2] with { Text = null });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[3] with { Content = null, IsChecked = false });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[4] with { Content = null, IsChecked = false });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[5] with { Value = 77 });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[6] with { Value = 88 });
                vm.UpdateNodeProperties(simpleDoc.RootNode.Children[7] with { Name = "D1b" });
                vm.UpdateFormProperties(simpleDoc with { BackgroundColor = null });

                // Load back richDoc to test rendering AdornerOverlay with multi-selection & container selection & guide lines
                vm.LoadDocument(doc);
                vm.SelectNodes(["btn1", "txt1", "stkV_1"]);
                vm.SelectNode("stkV_1");
                vm.ActiveGuideLines.Add(new GuideLine(GuideLineOrientation.Vertical, 50, 0, 400));
                vm.ActiveGuideLines.Add(new GuideLine(GuideLineOrientation.Horizontal, 50, 0, 400));

                win.Measure(new Size(800, 600));
                win.Arrange(new Rect(0, 0, 800, 600));
                using var rtb = new RenderTargetBitmap(new PixelSize(800, 600));
                rtb.Render(canvas);

                // Also select root-level non-container node to draw 8 resize handles & RootNode.Id in SelectedNodeIds
                vm.SelectNodes([vm.Document.RootNode.Id, "btn1"]);
                rtb.Render(canvas);

                // Patch with same count but different ID -> triggers TryPatchElements Tag mismatch (false) -> Rebuild
                vm.LoadDocument(FormDocument.CreateDefault("PatchDiffId") with
                {
                    RootNode = Node(ControlType.Canvas) with { Children = [Node(ControlType.Button) with { Id = "diffA" }] }
                });
                vm.LoadDocument(FormDocument.CreateDefault("PatchDiffId2") with
                {
                    RootNode = Node(ControlType.Canvas) with { Children = [Node(ControlType.Button) with { Id = "diffB" }] }
                });

                // Swap ViewModel to cover OldValue unsubscribe path
                canvas.ViewModel = new CanvasViewModel();
                canvas.ViewModel = vm;
            }
            finally
            {
                if (File.Exists(pngPath)) File.Delete(pngPath);
            }
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact]
    public void DesignCanvas_ShouldHandlePointerInteractionsResizeHandlesKeyboardAndReordering()
    {
        var canvas = new DesignCanvas { Width = 800, Height = 600 };
        var win = new Window { Width = 820, Height = 620, Content = canvas };
        var vm = new CanvasViewModel();
        canvas.ViewModel = vm;

        var doc = FormDocument.CreateDefault("InteractForm") with
        {
            RootNode = Node(ControlType.Canvas) with
            {
                Id = "root",
                Children =
                [
                    Node(ControlType.Button) with { Id = "b1", CanvasLeft = 100, CanvasTop = 100, Width = 100, Height = 40 },
                    Node(ControlType.Button) with { Id = "b2", CanvasLeft = 100, CanvasTop = 100, Width = 100, Height = 40 }, // aligned target
                    Node(ControlType.StackPanel) with
                    {
                        Id = "stkV", CanvasLeft = 300, CanvasTop = 50, Width = 120, Height = 150,
                        Orientation = AFG.Core.Enums.Orientation.Vertical,
                        Children =
                        [
                            Node(ControlType.Button) with { Id = "sv1", Height = 30 },
                            Node(ControlType.Button) with { Id = "sv2", Height = 30 }
                        ]
                    },
                    Node(ControlType.StackPanel) with
                    {
                        Id = "stkH", CanvasLeft = 300, CanvasTop = 250, Width = 200, Height = 50,
                        Orientation = AFG.Core.Enums.Orientation.Horizontal,
                        Children =
                        [
                            Node(ControlType.Button) with { Id = "sh1", Width = 60 },
                            Node(ControlType.Button) with { Id = "sh2", Width = 60 }
                        ]
                    }
                ]
            }
        };
        vm.LoadDocument(doc);
        win.Show();
        win.Measure(new Size(800, 600));
        win.Arrange(new Rect(0, 0, 800, 600));
        Dispatcher.UIThread.RunJobs();

        try
        {
            // 1. Toolbox active drag drop on Press & Release
            vm.ActiveDraggingItem = new ToolboxItem("Button", "Basic", ControlType.Button, "Btn");
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(20, 20)));
            canvas.RaiseEvent(MakePointerPressed(canvas, new Point(20, 20)));
            vm.ActiveDraggingItem = new ToolboxItem("TextBlock", "Basic", ControlType.TextBlock, "Lbl");
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(40, 40)));

            // Re-measure & arrange via UpdateLayout after adding toolbox items so hit testing sees live layout Bounds
            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            // 2. Hit node b1 + drag move + release
            var bNode = AstTreeOperations.FindNodeById(vm.Document.RootNode, "b1")!;
            var rect = canvas.GetNodeBounds(bNode);
            canvas.RaiseEvent(MakePointerPressed(canvas, rect.Center));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(rect.Center.X + 15, rect.Center.Y + 15)));
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(rect.Center.X + 15, rect.Center.Y + 15)));
            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            // 3. Exercise all 8 resize handles on SelectedNode ("b1")
            vm.SelectNode("b1");
            bNode = AstTreeOperations.FindNodeById(vm.Document.RootNode, "b1")!;
            rect = canvas.GetNodeBounds(bNode);
            Point[] handlePts =
            [
                new(rect.X, rect.Y),
                new(rect.X + rect.Width / 2, rect.Y),
                new(rect.Right, rect.Y),
                new(rect.Right, rect.Y + rect.Height / 2),
                new(rect.Right, rect.Bottom),
                new(rect.X + rect.Width / 2, rect.Bottom),
                new(rect.X, rect.Bottom),
                new(rect.X, rect.Y + rect.Height / 2)
            ];
            for (int i = 0; i < 8; i++)
            {
                bNode = AstTreeOperations.FindNodeById(vm.Document.RootNode, "b1")!;
                rect = canvas.GetNodeBounds(bNode);
                var hp = i switch
                {
                    0 => new Point(rect.X, rect.Y),
                    1 => new Point(rect.X + rect.Width / 2, rect.Y),
                    2 => new Point(rect.Right, rect.Y),
                    3 => new Point(rect.Right, rect.Y + rect.Height / 2),
                    4 => new Point(rect.Right, rect.Bottom),
                    5 => new Point(rect.X + rect.Width / 2, rect.Bottom),
                    6 => new Point(rect.X, rect.Bottom),
                    _ => new Point(rect.X, rect.Y + rect.Height / 2)
                };
                canvas.RaiseEvent(MakePointerPressed(canvas, hp));
                canvas.RaiseEvent(MakePointerMoved(canvas, new Point(hp.X + 6, hp.Y + 6)));
                canvas.RaiseEvent(MakePointerReleased(canvas, new Point(hp.X + 6, hp.Y + 6)));
                win.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
            }

            // 4. Rubberband selection on empty area & Ctrl+toggle
            canvas.RaiseEvent(MakePointerPressed(canvas, new Point(5, 5)));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(260, 220)));
            using (var rtb = new RenderTargetBitmap(new PixelSize(800, 600))) { rtb.Render(canvas); }
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(260, 220)));
            canvas.RaiseEvent(MakePointerPressed(canvas, new Point(5, 5), KeyModifiers.Control));
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(5, 5), KeyModifiers.Control));

            // 5. Container drag-reordering vertical & horizontal (middle + past last child)
            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var sv1Bounds = canvas.GetNodeBounds(AstTreeOperations.FindNodeById(vm.Document.RootNode, "sv1")!);
            canvas.RaiseEvent(MakePointerPressed(canvas, sv1Bounds.Center));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(sv1Bounds.Center.X, sv1Bounds.Center.Y - 20)));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(sv1Bounds.Center.X, sv1Bounds.Center.Y + 120)));
            using (var rtb = new RenderTargetBitmap(new PixelSize(800, 600))) { rtb.Render(canvas); }
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(sv1Bounds.Center.X, sv1Bounds.Center.Y + 120)));

            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            var sh2Bounds = canvas.GetNodeBounds(AstTreeOperations.FindNodeById(vm.Document.RootNode, "sh2")!);
            canvas.RaiseEvent(MakePointerPressed(canvas, sh2Bounds.Center));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(sh2Bounds.Center.X - 80, sh2Bounds.Center.Y)));
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(sh2Bounds.Center.X + 80, sh2Bounds.Center.Y)));
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(sh2Bounds.Center.X + 80, sh2Bounds.Center.Y)));

            // 6. Ctrl+Wheel zoom in/out (plus delta.Y == 0 & non-Ctrl)
            var wheelUp = new PointerWheelEventArgs(canvas, new Avalonia.Input.Pointer(1, PointerType.Mouse, true), canvas, new Point(50, 50), 0, new PointerPointProperties(), KeyModifiers.Control, new Vector(0, 1));
            var wheelDown = new PointerWheelEventArgs(canvas, new Avalonia.Input.Pointer(1, PointerType.Mouse, true), canvas, new Point(50, 50), 0, new PointerPointProperties(), KeyModifiers.Control, new Vector(0, -1));
            var wheelZero = new PointerWheelEventArgs(canvas, new Avalonia.Input.Pointer(1, PointerType.Mouse, true), canvas, new Point(50, 50), 0, new PointerPointProperties(), KeyModifiers.Control, new Vector(0, 0));
            var wheelPlain = new PointerWheelEventArgs(canvas, new Avalonia.Input.Pointer(1, PointerType.Mouse, true), canvas, new Point(50, 50), 0, new PointerPointProperties(), KeyModifiers.None, new Vector(0, 1));
            canvas.RaiseEvent(wheelUp);
            canvas.RaiseEvent(wheelDown);
            canvas.RaiseEvent(wheelZero);
            canvas.RaiseEvent(wheelPlain);

            // 7. Keyboard shortcuts (including container-managed child & GridSize == 0 & Key.Back)
            vm.SelectNode("sv1");
            canvas.RaiseEvent(MakeKeyDown(Key.Left));
            vm.SelectNode("b1");
            vm.GridSize = 0;
            canvas.RaiseEvent(MakeKeyDown(Key.Left));
            canvas.RaiseEvent(MakeKeyDown(Key.Right, KeyModifiers.Shift));
            vm.GridSize = 8;
            canvas.RaiseEvent(MakeKeyDown(Key.Up));
            canvas.RaiseEvent(MakeKeyDown(Key.Down, KeyModifiers.Shift));
            canvas.RaiseEvent(MakeKeyDown(Key.C, KeyModifiers.Control));
            canvas.RaiseEvent(MakeKeyDown(Key.V, KeyModifiers.Control));
            canvas.RaiseEvent(MakeKeyDown(Key.Z, KeyModifiers.Control));
            canvas.RaiseEvent(MakeKeyDown(Key.Z, KeyModifiers.Control | KeyModifiers.Shift));
            canvas.RaiseEvent(MakeKeyDown(Key.Y, KeyModifiers.Control));
            canvas.RaiseEvent(MakeKeyDown(Key.Back));
            canvas.RaiseEvent(MakeKeyDown(Key.Delete));

            // Non-dragging PointerMoved & Release/Wheel with null ViewModel & null UpdateCanvasBackground & AdornerOverlay with null ViewModel
            canvas.RaiseEvent(MakePointerMoved(canvas, new Point(10, 10)));
            vm.SelectNode(null);
            canvas.RaiseEvent(MakeKeyDown(Key.Left));
            var updateBg = typeof(DesignCanvas).GetMethod("UpdateCanvasBackground", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            updateBg.Invoke(canvas, [null]);
            canvas.ViewModel = null;
            canvas.RaiseEvent(MakePointerReleased(canvas, new Point(10, 10)));
            canvas.RaiseEvent(wheelUp);
            using (var rtb = new RenderTargetBitmap(new PixelSize(400, 300))) { rtb.Render(canvas); }
        }
        finally
        {
            win.Close();
        }
    }
}
