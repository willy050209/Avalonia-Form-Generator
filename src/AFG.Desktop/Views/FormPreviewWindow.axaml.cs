// filepath: src/AFG.Desktop/Views/FormPreviewWindow.axaml.cs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AFG.Core.Enums;
using AFG.Core.Models.Ast;
using AFG.Shared.Services;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace AFG.Desktop.Views;

public partial class FormPreviewWindow : Window
{
    private FormProjectDefinition? _project;
    private FormDocument? _currentDocument;
    private readonly Stack<FormDocument> _previewHistory = new();

    internal Func<FormPreviewWindow, Task>? TestShowDialogAsync { get; set; }

    public FormPreviewWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// 載入並套用單一表單文件配置與控制項樹。
    /// </summary>
    public void LoadDocument(FormDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        _project = null;
        _previewHistory.Clear();
        _currentDocument = doc;
        UpdatePreviewNavBar();
        ApplyDocumentProperties(doc);
        RebuildControlTree(doc);
    }

    /// <summary>
    /// 重新載入單一表單文件（即時同步最新編輯狀態）。
    /// </summary>
    public void ReloadDocument(FormDocument doc)
    {
        ArgumentNullException.ThrowIfNull(doc);
        _project = null;
        _currentDocument = doc;
        UpdatePreviewNavBar();
        ApplyDocumentProperties(doc);
        RebuildControlTree(doc);
    }

    /// <summary>
    /// 載入多表單專案並顯示起始表單。
    /// </summary>
    public void LoadProject(FormProjectDefinition project)
    {
        ArgumentNullException.ThrowIfNull(project);
        _project = project;
        _previewHistory.Clear();

        var initialDoc = project.Documents.FirstOrDefault(d => string.Equals(d.ViewClassName, project.InitialFormName, StringComparison.OrdinalIgnoreCase))
            ?? project.Documents.FirstOrDefault();
        if (initialDoc is null) return;

        ShowDocumentInPlace(initialDoc);
    }

    /// <summary>
    /// 重新載入多表單專案並保留目前檢視中的表單名稱（若仍存在）。
    /// </summary>
    public void ReloadProject(FormProjectDefinition project)
    {
        ArgumentNullException.ThrowIfNull(project);
        _project = project;

        var activeName = _currentDocument?.ViewClassName ?? project.InitialFormName;
        var targetDoc = project.Documents.FirstOrDefault(d => string.Equals(d.ViewClassName, activeName, StringComparison.OrdinalIgnoreCase))
            ?? project.Documents.FirstOrDefault(d => string.Equals(d.ViewClassName, project.InitialFormName, StringComparison.OrdinalIgnoreCase))
            ?? project.Documents.FirstOrDefault();

        if (targetDoc is null) return;
        ShowDocumentInPlace(targetDoc);
    }

    private void ShowDocumentInPlace(FormDocument doc)
    {
        _currentDocument = doc;
        UpdatePreviewNavBar();
        ApplyDocumentProperties(doc);
        RebuildControlTree(doc);
    }

    private void UpdatePreviewNavBar()
    {
        var isMultiForm = _project is { Documents.Count: > 1 };
        PreviewNavBar.IsVisible = isMultiForm;
        PreviewBackButton.IsEnabled = _previewHistory.Count > 0;
        PreviewFormTitleText.Text = _currentDocument is null
            ? string.Empty
            : $"{_currentDocument.ViewClassName} ({_currentDocument.Title})";
    }

    private void OnPreviewBackClicked(object? sender, RoutedEventArgs e)
    {
        GoBack();
    }

    private void GoBack()
    {
        if (_previewHistory.Count == 0) return;
        var previous = _previewHistory.Pop();
        ShowDocumentInPlace(previous);
    }

    private void HandleNavigation(NavigationActionDefinition nav)
    {
        if (nav.Mode == NavigationMode.GoBack)
        {
            GoBack();
            return;
        }

        if (_project is null || string.IsNullOrWhiteSpace(nav.TargetFormName)) return;

        var targetDoc = _project.Documents.FirstOrDefault(d =>
            string.Equals(d.ViewClassName, nav.TargetFormName, StringComparison.OrdinalIgnoreCase));
        if (targetDoc is null) return;

        switch (nav.Mode)
        {
            case NavigationMode.Navigate:
                if (_currentDocument is not null)
                {
                    _previewHistory.Push(_currentDocument);
                }
                ShowDocumentInPlace(targetDoc);
                break;

            case NavigationMode.ShowWindow:
                var childWindow = new FormPreviewWindow { TestShowDialogAsync = TestShowDialogAsync };
                childWindow.LoadProject(_project with { InitialFormName = targetDoc.ViewClassName });
                childWindow.Show(this);
                break;

            case NavigationMode.ShowDialog:
                var dialogWindow = new FormPreviewWindow { TestShowDialogAsync = TestShowDialogAsync };
                dialogWindow.LoadProject(_project with { InitialFormName = targetDoc.ViewClassName });
                if (TestShowDialogAsync is not null)
                {
                    _ = TestShowDialogAsync(dialogWindow);
                }
                else
                {
                    _ = dialogWindow.ShowDialog(this);
                }
                break;
        }
    }

    private void ApplyDocumentProperties(FormDocument doc)
    {
        Title = $"[即時預覽] {doc.ViewClassName} - {doc.Title}";

        if (doc.CanvasWidth > 0)
        {
            Width = doc.CanvasWidth;
        }
        if (doc.CanvasHeight > 0)
        {
            Height = doc.CanvasHeight;
        }

        if (doc.MinWidth.HasValue && doc.MinWidth.Value > 0)
        {
            MinWidth = doc.MinWidth.Value;
        }
        if (doc.MinHeight.HasValue && doc.MinHeight.Value > 0)
        {
            MinHeight = doc.MinHeight.Value;
        }
        if (doc.MaxWidth.HasValue && doc.MaxWidth.Value > 0)
        {
            MaxWidth = doc.MaxWidth.Value;
        }
        if (doc.MaxHeight.HasValue && doc.MaxHeight.Value > 0)
        {
            MaxHeight = doc.MaxHeight.Value;
        }

        // 同步啟動位置與視窗狀態
        WindowStartupLocation = doc.WindowStartupLocation switch
        {
            AFG.Core.Enums.WindowStartupLocation.CenterScreen => Avalonia.Controls.WindowStartupLocation.CenterScreen,
            AFG.Core.Enums.WindowStartupLocation.CenterOwner => Avalonia.Controls.WindowStartupLocation.CenterOwner,
            _ => Avalonia.Controls.WindowStartupLocation.Manual
        };

        WindowState = doc.WindowState switch
        {
            AFG.Core.Enums.WindowState.Maximized => Avalonia.Controls.WindowState.Maximized,
            AFG.Core.Enums.WindowState.Minimized => Avalonia.Controls.WindowState.Minimized,
            AFG.Core.Enums.WindowState.FullScreen => Avalonia.Controls.WindowState.FullScreen,
            _ => Avalonia.Controls.WindowState.Normal
        };

        // 背景色同步
        if (!string.IsNullOrWhiteSpace(doc.BackgroundColor) && Color.TryParse(doc.BackgroundColor, out var color))
        {
            Background = new SolidColorBrush(color);
        }
        else
        {
            Background = new SolidColorBrush(Color.Parse("#18181B"));
        }
    }

    private void RebuildControlTree(FormDocument doc)
    {
        var runtimeTree = FormRuntimePreviewBuilder.BuildRuntimeControlTree(doc, HandleNavigation);
        PreviewScrollViewer.Content = runtimeTree;
    }
}
