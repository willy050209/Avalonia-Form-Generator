// filepath: src/AFG.Shared/Services/ServiceInterfaces.cs
using AFG.Core.Models.Ast;
using AFG.Shared.ViewModels;

namespace AFG.Shared.Services;

/// <summary>
/// 檔案對話框服務介面。
/// </summary>
public interface IFileDialogService
{
    Task<string?> OpenFileDialogAsync(string title, string filterExtension = "afg.json", string filterName = "AFG 表單模型");
    Task<string?> OpenImageFileDialogAsync(string title = "選擇圖片檔案");
    Task<string?> OpenMediaFileDialogAsync(string title = "選擇多媒體檔案");
    Task<string?> SaveFileDialogAsync(string title, string defaultFileName, string filterExtension, string filterName);
    Task<string?> OpenFolderDialogAsync(string title);
}

/// <summary>
/// 剪貼簿存取服務介面。
/// </summary>
public interface IClipboardService
{
    Task SetTextAsync(string text);
    Task<string?> GetTextAsync();
}

/// <summary>
/// 使用者提示與通知服務介面。
/// </summary>
public interface INotificationService
{
    void Show(string title, string message, bool isError = false);
}

/// <summary>
/// 獨立預覽視窗管理服務介面。
/// </summary>
public interface IPreviewWindowService
{
    void OpenOrFocusCodePreview(MainViewModel mainVm);
    void OpenOrFocusFormPreview(FormDocument document);
    void OpenOrFocusFormPreview(FormProjectDefinition project) => OpenOrFocusFormPreview(project.Documents.FirstOrDefault(d => d.ViewClassName == project.InitialFormName) ?? project.Documents[0]);
    void UpdateCodePreview(string viewCode, string vmCode);
    void UpdateFormPreview(FormDocument document);
    void UpdateFormPreview(FormProjectDefinition project) => UpdateFormPreview(project.Documents.FirstOrDefault(d => d.ViewClassName == project.InitialFormName) ?? project.Documents[0]);
    bool IsCodePreviewOpen { get; }
    bool IsFormPreviewOpen { get; }
}
