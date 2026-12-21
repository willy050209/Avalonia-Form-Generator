using System.Reflection;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Core.Models.Logic;
using AFG.Shared.Controls;
using AFG.Shared.Models;
using AFG.Shared.ViewModels;
using AFG.Shared.Views;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using FluentAssertions;

namespace AFG.UI.Tests.Shared;

public class ViewsCoverageTests
{
    [AvaloniaFact]
    public void MainView_And_EmbeddedViews_ShouldRenderAndHandleInteractions()
    {
        var mainVm = new MainViewModel();
        var mainView = new MainView { DataContext = mainVm };
        var win = new Window { Width = 1280, Height = 800, Content = mainView };
        win.Show();
        try
        {
            win.Measure(new Size(1280, 800));
            win.Arrange(new Rect(0, 0, 1280, 800));
            Dispatcher.UIThread.RunJobs();

            // Toggle side panels to exercise MainView.UpdateWorkspaceLayout both branches
            mainVm.IsLeftPanelVisible = false;
            mainVm.IsLeftPanelVisible = true;
            mainVm.IsRightPanelVisible = false;
            mainVm.IsRightPanelVisible = true;

            // Populate all InspectorView collections (FormEvents, Bindings, Events, ValidationErrors, LogicParameters) & VisualTree children
            mainVm.Inspector.AddFormEventCommand.Execute(null);

            var items = AFG.Shared.Services.ToolboxService.GetAvailableItems();
            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.Button), 40, 40);
            var btnId = mainVm.Canvas.Document.RootNode.Children.Last(c => c.Type == ControlType.Button).Id;
            mainVm.Canvas.SelectNode(btnId);
            mainVm.Inspector.NodeName = ""; // triggers validation error item
            mainVm.Inspector.AddBindingCommand.Execute(null);
            mainVm.Inspector.AddEventCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            win.Measure(new Size(1280, 800));
            win.Arrange(new Rect(0, 0, 1280, 800));

            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.StackPanel), 200, 40);
            var stkId = mainVm.Canvas.Document.RootNode.Children.Last(c => c.Type == ControlType.StackPanel).Id;
            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.Button), 210, 50, stkId);

            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.PictureBox), 40, 100);
            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.MediaPlayer), 40, 260);
            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.LogicFunction), 300, 40);
            var fnId = AstTreeOperations.Flatten(mainVm.Canvas.Document.RootNode).Last(c => c.Type == ControlType.LogicFunction).Id;
            mainVm.Canvas.SelectNode(fnId);
            mainVm.Inspector.AddLogicParameterCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            win.Measure(new Size(1280, 800));
            win.Arrange(new Rect(0, 0, 1280, 800));

            mainVm.Canvas.AddControlFromToolbox(items.First(i => i.Type == ControlType.DispatcherTimer), 300, 120);
            mainVm.Canvas.SelectNode(btnId);
            Dispatcher.UIThread.RunJobs();
            mainVm.Inspector.SelectForm();
            Dispatcher.UIThread.RunJobs();
            win.UpdateLayout();

            using var rtb = new RenderTargetBitmap(new PixelSize(1280, 800));
            void RenderAllTabs()
            {
                foreach (var tc in FindDescendants<TabControl>(mainView))
                {
                    for (int i = 0; i < tc.ItemCount; i++)
                    {
                        tc.SelectedIndex = i;
                        win.UpdateLayout();
                        Dispatcher.UIThread.RunJobs();
                        rtb.Render(win);
                    }
                }
            }

            RenderAllTabs(); // Form selected tabs (屬性 + 表單事件) + Left VisualTree tab + Center CodePreview tabs
            mainVm.Canvas.SelectNode(btnId);
            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            RenderAllTabs(); // Node selected tabs (外觀/佈局/綁定/事件)
            mainVm.Canvas.SelectNode(fnId);
            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            RenderAllTabs(); // LogicFunction tabs
            mainVm.Inspector.SelectForm();

            // Re-assign DataContext to cover DataContextChanged branch & null DataContext
            mainView.DataContext = null;
            var updateLayout = typeof(MainView).GetMethod("UpdateWorkspaceLayout", BindingFlags.Instance | BindingFlags.NonPublic)!;
            updateLayout.Invoke(mainView, null);
            mainView.DataContext = new MainViewModel();
            Dispatcher.UIThread.RunJobs();
            mainView.DataContext = mainVm;

            // MainView(ctor when DataContext already present)
            var preDcView = new MainView();
            preDcView.DataContext = mainVm;
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact]
    public void CodePreviewView_ShouldColorizeDebounceSwitchDataContextAndCopy()
    {
        var vm = new MainViewModel();
        var view = new CodePreviewView { DataContext = vm, Width = 700, Height = 500 };
        var win = new Window { Width = 720, Height = 520, Content = view };
        win.Show();
        try
        {
            win.Measure(new Size(700, 500));
            win.Arrange(new Rect(0, 0, 700, 500));
            Dispatcher.UIThread.RunJobs();

            vm.Canvas.AddControlFromToolbox(new ToolboxItem("Button", "Basic", ControlType.Button, "Btn"), 20, 20);
            Dispatcher.UIThread.RunJobs();

            // Trigger debounce timer tick via Interval = 1ms + copy empty & detached
            var timer = typeof(CodePreviewView).GetField("_codeDebounceTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(view) as DispatcherTimer;
            timer.Should().NotBeNull();
            timer!.Interval = TimeSpan.FromMilliseconds(1);
            view.SetCode(null!, null!);
            view.SetCode("public class A {}", "public class AViewModel {}");
            vm.Inspector.FormTitle = "ChangedTitleForDebounce";
            Thread.Sleep(20);
            Dispatcher.UIThread.RunJobs();

            // Trigger GeneratedVmCode in OnViewModelPropertyChanged while attached
            vm.Canvas.UpdateFormProperties(vm.Canvas.Document with
            {
                ArchitectureMode = ArchitectureMode.Hybrid,
                ViewModelClassName = "HybridVmPreview"
            });
            Dispatcher.UIThread.RunJobs();

            // Pre-set code when detached with null DataContext then attach to trigger Loaded _currentViewCode & _currentVmCode branches
            var preView = new CodePreviewView();
            preView.SetCode("public class PreLoaded {}", "");
            var onCopyViewDetached = typeof(CodePreviewView).GetMethod("OnCopyViewClicked", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var onCopyVmDetached = typeof(CodePreviewView).GetMethod("OnCopyVmClicked", BindingFlags.Instance | BindingFlags.NonPublic)!;
            onCopyViewDetached.Invoke(preView, [null, new RoutedEventArgs()]);
            onCopyVmDetached.Invoke(preView, [null, new RoutedEventArgs()]);
            var preWin = new Window { Width = 400, Height = 300, Content = preView };
            preWin.Show();
            Dispatcher.UIThread.RunJobs();
            preWin.Close();

            var preViewVm = new CodePreviewView();
            preViewVm.SetCode("", "public class VmOnly {}");
            var preWinVm = new Window { Width = 400, Height = 300, Content = preViewVm };
            preWinVm.Show();
            Dispatcher.UIThread.RunJobs();
            preWinVm.Close();

            // Empty code copy branch
            view.DataContext = null;
            view.SetCode("", "");
            onCopyViewDetached.Invoke(view, [null, new RoutedEventArgs()]);
            onCopyVmDetached.Invoke(view, [null, new RoutedEventArgs()]);

            // Test standalone mode (non-MainViewModel DataContext) for OnCopyViewClicked / OnCopyVmClicked
            view.DataContext = new MainViewModel();
            view.DataContext = null;
            view.SetCode("public class StandaloneView {}", "public class StandaloneVm {}");

            var onCopyView = typeof(CodePreviewView).GetMethod("OnCopyViewClicked", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var onCopyVm = typeof(CodePreviewView).GetMethod("OnCopyVmClicked", BindingFlags.Instance | BindingFlags.NonPublic)!;
            onCopyView.Invoke(view, [null, new RoutedEventArgs()]);
            onCopyVm.Invoke(view, [null, new RoutedEventArgs()]);

            // Also cover early-return when DataContext is MainViewModel
            view.DataContext = vm;
            onCopyView.Invoke(view, [null, new RoutedEventArgs()]);
            onCopyVm.Invoke(view, [null, new RoutedEventArgs()]);
        }
        finally
        {
            win.Close();
        }
    }

    [AvaloniaFact]
    public void ToolboxView_ShouldHandlePointerDragDropAndDoubleTap()
    {
        var mainVm = new MainViewModel();
        var mainView = new MainView { DataContext = mainVm };
        var win = new Window { Width = 1200, Height = 750, Content = mainView };
        win.Show();
        try
        {
            win.Measure(new Size(1200, 750));
            win.Arrange(new Rect(0, 0, 1200, 750));
            Dispatcher.UIThread.RunJobs();

            win.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            var toolboxView = mainView.FindControl<ToolboxView>("LeftToolboxView")
                              ?? FindDescendant<ToolboxView>(mainView);
            var listBox = toolboxView is not null ? FindDescendant<ListBox>(toolboxView) : null;
            if (toolboxView is not null && listBox is not null)
            {
                var firstItem = mainVm.Toolbox.FilteredItems.First();
                var listBoxItem = (listBox.ContainerFromIndex(0) as ListBoxItem) ?? FindDescendant<ListBoxItem>(listBox);
                listBoxItem.Should().NotBeNull();
                listBoxItem!.ApplyTemplate();
                var cp = FindDescendant<Avalonia.Controls.Presenters.ContentPresenter>(listBoxItem);
                cp?.UpdateChild();
                win.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                var childVisual = (Visual?)FindDescendant<TextBlock>(listBoxItem) ?? FindDescendant<Border>(listBoxItem);
                childVisual.Should().NotBeNull();
                var srcVisual = (IInputElement)childVisual!;

                var canvasCtrl = mainView.FindControl<DesignCanvas>("MainDesignCanvas") ?? FindDescendant<DesignCanvas>(mainView)!;
                canvasCtrl.Bounds.Width.Should().BeGreaterThan(0);
                canvasCtrl.Bounds.Height.Should().BeGreaterThan(0);
                var canvasPointInWin = canvasCtrl.TranslatePoint(new Point(20, 20), win)!.Value;
                var leftOutInWin = canvasCtrl.TranslatePoint(new Point(-20, 20), win)!.Value;
                var rightOutInWin = canvasCtrl.TranslatePoint(new Point(canvasCtrl.Bounds.Width + 20, 20), win)!.Value;
                var topOutInWin = canvasCtrl.TranslatePoint(new Point(20, -20), win)!.Value;
                var bottomOutInWin = canvasCtrl.TranslatePoint(new Point(20, canvasCtrl.Bounds.Height + 20), win)!.Value;

                var pointer = new Avalonia.Input.Pointer(1, PointerType.Mouse, true);
                var pressProps = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
                var moveProps = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other);
                var relProps = new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased);

                // 0a. Press & double-tap on non-item header (Expander) -> safely ignored
                var expander = FindDescendant<Expander>(toolboxView);
                if (expander is not null)
                {
                    expander.RaiseEvent(new PointerPressedEventArgs(expander, pointer, win, new Point(10, 10), 0, pressProps, KeyModifiers.None));
                    expander.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, new PointerPressedEventArgs(expander, pointer, win, new Point(10, 10), 0, pressProps, KeyModifiers.None)));
                }

                // 0b. PointerMoved before PointerPressed -> !_isPointerDown early return
                listBox.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, listBox, pointer, win, new Point(10, 10), 0, moveProps, KeyModifiers.None));

                // 1. Drag from Toolbox onto DesignCanvas (pass win as rootVisual with window-space coordinates!)
                var countBeforeDrag = mainVm.Canvas.Document.RootNode.Children.Count;
                srcVisual.RaiseEvent(new PointerPressedEventArgs(srcVisual, pointer, win, new Point(5, 5), 0, pressProps, KeyModifiers.None));
                srcVisual.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, srcVisual, pointer, win, canvasPointInWin, 0, moveProps, KeyModifiers.None));
                srcVisual.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, srcVisual, pointer, win, leftOutInWin, 0, moveProps, KeyModifiers.None));
                srcVisual.RaiseEvent(new PointerReleasedEventArgs(srcVisual, pointer, win, canvasPointInWin, 0, relProps, KeyModifiers.None, MouseButton.Left));
                mainVm.Canvas.Document.RootNode.Children.Count.Should().Be(countBeforeDrag + 1);

                // 2. Simple click without dragging (sets SelectedItem on release)
                srcVisual.RaiseEvent(new PointerPressedEventArgs(srcVisual, pointer, win, new Point(5, 5), 0, pressProps, KeyModifiers.None));
                srcVisual.RaiseEvent(new PointerReleasedEventArgs(srcVisual, pointer, win, new Point(6, 6), 0, relProps, KeyModifiers.None, MouseButton.Left));

                // 3. Drag outside canvas across all 4 boundary edges (left, right, top, bottom)
                foreach (var outPt in new[] { leftOutInWin, rightOutInWin, topOutInWin, bottomOutInWin })
                {
                    srcVisual.RaiseEvent(new PointerPressedEventArgs(srcVisual, pointer, win, new Point(5, 5), 0, pressProps, KeyModifiers.None));
                    srcVisual.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, srcVisual, pointer, win, outPt, 0, moveProps, KeyModifiers.None));
                    srcVisual.RaiseEvent(new PointerReleasedEventArgs(srcVisual, pointer, win, outPt, 0, relProps, KeyModifiers.None, MouseButton.Left));
                }

                // 4. Capture lost while dragging (PointerCaptureLostEvent is Direct on ToolboxView)
                srcVisual.RaiseEvent(new PointerPressedEventArgs(srcVisual, pointer, win, new Point(5, 5), 0, pressProps, KeyModifiers.None));
                srcVisual.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, srcVisual, pointer, win, canvasPointInWin, 0, moveProps, KeyModifiers.None));
                toolboxView.RaiseEvent(new PointerCaptureLostEventArgs(toolboxView, pointer));

                // 5. Double tapped with selected & null item & verify search/clear/expand/collapse UI bindings
                mainVm.Toolbox.SelectedItem = firstItem;
                srcVisual.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, new PointerPressedEventArgs(srcVisual, pointer, toolboxView, new Point(5, 5), 0, pressProps, KeyModifiers.None)));
                mainVm.Toolbox.SelectedItem = null;
                srcVisual.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, new PointerPressedEventArgs(srcVisual, pointer, toolboxView, new Point(5, 5), 0, pressProps, KeyModifiers.None)));

                mainVm.Toolbox.SearchText = "藍牙";
                Dispatcher.UIThread.RunJobs();
                toolboxView.FindControl<Button>("ClearSearchButton")!.IsVisible.Should().BeTrue();
                mainVm.Toolbox.ClearSearchCommand.Execute(null);
                Dispatcher.UIThread.RunJobs();
                mainVm.Toolbox.ExpandAllCommand.Execute(null);
                mainVm.Toolbox.CollapseAllCommand.Execute(null);

                // 6. Standalone ToolboxView (no MainView ancestor -> tests TopLevel NameScope fallback & null canvas)
                var saVm = new ToolboxViewModel();
                var saBox = new ToolboxView { DataContext = saVm, Width = 260, Height = 400 };
                var saWin = new Window { Width = 280, Height = 420, Content = saBox };
                saWin.Show();
                saWin.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                try
                {
                    var saList = FindDescendant<ListBox>(saBox)!;
                    var saItem = (saList.ContainerFromIndex(0) as ListBoxItem) ?? FindDescendant<ListBoxItem>(saList)!;
                    saItem.ApplyTemplate();
                    FindDescendant<Avalonia.Controls.Presenters.ContentPresenter>(saItem)?.UpdateChild();
                    saWin.UpdateLayout();
                    var saChild = (IInputElement)((Visual?)FindDescendant<TextBlock>(saItem) ?? FindDescendant<Border>(saItem)!);
                    saChild.RaiseEvent(new PointerPressedEventArgs(saChild, pointer, saWin, new Point(5, 5), 0, pressProps, KeyModifiers.None));
                    saChild.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, saChild, pointer, saWin, new Point(60, 60), 0, moveProps, KeyModifiers.None));
                    saBox.RaiseEvent(new PointerCaptureLostEventArgs(saBox, pointer));
                    saChild.RaiseEvent(new PointerPressedEventArgs(saChild, pointer, saWin, new Point(5, 5), 0, pressProps, KeyModifiers.None));
                    saChild.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, saChild, pointer, saWin, new Point(60, 60), 0, moveProps, KeyModifiers.None));
                    NameScope.SetNameScope(saWin, new NameScope());
                    saChild.RaiseEvent(new PointerReleasedEventArgs(saChild, pointer, saWin, new Point(60, 60), 0, relProps, KeyModifiers.None, MouseButton.Left));
                    saBox.DataContext = null;
                    saBox.RaiseEvent(new PointerCaptureLostEventArgs(saBox, pointer));
                    saChild.RaiseEvent(new TappedEventArgs(InputElement.DoubleTappedEvent, new PointerPressedEventArgs(saChild, pointer, saWin, new Point(5, 5), 0, pressProps, KeyModifiers.None)));
                }
                finally
                {
                    saWin.Close();
                }
            }
        }
        finally
        {
            win.Close();
        }
    }

    private static List<T> FindDescendants<T>(Visual root) where T : Visual
    {
        var result = new List<T>();
        foreach (var child in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(root))
        {
            if (child is T match) result.Add(match);
            result.AddRange(FindDescendants<T>(child));
        }
        return result;
    }

    private static T? FindDescendant<T>(Visual root) where T : Visual
    {
        foreach (var child in Avalonia.VisualTree.VisualExtensions.GetVisualChildren(root))
        {
            if (child is T match) return match;
            var nested = FindDescendant<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }
}
