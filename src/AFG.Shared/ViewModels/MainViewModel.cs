// filepath: src/AFG.Shared/ViewModels/MainViewModel.cs
using AFG.Generators.ProjectExport;
using AFG.Shared.History;

namespace AFG.Shared.ViewModels;

/// <summary>
/// 多表單分頁列單一項目 ViewModel。
/// </summary>
public sealed partial class FormTabItemViewModel : ObservableObject
{
    [ObservableProperty]
    private string _viewClassName = "MainFormView";

    [ObservableProperty]
    private string _title = "MainForm";

    [ObservableProperty]
    private bool _isInitialForm;

    [ObservableProperty]
    private bool _isActive;
}

/// <summary>
/// 主介面協調 ViewModel，整合多表單專案管理、工具箱、畫布、視覺樹、屬性檢查器、程式碼生成與專案匯出操作。
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly IFileDialogService? _fileDialogService;
    private readonly IClipboardService? _clipboardService;
    private readonly INotificationService? _notificationService;
    private readonly IPreviewWindowService? _previewWindowService;
    private readonly FormCodeGenerator _codeGenerator = new();
    private readonly ProjectExportService _exportService = new();
    private readonly Dictionary<string, HistoryManager> _formHistories = new(StringComparer.OrdinalIgnoreCase);
    private bool _isSwitchingForm;
    private string? _renameTargetFormName;

    public CanvasViewModel Canvas { get; }
    public ToolboxViewModel Toolbox { get; }
    public VisualTreeViewModel VisualTree { get; }
    public InspectorViewModel Inspector { get; }

    public ObservableCollection<FormTabItemViewModel> FormTabs { get; } = [];

    [ObservableProperty]
    private FormProjectDefinition _project;

    [ObservableProperty]
    private string _activeFormName = "MainFormView";

    [ObservableProperty]
    private string _generatedViewCode = string.Empty;

    [ObservableProperty]
    private string _generatedVmCode = string.Empty;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private int _validationErrorCount;

    [ObservableProperty]
    private bool _isLeftPanelVisible = true;

    [ObservableProperty]
    private bool _isRightPanelVisible = true;

    [ObservableProperty]
    private bool _isCodePanelVisible;

    [ObservableProperty]
    private bool _isCustomResolutionDialogVisible;

    [ObservableProperty]
    private double _customResolutionWidth = 800;

    [ObservableProperty]
    private double _customResolutionHeight = 600;

    [ObservableProperty]
    private bool _isProjectNameDialogVisible;

    [ObservableProperty]
    private string _customProjectNameInput = "MainFormApp";

    [ObservableProperty]
    private bool _isRenameFormDialogVisible;

    [ObservableProperty]
    private string _renameFormInput = string.Empty;

    public MainViewModel(
        IFileDialogService? fileDialogService = null,
        IClipboardService? clipboardService = null,
        INotificationService? notificationService = null,
        IPreviewWindowService? previewWindowService = null)
    {
        _fileDialogService = fileDialogService;
        _clipboardService = clipboardService;
        _notificationService = notificationService;
        _previewWindowService = previewWindowService;

        Canvas = new CanvasViewModel();
        Toolbox = new ToolboxViewModel();
        VisualTree = new VisualTreeViewModel();
        Inspector = new InspectorViewModel(fileDialogService);

        _project = FormProjectDefinition.FromSingleDocument(Canvas.Document);
        _activeFormName = Canvas.Document.ViewClassName;
        _formHistories[_activeFormName] = Canvas.History;

        // 綁定事件連動
        Canvas.DocumentChanged += OnDocumentChanged;
        Canvas.SelectionChanged += OnCanvasSelectionChanged;
        VisualTree.SelectionChanged += OnVisualTreeSelectionChanged;
        Inspector.NodeUpdated += OnInspectorNodeUpdated;
        Inspector.FormUpdated += OnInspectorFormUpdated;
        Toolbox.ItemDoubleClicked += item => Canvas.AddControlFromToolbox(item);
        Toolbox.ItemDragStarted += item => Canvas.ActiveDraggingItem = item;
        Toolbox.ItemDragEnded += () => Canvas.ActiveDraggingItem = null;

        // 初始化
        RefreshFormTabs();
        VisualTree.RebuildFromDocument(Canvas.Document);
        Inspector.LoadDocument(Canvas.Document);
        Inspector.LoadNode(null);
        GeneratePreviewCode();
        ValidateWholeProject();
    }

    private void OnDocumentChanged(FormDocument doc)
    {
        if (!_isSwitchingForm)
        {
            SyncActiveDocumentToProject(doc);
            RefreshFormTabs();
        }

        VisualTree.RebuildFromDocument(doc);
        Inspector.LoadDocument(doc);
        GeneratePreviewCode();
        ValidateWholeProject();
        _previewWindowService?.UpdateFormPreview(Project);
    }

    private void OnCanvasSelectionChanged(AstNode? node)
    {
        VisualTree.SyncSelection(node?.Id);
        if (node is null || (Canvas.Document is not null && node.Id == Canvas.Document.RootNode.Id))
        {
            Inspector.LoadDocument(Canvas.Document);
            Inspector.LoadNode(null);
        }
        else
        {
            var parentNode = Canvas.Document is not null
                ? AstTreeOperations.FindParentNode(Canvas.Document.RootNode, node.Id)
                : null;
            Inspector.LoadNode(node, parentNode);
        }
    }

    private void OnVisualTreeSelectionChanged(string? nodeId)
    {
        Canvas.SelectNode(nodeId);
    }

    private void OnInspectorNodeUpdated(AstNode node)
    {
        Canvas.UpdateNodeProperties(node);
        SyncActiveDocumentToProject(Canvas.Document);
        ValidateWholeProject();
        _previewWindowService?.UpdateFormPreview(Project);
    }

    private void OnInspectorFormUpdated(FormDocument doc)
    {
        if (!_isSwitchingForm &&
            !string.IsNullOrWhiteSpace(doc.ViewClassName) &&
            !string.Equals(doc.ViewClassName, ActiveFormName, StringComparison.Ordinal))
        {
            var oldName = ActiveFormName;
            var newName = doc.ViewClassName.Trim();
            var docWithOldName = doc with { ViewClassName = oldName };
            Canvas.UpdateFormProperties(docWithOldName);
            SyncActiveDocumentToProject(Canvas.Document);
            if (!RenameForm(oldName, newName))
            {
                Inspector.LoadDocument(Canvas.Document);
            }
            return;
        }

        Canvas.UpdateFormProperties(doc);
        SyncActiveDocumentToProject(Canvas.Document);
        RefreshFormTabs();
        ValidateWholeProject();
        _previewWindowService?.UpdateFormPreview(Project);
    }

    private void SyncActiveDocumentToProject(FormDocument doc)
    {
        var idx = Project.Documents.FindIndex(d => string.Equals(d.ViewClassName, ActiveFormName, StringComparison.OrdinalIgnoreCase));
        var updatedDocs = idx >= 0
            ? Project.Documents.SetItem(idx, doc)
            : Project.Documents.Add(doc);

        var updatedProjectName = !string.IsNullOrWhiteSpace(doc.ProjectName) ? doc.ProjectName : Project.ProjectName;
        var updatedRootNs = !string.IsNullOrWhiteSpace(doc.RootNamespace) ? doc.RootNamespace : Project.RootNamespace;

        Project = Project with
        {
            ProjectName = updatedProjectName,
            RootNamespace = updatedRootNs,
            Documents = updatedDocs
        };
    }

    private void RefreshFormTabs()
    {
        var names = Project.Documents.Select(d => d.ViewClassName).ToList();
        Inspector.UpdateAvailableFormNames(names);

        FormTabs.Clear();
        foreach (var doc in Project.Documents)
        {
            FormTabs.Add(new FormTabItemViewModel
            {
                ViewClassName = doc.ViewClassName,
                Title = string.IsNullOrWhiteSpace(doc.Title) ? doc.ViewClassName : doc.Title,
                IsInitialForm = string.Equals(doc.ViewClassName, Project.InitialFormName, StringComparison.OrdinalIgnoreCase),
                IsActive = string.Equals(doc.ViewClassName, ActiveFormName, StringComparison.OrdinalIgnoreCase)
            });
        }
    }

    private void ValidateWholeProject()
    {
        var validation = AstValidator.ValidateProject(Project);
        ValidationErrorCount = validation.Errors.Count;
    }

    /// <summary>
    /// 載入整份多表單專案並為每張表單建立獨立 Undo/Redo 堆疊。
    /// </summary>
    public void LoadProject(FormProjectDefinition project)
    {
        ArgumentNullException.ThrowIfNull(project);

        var normalizedDocs = project.Documents.Count > 0
            ? project.Documents
            : [FormDocument.CreateDefault()];

        var initialDoc = normalizedDocs.FirstOrDefault(d => string.Equals(d.ViewClassName, project.InitialFormName, StringComparison.OrdinalIgnoreCase))
            ?? normalizedDocs[0];

        Project = project with
        {
            Documents = normalizedDocs,
            InitialFormName = initialDoc.ViewClassName
        };

        _formHistories.Clear();
        foreach (var doc in Project.Documents)
        {
            _formHistories[doc.ViewClassName] = new HistoryManager();
        }

        _isSwitchingForm = true;
        try
        {
            ActiveFormName = initialDoc.ViewClassName;
            Canvas.SwitchDocument(initialDoc, _formHistories[initialDoc.ViewClassName]);
        }
        finally
        {
            _isSwitchingForm = false;
        }

        RefreshFormTabs();
        ValidateWholeProject();
        _previewWindowService?.UpdateFormPreview(Project);
    }

    [RelayCommand]
    private void AddForm()
    {
        SyncActiveDocumentToProject(Canvas.Document);

        var index = 2;
        string candidate;
        do
        {
            candidate = $"Form{index}View";
            index++;
        }
        while (Project.Documents.Any(d => string.Equals(d.ViewClassName, candidate, StringComparison.OrdinalIgnoreCase)));

        var newDoc = FormDocument.CreateDefault(candidate) with
        {
            ViewModelClassName = $"{candidate}Model",
            Title = candidate.EndsWith("View", StringComparison.OrdinalIgnoreCase) ? candidate[..^4] : candidate,
            ProjectName = Project.ProjectName,
            RootNamespace = Project.RootNamespace,
            TargetLanguage = Project.TargetLanguage,
            ArchitectureMode = Canvas.Document.ArchitectureMode,
            CanvasWidth = Canvas.Document.CanvasWidth,
            CanvasHeight = Canvas.Document.CanvasHeight
        };

        Project = Project with { Documents = Project.Documents.Add(newDoc) };
        _formHistories[candidate] = new HistoryManager();
        SwitchForm(candidate);
        _notificationService?.Show("新增表單", $"已建立表單「{candidate}」。");
    }

    [RelayCommand]
    private void DuplicateForm(string? formName)
    {
        SyncActiveDocumentToProject(Canvas.Document);
        var sourceName = string.IsNullOrWhiteSpace(formName) ? ActiveFormName : formName;
        var sourceDoc = Project.Documents.FirstOrDefault(d => string.Equals(d.ViewClassName, sourceName, StringComparison.OrdinalIgnoreCase));
        if (sourceDoc is null) return;

        var baseStem = sourceDoc.ViewClassName.EndsWith("View", StringComparison.OrdinalIgnoreCase)
            ? sourceDoc.ViewClassName[..^4]
            : sourceDoc.ViewClassName;

        var index = 1;
        string candidate;
        do
        {
            candidate = index == 1 ? $"{baseStem}CopyView" : $"{baseStem}Copy{index}View";
            index++;
        }
        while (Project.Documents.Any(d => string.Equals(d.ViewClassName, candidate, StringComparison.OrdinalIgnoreCase)));

        var clonedDoc = sourceDoc with
        {
            ViewClassName = candidate,
            ViewModelClassName = $"{candidate}Model",
            Title = $"{sourceDoc.Title} (副本)",
            RootNode = AstTreeOperations.CloneSubtree(sourceDoc.RootNode, offset: 0)
        };

        Project = Project with { Documents = Project.Documents.Add(clonedDoc) };
        _formHistories[candidate] = new HistoryManager();
        SwitchForm(candidate);
        _notificationService?.Show("複製表單", $"已從「{sourceName}」複製建立「{candidate}」。");
    }

    [RelayCommand]
    private void DeleteForm(string? formName)
    {
        var targetName = string.IsNullOrWhiteSpace(formName) ? ActiveFormName : formName;
        if (Project.Documents.Count <= 1)
        {
            _notificationService?.Show("無法刪除", "專案至少必須保留一張表單。", isError: true);
            return;
        }

        var idx = Project.Documents.FindIndex(d => string.Equals(d.ViewClassName, targetName, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) return;

        SyncActiveDocumentToProject(Canvas.Document);
        var remaining = Project.Documents.RemoveAt(idx);
        _formHistories.Remove(targetName);

        var nextInitial = string.Equals(Project.InitialFormName, targetName, StringComparison.OrdinalIgnoreCase)
            ? remaining[0].ViewClassName
            : Project.InitialFormName;

        Project = Project with
        {
            Documents = remaining,
            InitialFormName = nextInitial
        };

        if (string.Equals(ActiveFormName, targetName, StringComparison.OrdinalIgnoreCase))
        {
            var nextActive = remaining.FirstOrDefault(d => string.Equals(d.ViewClassName, nextInitial, StringComparison.OrdinalIgnoreCase))
                ?? remaining[0];
            if (!_formHistories.TryGetValue(nextActive.ViewClassName, out var nextHistory))
            {
                nextHistory = new HistoryManager();
                _formHistories[nextActive.ViewClassName] = nextHistory;
            }

            _isSwitchingForm = true;
            try
            {
                ActiveFormName = nextActive.ViewClassName;
                Canvas.SwitchDocument(nextActive, nextHistory);
            }
            finally
            {
                _isSwitchingForm = false;
            }
        }

        RefreshFormTabs();
        ValidateWholeProject();
        _previewWindowService?.UpdateFormPreview(Project);
    }

    [RelayCommand]
    private void SetInitialForm(string? formName)
    {
        var targetName = string.IsNullOrWhiteSpace(formName) ? ActiveFormName : formName;
        var target = Project.Documents.FirstOrDefault(d => string.Equals(d.ViewClassName, targetName, StringComparison.OrdinalIgnoreCase));
        if (target is null) return;

        Project = Project with { InitialFormName = target.ViewClassName };
        RefreshFormTabs();
        ValidateWholeProject();
        _previewWindowService?.UpdateFormPreview(Project);
    }

    [RelayCommand]
    private void SwitchForm(string? formName)
    {
        if (string.IsNullOrWhiteSpace(formName) ||
            string.Equals(formName, ActiveFormName, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        SyncActiveDocumentToProject(Canvas.Document);
        var target = Project.Documents.FirstOrDefault(d => string.Equals(d.ViewClassName, formName, StringComparison.OrdinalIgnoreCase));
        if (target is null) return;

        if (!_formHistories.TryGetValue(target.ViewClassName, out var history))
        {
            history = new HistoryManager();
            _formHistories[target.ViewClassName] = history;
        }

        _isSwitchingForm = true;
        try
        {
            ActiveFormName = target.ViewClassName;
            Canvas.SwitchDocument(target, history);
        }
        finally
        {
            _isSwitchingForm = false;
        }

        RefreshFormTabs();
        ValidateWholeProject();
    }

    [RelayCommand]
    private void OpenRenameFormDialog(string? formName)
    {
        var targetName = string.IsNullOrWhiteSpace(formName) ? ActiveFormName : formName;
        if (!Project.Documents.Any(d => string.Equals(d.ViewClassName, targetName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        _renameTargetFormName = targetName;
        RenameFormInput = targetName;
        IsRenameFormDialogVisible = true;
    }

    [RelayCommand]
    private void ApplyRenameForm()
    {
        var oldName = _renameTargetFormName ?? ActiveFormName;
        if (RenameForm(oldName, RenameFormInput))
        {
            IsRenameFormDialogVisible = false;
            _renameTargetFormName = null;
        }
    }

    [RelayCommand]
    private void CloseRenameFormDialog()
    {
        IsRenameFormDialogVisible = false;
        _renameTargetFormName = null;
    }

    /// <summary>
    /// 重構式重新命名表單，同步更新 View/ViewModel 類別名稱、歷史堆疊字典鍵、起始表單與所有跨表單導覽事件。
    /// </summary>
    public bool RenameForm(string oldName, string newName)
    {
        if (string.IsNullOrWhiteSpace(oldName) || string.IsNullOrWhiteSpace(newName))
        {
            return false;
        }

        var trimmedNew = newName.Trim();
        if (!AstValidator.IsValidCSharpIdentifier(trimmedNew))
        {
            _notificationService?.Show("名稱無效", $"表單名稱「{trimmedNew}」不是合法的識別碼。", isError: true);
            return false;
        }

        if (string.Equals(oldName, trimmedNew, StringComparison.Ordinal))
        {
            return true;
        }

        var targetIdx = Project.Documents.FindIndex(d => string.Equals(d.ViewClassName, oldName, StringComparison.OrdinalIgnoreCase));
        if (targetIdx < 0)
        {
            return false;
        }

        var collision = Project.Documents.Where((_, i) => i != targetIdx)
            .Any(d => string.Equals(d.ViewClassName, trimmedNew, StringComparison.OrdinalIgnoreCase));
        if (collision)
        {
            _notificationService?.Show("名稱重複", $"專案中已存在名為「{trimmedNew}」的表單。", isError: true);
            return false;
        }

        var oldDoc = Project.Documents[targetIdx];
        var newVmName = $"{trimmedNew}Model";

        var updatedDocs = Project.Documents.Select(doc =>
        {
            var isRenamed = string.Equals(doc.ViewClassName, oldDoc.ViewClassName, StringComparison.OrdinalIgnoreCase);
            var updatedDoc = isRenamed
                ? doc with { ViewClassName = trimmedNew, ViewModelClassName = newVmName }
                : doc;

            var updatedFormEvents = updatedDoc.Events
                .Select(evt => RewriteNavigationTarget(evt, oldDoc.ViewClassName, trimmedNew))
                .ToImmutableList();

            var updatedRoot = RewriteNodeNavigationTargets(updatedDoc.RootNode, oldDoc.ViewClassName, trimmedNew);
            return updatedDoc with { Events = updatedFormEvents, RootNode = updatedRoot };
        }).ToImmutableList();

        if (_formHistories.Remove(oldDoc.ViewClassName, out var existingHistory))
        {
            _formHistories[trimmedNew] = existingHistory;
        }
        else if (!_formHistories.ContainsKey(trimmedNew))
        {
            _formHistories[trimmedNew] = new HistoryManager();
        }

        var newInitial = string.Equals(Project.InitialFormName, oldDoc.ViewClassName, StringComparison.OrdinalIgnoreCase)
            ? trimmedNew
            : Project.InitialFormName;

        Project = Project with
        {
            Documents = updatedDocs,
            InitialFormName = newInitial
        };

        if (string.Equals(ActiveFormName, oldDoc.ViewClassName, StringComparison.OrdinalIgnoreCase))
        {
            var renamedActive = Project.Documents.First(d => string.Equals(d.ViewClassName, trimmedNew, StringComparison.Ordinal));
            _isSwitchingForm = true;
            try
            {
                ActiveFormName = trimmedNew;
                Canvas.SwitchDocument(renamedActive, _formHistories[trimmedNew]);
            }
            finally
            {
                _isSwitchingForm = false;
            }
        }

        RefreshFormTabs();
        ValidateWholeProject();
        GeneratePreviewCode();
        _previewWindowService?.UpdateFormPreview(Project);
        return true;
    }

    private static EventMappingDefinition RewriteNavigationTarget(EventMappingDefinition evt, string oldName, string newName)
    {
        if (evt.Navigation is not null &&
            string.Equals(evt.Navigation.TargetFormName, oldName, StringComparison.OrdinalIgnoreCase))
        {
            return evt with { Navigation = evt.Navigation with { TargetFormName = newName } };
        }
        return evt;
    }

    private static AstNode RewriteNodeNavigationTargets(AstNode node, string oldName, string newName)
    {
        var updatedEvents = node.Events
            .Select(evt => RewriteNavigationTarget(evt, oldName, newName))
            .ToImmutableList();
        var updatedChildren = node.Children
            .Select(child => RewriteNodeNavigationTargets(child, oldName, newName))
            .ToImmutableList();
        return node with { Events = updatedEvents, Children = updatedChildren };
    }

    [RelayCommand]
    private void ToggleLeftPanel() => IsLeftPanelVisible = !IsLeftPanelVisible;

    [RelayCommand]
    private void ToggleRightPanel() => IsRightPanelVisible = !IsRightPanelVisible;

    [RelayCommand]
    private void ToggleCodePanel() => IsCodePanelVisible = !IsCodePanelVisible;

    [RelayCommand]
    private void OpenCustomResolutionDialog()
    {
        CustomResolutionWidth = Canvas.CanvasWidth;
        CustomResolutionHeight = Canvas.CanvasHeight;
        IsCustomResolutionDialogVisible = true;
    }

    [RelayCommand]
    private void ApplyCustomResolution()
    {
        Canvas.CanvasWidth = CustomResolutionWidth;
        Canvas.CanvasHeight = CustomResolutionHeight;
        IsCustomResolutionDialogVisible = false;
    }

    [RelayCommand]
    private void CloseCustomResolutionDialog() => IsCustomResolutionDialogVisible = false;

    [RelayCommand]
    private void OpenProjectNameDialog()
    {
        CustomProjectNameInput = Canvas.ExportProjectName;
        IsProjectNameDialogVisible = true;
    }

    [RelayCommand]
    private void ApplyProjectName()
    {
        if (!string.IsNullOrWhiteSpace(CustomProjectNameInput))
        {
            Canvas.ExportProjectName = CustomProjectNameInput.Trim();
            Project = Project with { ProjectName = Canvas.ExportProjectName };
        }
        IsProjectNameDialogVisible = false;
    }

    [RelayCommand]
    private void CloseProjectNameDialog() => IsProjectNameDialogVisible = false;

    [RelayCommand]
    private void NewDocument()
    {
        LoadProject(FormProjectDefinition.FromSingleDocument(FormDocument.CreateDefault()));
        _notificationService?.Show("新表單", "已成功建立新表單畫布。");
    }

    [RelayCommand]
    private async Task OpenDocumentAsync()
    {
        if (_fileDialogService is null) return;

        var path = await _fileDialogService.OpenFileDialogAsync("開啟表單設計檔");
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

        try
        {
            var json = await File.ReadAllTextAsync(path);
            var project = AfgSerializer.DeserializeProject(json);
            LoadProject(project);
            _notificationService?.Show("開啟成功", $"已成功載入 {System.IO.Path.GetFileName(path)}");
        }
        catch (System.Text.Json.JsonException jex)
        {
            _notificationService?.Show("檔案損毀", $"表單 JSON 格式錯誤 (行 {jex.LineNumber}, 欄 {jex.BytePositionInLine}):\n{jex.Message}", isError: true);
        }
        catch (Exception ex)
        {
            _notificationService?.Show("開啟失敗", $"讀取表單失敗: {ex.Message}", isError: true);
        }
    }

    [RelayCommand]
    private async Task SaveDocumentAsync()
    {
        if (_fileDialogService is null) return;

        SyncActiveDocumentToProject(Canvas.Document);
        var defaultFileName = Project.Documents.Count > 1
            ? $"{Project.ProjectName}.afg.json"
            : $"{Canvas.Document.ViewClassName}.afg.json";

        var path = await _fileDialogService.SaveFileDialogAsync(
            "儲存表單設計檔",
            defaultFileName,
            "afg.json",
            "AFG 表單模型");

        if (string.IsNullOrEmpty(path)) return;

        try
        {
            var json = Project.Documents.Count > 1
                ? AfgSerializer.SerializeProject(Project)
                : AfgSerializer.SerializeDocument(Canvas.Document);
            await File.WriteAllTextAsync(path, json);
            _notificationService?.Show("儲存成功", $"已儲存至 {path}");
        }
        catch (Exception ex)
        {
            _notificationService?.Show("儲存失敗", ex.Message, isError: true);
        }
    }

    [RelayCommand]
    private async Task ExportFullProjectAsync()
    {
        if (_fileDialogService is null) return;

        var folder = await _fileDialogService.OpenFolderDialogAsync("選擇專案匯出資料夾");
        if (string.IsNullOrEmpty(folder)) return;

        try
        {
            SyncActiveDocumentToProject(Canvas.Document);
            var options = new ProjectExportOptions(
                IncludeMobileProject: Canvas.IncludeMobileProject,
                IncludeLicense: Canvas.IncludeLicense,
                CustomProjectName: Canvas.ExportProjectName);
            await _exportService.ExportMultiFormToFolderAsync(Project, folder, options);
            _notificationService?.Show("匯出成功", $"已成功將完整 Avalonia 跨平台專案「{Canvas.ExportProjectName}」匯出至 {folder}");
        }
        catch (Exception ex)
        {
            _notificationService?.Show("匯出失敗", ex.Message, isError: true);
        }
    }

    [RelayCommand]
    private void Undo() => Canvas.Undo();

    [RelayCommand]
    private void Redo() => Canvas.Redo();

    [RelayCommand]
    private void CopyNodes() => Canvas.CopySelectedNodes();

    [RelayCommand]
    private void PasteNodes() => Canvas.PasteNodes();

    [RelayCommand]
    private void AlignLeft() => Canvas.AlignSelectedNodes(NodeAlignmentType.AlignLeft);

    [RelayCommand]
    private void AlignCenter() => Canvas.AlignSelectedNodes(NodeAlignmentType.AlignHorizontalCenter);

    [RelayCommand]
    private void AlignRight() => Canvas.AlignSelectedNodes(NodeAlignmentType.AlignRight);

    [RelayCommand]
    private void AlignTop() => Canvas.AlignSelectedNodes(NodeAlignmentType.AlignTop);

    [RelayCommand]
    private void AlignMiddle() => Canvas.AlignSelectedNodes(NodeAlignmentType.AlignVerticalCenter);

    [RelayCommand]
    private void AlignBottom() => Canvas.AlignSelectedNodes(NodeAlignmentType.AlignBottom);

    [RelayCommand]
    private void DistributeHorizontal() => Canvas.DistributeSelectedNodes(horizontal: true);

    [RelayCommand]
    private void DistributeVertical() => Canvas.DistributeSelectedNodes(horizontal: false);

    [RelayCommand]
    private void AddSelectedToolboxItem()
    {
        if (Toolbox.SelectedItem is not null)
        {
            Canvas.AddControlFromToolbox(Toolbox.SelectedItem);
        }
    }

    [RelayCommand]
    private void DeleteSelectedNode()
    {
        Canvas.DeleteSelectedNodes();
    }

    [RelayCommand]
    public void GeneratePreviewCode()
    {
        try
        {
            if (Canvas.SelectedNode is not null && Canvas.SelectedNode.Type == ControlType.LogicFunction)
            {
                var selectedNode = Canvas.SelectedNode;
                var services = AFG.Core.Models.Logic.LogicServiceAggregator.AggregateFromNodes([selectedNode], Canvas.Document.RootNamespace, Canvas.Document.TargetLanguage);
                if (services.Count > 0)
                {
                    var s = services[0];
                    switch (s.Language)
                    {
                        case TargetLanguage.CSharp:
                            var (csIface, csImpl) = AFG.Generators.Logic.CSharpLogicGenerator.Generate(s);
                            GeneratedViewCode = $"// === 介面原型 ({csIface.FileName}) ===\n\n{csIface.Content}";
                            GeneratedVmCode = $"// === 實作原型 ({csImpl.FileName}) ===\n\n{csImpl.Content}";
                            return;
                        case TargetLanguage.FSharp:
                            var fsFile = AFG.Generators.Logic.FSharpLogicGenerator.Generate(s);
                            GeneratedViewCode = $"// === F# 模組/介面原型 ({fsFile.FileName}) ===\n\n{fsFile.Content}";
                            GeneratedVmCode = "// F# 業務邏輯模組已生成於上方檔案。\n// 支援由 C# / VB / F# 專案跨語言直接調用。";
                            return;
                        case TargetLanguage.VisualBasic:
                            var (vbIface, vbImpl) = AFG.Generators.Logic.VisualBasicLogicGenerator.Generate(s);
                            GeneratedViewCode = $"' === 介面原型 ({vbIface.FileName}) ===\n\n{vbIface.Content}";
                            GeneratedVmCode = $"' === 實作原型 ({vbImpl.FileName}) ===\n\n{vbImpl.Content}";
                            return;
                        case TargetLanguage.Cpp:
                            var (h, cpp, _) = AFG.Generators.Logic.CppLogicGenerator.GenerateNative(s, s.ServiceName);
                            var bridge = AFG.Generators.Logic.CppLogicGenerator.GenerateCSharpBridge(s, s.ServiceName);
                            GeneratedViewCode = $"// === C++ 標頭檔 ({h.FileName}) ===\n\n{h.Content}\n\n// === C++ 實作檔 ({cpp.FileName}) ===\n\n{cpp.Content}";
                            GeneratedVmCode = $"// === C# DllImport P/Invoke Bridge ({bridge.FileName}) ===\n\n{bridge.Content}";
                            return;
                    }
                }
            }

            var result = _codeGenerator.GenerateAll(Canvas.Document);
            if (result.IsSuccess)
            {
                var viewFile = result.Files.FirstOrDefault(f => f.FileType == SourceFileType.View);
                var vmFile = result.Files.FirstOrDefault(f => f.FileType == SourceFileType.ViewModel);

                GeneratedViewCode = viewFile?.Content ?? string.Empty;
                if (Canvas.Document.ArchitectureMode == ArchitectureMode.CodeBehind)
                {
                    GeneratedVmCode = "// Code-Behind / Event-Driven 模式不使用 ViewModel\n// 所有強型別欄位與事件處理直接在 View 內部完成。";
                }
                else
                {
                    GeneratedVmCode = vmFile?.Content ?? string.Empty;
                }
            }
        }
        catch (Exception ex)
        {
            GeneratedViewCode = $"// 代碼生成失敗: {ex.Message}";
        }
        finally
        {
            _previewWindowService?.UpdateCodePreview(GeneratedViewCode, GeneratedVmCode);
        }
    }

    [RelayCommand]
    public void OpenCodePreview()
    {
        _previewWindowService?.OpenOrFocusCodePreview(this);
    }

    [RelayCommand]
    public void OpenFormPreview()
    {
        SyncActiveDocumentToProject(Canvas.Document);
        _previewWindowService?.OpenOrFocusFormPreview(Project);
    }

    [RelayCommand]
    private async Task CopyViewCodeAsync()
    {
        if (_clipboardService is not null && !string.IsNullOrEmpty(GeneratedViewCode))
        {
            await _clipboardService.SetTextAsync(GeneratedViewCode);
            _notificationService?.Show("複製成功", "View C# Markup 程式碼已複製到剪貼簿。");
        }
    }

    [RelayCommand]
    private async Task CopyVmCodeAsync()
    {
        if (_clipboardService is not null && !string.IsNullOrEmpty(GeneratedVmCode))
        {
            await _clipboardService.SetTextAsync(GeneratedVmCode);
            _notificationService?.Show("複製成功", "ViewModel 程式碼已複製到剪貼簿。");
        }
    }
}
