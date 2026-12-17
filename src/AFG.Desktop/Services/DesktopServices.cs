// filepath: src/AFG.Desktop/Services/DesktopServices.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using AFG.Shared.Services;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace AFG.Desktop.Services;

public sealed class DesktopFileDialogService : IFileDialogService
{
    private readonly Func<IStorageProvider?> _storageProviderProvider;

    public DesktopFileDialogService(Func<TopLevel?> topLevelProvider)
    {
        ArgumentNullException.ThrowIfNull(topLevelProvider);
        _storageProviderProvider = () => topLevelProvider()?.StorageProvider;
    }

    internal DesktopFileDialogService(Func<IStorageProvider?> storageProviderProvider)
    {
        _storageProviderProvider = storageProviderProvider ?? throw new ArgumentNullException(nameof(storageProviderProvider));
    }

    public async Task<string?> OpenFileDialogAsync(string title, string filterExtension = "afg.json", string filterName = "AFG 表單模型")
    {
        var storageProvider = _storageProviderProvider();
        if (storageProvider is null) return null;

        var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(filterName)
                {
                    Patterns = [$"{filterExtension}", "*.json", "*.*"]
                }
            ]
        });

        return files.Count > 0 ? files[0].Path.LocalPath : null;
    }

    public async Task<string?> OpenImageFileDialogAsync(string title = "選擇圖片檔案")
    {
        var storageProvider = _storageProviderProvider();
        if (storageProvider is null) return null;

        var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("所有支援的圖片檔案")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif", "*.webp", "*.ico"]
                },
                new FilePickerFileType("PNG 影像檔 (*.png)") { Patterns = ["*.png"] },
                new FilePickerFileType("JPEG 影像檔 (*.jpg;*.jpeg)") { Patterns = ["*.jpg", "*.jpeg"] },
                new FilePickerFileType("點陣圖 (*.bmp)") { Patterns = ["*.bmp"] },
                new FilePickerFileType("所有檔案 (*.*)") { Patterns = ["*.*"] }
            ]
        });

        return files.Count > 0 ? files[0].Path.LocalPath : null;
    }

    public async Task<string?> OpenMediaFileDialogAsync(string title = "選擇多媒體檔案")
    {
        var storageProvider = _storageProviderProvider();
        if (storageProvider is null) return null;

        var files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("所有支援的媒體檔案 (*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm;*.mp3;*.wav;*.flac;*.png;*.jpg)")
                {
                    Patterns = ["*.mp4", "*.mkv", "*.avi", "*.mov", "*.wmv", "*.webm", "*.flv", "*.m4v", "*.3gp", "*.mp3", "*.wav", "*.flac", "*.aac", "*.ogg", "*.wma", "*.m4a", "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp", "*.gif"]
                },
                new FilePickerFileType("視訊檔案 (*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.webm)")
                {
                    Patterns = ["*.mp4", "*.mkv", "*.avi", "*.mov", "*.wmv", "*.webm", "*.flv", "*.m4v", "*.3gp"]
                },
                new FilePickerFileType("音訊檔案 (*.mp3;*.wav;*.flac;*.aac;*.ogg)")
                {
                    Patterns = ["*.mp3", "*.wav", "*.flac", "*.aac", "*.ogg", "*.wma", "*.m4a"]
                },
                new FilePickerFileType("圖片檔案 (*.png;*.jpg;*.jpeg;*.bmp)")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.bmp", "*.webp", "*.gif"]
                },
                new FilePickerFileType("所有檔案 (*.*)") { Patterns = ["*.*"] }
            ]
        });

        return files.Count > 0 ? files[0].Path.LocalPath : null;
    }

    public async Task<string?> SaveFileDialogAsync(string title, string defaultFileName, string filterExtension, string filterName)
    {
        var storageProvider = _storageProviderProvider();
        if (storageProvider is null) return null;

        var file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = defaultFileName,
            DefaultExtension = filterExtension,
            FileTypeChoices =
            [
                new FilePickerFileType(filterName)
                {
                    Patterns = [$"*.{filterExtension}", "*.json"]
                }
            ]
        });

        return file?.Path.LocalPath;
    }

    public async Task<string?> OpenFolderDialogAsync(string title)
    {
        var storageProvider = _storageProviderProvider();
        if (storageProvider is null) return null;

        var folders = await storageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false
        });

        return folders.Count > 0 ? folders[0].Path.LocalPath : null;
    }
}

public sealed class DesktopClipboardService : IClipboardService
{
    private readonly Func<IClipboard?> _clipboardProvider;

    public DesktopClipboardService(Func<TopLevel?> topLevelProvider)
    {
        ArgumentNullException.ThrowIfNull(topLevelProvider);
        _clipboardProvider = () => topLevelProvider()?.Clipboard;
    }

    internal DesktopClipboardService(Func<IClipboard?> clipboardProvider)
    {
        _clipboardProvider = clipboardProvider ?? throw new ArgumentNullException(nameof(clipboardProvider));
    }

    public async Task SetTextAsync(string text)
    {
        var clipboard = _clipboardProvider();
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public async Task<string?> GetTextAsync()
    {
        var clipboard = _clipboardProvider();
        if (clipboard is not null)
        {
            return await clipboard.TryGetTextAsync();
        }

        return null;
    }
}
