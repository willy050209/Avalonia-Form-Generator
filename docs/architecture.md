# 系統架構與技術規格書 (System Architecture Specification)

本文檔詳細說明 **Avalonia Form Generator (AFG)** 的分層架構、中介語意樹資料流、Roslyn 程式碼生成管線、相依性注入 (DI) 設計、多表單導航、復原重做歷史堆疊與跨平台宿主生成。

---

## 1. 核心設計哲學 (Design Principles)

1. **SRP 單一職責原則 (Separation of Concerns)**：
   - 核心 AST 語意樹 (`AFG.Core`) 為純 C# 資料模型，**零 UI 依賴**，可獨立於任何展示層進行序列化與測試。
   - 程式碼生成引擎 (`AFG.Generators`) 專注於 AST 轉譯、語法樹建構、DI 架構產出、強型別 Lambda 綁定與 Roslyn 編譯診斷。
   - 跨平台共用 UI (`AFG.Shared`) 負責畫布操作、手柄縮放、吸附對齊、多選均分、Undo/Redo 歷史堆疊、裝置解析度選擇與屬性檢查器。
   - 桌面宿主 (`AFG.Desktop`) 僅負責生命週期初始化與平台 API 注入（如檔案選擇器、剪貼簿）。

2. **不可變性與純函數式操作 (Immutability & Pure Functions)**：
   - AST 節點均宣告為不可變 `record`，樹狀節點的新增、刪除、複製、貼上、對齊、均分、座標限制皆由 `AstTreeOperations` 純函數完成，避免記憶體副作用。
   - 吸附計算由 `SnappingEngine` 純函數完成，易於進行極端邊界測試。
   - 復原/重做歷史堆疊由 `HistoryManager` 透過 Memento 快照模型管理。

3. **防禦性程式設計 (Fail-Fast)**：
   - 啟用 `<Nullable>enable</Nullable>`。
   - 公開 API 進入點全面使用 `ArgumentNullException.ThrowIfNull`。
   - 命名識別碼透過 `AstValidator` 進行 C# 正則與語意檢驗。
   - 檔案反序列化攔截結構化 `JsonException` 並提供行數與欄位提示。

---

## 2. 系統分層架構圖 (Layered Architecture)

```mermaid
graph TD
    subgraph Host Layer
        Desktop["AFG.Desktop (ClassicDesktopLifetime, Platform Services)"]
        CI["GitHub Actions CI/CD (.github/workflows/ci.yml)"]
    end

    subgraph Shared UI Layer
        MainView["MainView & MainViewModel (Collapsible Panels)"]
        DesignCanvas["DesignCanvas (Recursive Containers, Adorners, Rubberband)"]
        History["HistoryManager (Undo/Redo Memento Stack)"]
        Inspector["InspectorView (Property, Layout, Custom Types, Brushes)"]
        Toolbox["ToolboxView (Visual, Non-visual, Comms Palette)"]
        VisualTree["VisualTreeExplorerView (DOM Tree)"]
    end

    subgraph Generator Layer
        FormCodeGen["FormCodeGenerator (Facade)"]
        MarkupGen["CSharpMarkupViewGenerator (nameof & Lambda Bindings)"]
        MvvmGen["MvvmViewModelGenerator (Dynamic DI & Custom Types)"]
        FSharpGen["FSharpViewGenerator & FSharpViewModelGenerator"]
        VBGen["VisualBasicViewGenerator & VisualBasicViewModelGenerator"]
        LogicGen["CSharp / FSharp / VB / Cpp LogicGenerators"]
        RoslynComp["RoslynCompilerService (In-Memory Emit)"]
        ExportSvc["ProjectExportService (Multi-Form .slnx, .Shared, .Desktop, .Android, .Logic)"]
        PkgConst["PackageVersions (Centralized Package Constants)"]
    end

    subgraph Core AST Layer
        AstModel["AstNode / FormDocument / FormProjectDefinition"]
        LogicModel["LogicServiceDefinition / LogicFunctionDefinition / FunctionParameter"]
        AstOps["AstTreeOperations (Clone, Align, Distribute, Clamp)"]
        AstValid["AstValidator (Semantic & Naming Validation)"]
        Serializer["AfgSerializer (System.Text.Json)"]
    end

    Desktop --> MainView
    MainView --> DesignCanvas
    MainView --> Inspector
    MainView --> Toolbox
    MainView --> VisualTree
    MainView --> History
    
    DesignCanvas --> FormCodeGen
    Inspector --> AstModel
    MainView --> FormCodeGen
    FormCodeGen --> MarkupGen
    FormCodeGen --> MvvmGen
    FormCodeGen --> FSharpGen
    FormCodeGen --> VBGen
    FormCodeGen --> LogicGen
    FormCodeGen --> RoslynComp
    FormCodeGen --> ExportSvc
    ExportSvc --> PkgConst
    
    MarkupGen --> AstModel
    MvvmGen --> AstModel
    LogicGen --> LogicModel
    ExportSvc --> AstModel
    ExportSvc --> LogicModel
    DesignCanvas --> AstOps
    Inspector --> AstValid
```

---

## 3. 相依性注入 (DI) 與多表單導航架構設計

### 3.1 設計器多表單工作區狀態
- **`MainViewModel` 持有專案層級狀態**：管理 `FormProjectDefinition Project`、`string ActiveFormName`、`ObservableCollection<FormTabItemViewModel> FormTabs` 與 `Dictionary<string, HistoryManager> _formHistories`。
- **`CanvasViewModel.SwitchDocument(doc, history)`**：切換分頁時保留每張表單獨立的 Undo/Redo 堆疊，並以 `_isSwitchingDocument` 防護避免切換過程觸發屬性變更污染歷史紀錄。
- **4 點連動重新命名（Cascade Rename）**：呼叫 `RenameForm(oldName, newName)`（或於屬性檢查器修改 `FormViewClassName`）時，同步更新 (1) `ViewClassName` 與 `ViewModelClassName`、(2) `_formHistories` 鍵值、(3) 若為起始表單同步更新 `Project.InitialFormName`、(4) 掃描所有表單之控制項與表單事件將 `Navigation.TargetFormName` 一併改寫。

### 3.2 匯出專案執行期導覽架構
在產生的專案中，透過 `Microsoft.Extensions.DependencyInjection` 建立跨平台服務容器，並提供統一的 `INavigationService`、`INavigationAware` 與平台可選的 `IWindowNavigationService` 支援堆疊式頁面切換、傳參與獨立視窗開啟（`.Android` 未註冊時自動降級為 `NavigateTo`）：

```mermaid
graph TD
    App["App.cs/fs/vb (ServiceCollection, viewRegistry, ConfigurePlatformServices)"]

    subgraph Navigation Layer
        INav["INavigationService (NavigateTo / GoBack / ShowWindow / ShowDialogAsync)"]
        IAware["INavigationAware (OnNavigatedTo)"]
        IWinNav["IWindowNavigationService"]
        DesktopWinNav["DesktopWindowNavigationService (.Desktop)"]
        Nav["NavigationService (Stack + viewRegistry)"]
    end

    subgraph Business Logic Services Layer
        ILogic["IOrderService / ITaxEngine / INativeCrypto"]
        LogicImpl["OrderService (C#) / TaxEngine (F#) / NativeCrypto (C++ Bridge)"]
    end

    subgraph ViewModel Layer
        VM1["HomeViewModel"]
        VM2["OrderViewModel (Auto-Injected INavigationService & IOrderService)"]
    end

    subgraph View Layer
        View1["HomeView (DataContext bound)"]
        View2["OrderView (DataContext bound)"]
    end

    App -->|Register Singleton| INav
    App -->|ConfigurePlatformServices| DesktopWinNav
    DesktopWinNav -.-> IWinNav
    INav -.-> Nav
    Nav -->|Optional| IWinNav
    Nav -->|Notify parameter| IAware
    App -->|Register Singleton| ILogic
    ILogic -.-> LogicImpl
    App -->|Register Transient| VM1
    App -->|Register Transient| VM2
    App -->|Register Transient| View1
    App -->|Register Transient| View2

    VM2 -->|Constructor Injection| INav
    VM2 -->|Constructor Injection| ILogic
    Nav -->|SetActiveView / GetActiveView| App
```

---

## 4. 資料流與狀態同步機制 (Data Flow)

AFG 採用「**以中介語意樹 (AST) 為單一真實來源 (Single Source of Truth)**」的反應式同步資料流：

```mermaid
sequenceDiagram
    participant User as 使用者操作 (User Interaction)
    participant Canvas as DesignCanvas (畫布)
    participant History as HistoryManager (歷史堆疊)
    participant Inspector as InspectorView (檢查器)
    participant AST as FormDocument (UI AST)
    participant Generator as FormCodeGenerator
    participant Preview as 代碼預覽 (Code Preview)

    User->>Canvas: 拖曳控制項 / 8 點縮放 / 鍵盤微調 / 多選對齊
    Canvas->>History: 紀錄快照 (Push Memento)
    Canvas->>AST: 更新 AstNode 幾何座標與階層
    AST-->>Inspector: 同步反映選取節點屬性數值
    AST->>Generator: 觸發即時程式碼生成
    Generator->>Preview: 格式化 View 與 ViewModel

    User->>Inspector: 修改文字 / 設定色碼 / 選擇自訂型別 / 設定命令
    Inspector->>History: 紀錄快照 (Push Memento)
    Inspector->>AST: 發布 NodeUpdated 事件更新 AST
    AST-->>Canvas: 遞迴重新渲染畫布控制項與選取框
    AST->>Generator: 觸發即時程式碼生成
    Generator->>Preview: 即時刷新代碼預覽
```

---

## 5. 模組職責明細

| 專案模組 | 職責劃分 | 關鍵類別 |
| :--- | :--- | :--- |
| **`AFG.Core`** | UI AST 節點定義、多語言列舉 (`TargetLanguage` 含 C#, F#, VB, C++)、業務邏輯模型 (`LogicServiceDefinition`, `LogicFunctionDefinition`, `FunctionParameter`)、多表單專案定義、表單與視窗控制屬性系統 (`WindowStartupLocation`, `WindowState`, `SystemDecorations`)、多參數事件規格 (`EventParameterDefinition`)、控制項與對話方塊專屬事件目錄 (`ControlEventCatalog`)、純函數樹操作（遞迴複製、對齊、均分、限制邊界、容器子節點重排）、驗證與 JSON 序列化 | `AstNode`, `FormDocument`, `FormProjectDefinition`, `TargetLanguage`, `LogicServiceDefinition`, `LogicFunctionDefinition`, `FunctionParameter`, `EventMappingDefinition`, `EventParameterDefinition`, `ControlEventCatalog`, `AstTreeOperations`, `AstValidator`, `AfgSerializer` |
| **`AFG.Generators`** | 多語言程式碼生成分派器 (`FormCodeGenerator`)、C# Declarative UI 程式碼生成、F# 程式碼生成 (`FSharpViewGenerator`, `FSharpViewModelGenerator`)、Visual Basic (.NET) 程式碼生成 (`VisualBasicViewGenerator`, `VisualBasicViewModelGenerator`)、多語言業務邏輯生成 (`CSharpLogicGenerator`, `FSharpLogicGenerator`, `VisualBasicLogicGenerator`, `CppLogicGenerator`)、PictureBox Bitmap 初始化與相對資源路徑 (`avares://`) 生成、CommunityToolkit.Mvvm 多參數 ValueTuple 安全生成、對話方塊跨平台服務 (`IDialogService`, `DialogService`, `MessageBoxWindow`)、視窗啟動與全域組態 (`App.cs/fs/vb`, `Config.cs/fs/vb`) 生成、動態 DI 生成、版本常數管理、Roslyn 格式化、多表單多專案跨語言匯出 (.csproj / .fsproj / .vbproj / CMake 與 .slnx) 與實體 Assets 自動複製 | `FormCodeGenerator`, `CSharpMarkupViewGenerator`, `MvvmViewModelGenerator`, `FSharpViewGenerator`, `FSharpViewModelGenerator`, `VisualBasicViewGenerator`, `VisualBasicViewModelGenerator`, `CSharpLogicGenerator`, `FSharpLogicGenerator`, `VisualBasicLogicGenerator`, `CppLogicGenerator`, `AvaloniaMarkupExtensionsSource`, `PackageVersions`, `RoslynCompilerService`, `ProjectExportService` |
| **`AFG.Shared`** | 視覺畫布（遞迴容器、橡皮筋框選、容器拖曳重排指示線、不可視與對話方塊元件徽章卡片、PictureBox 實體圖片預覽與 Bitmap 初始化視覺、畫布背景色即時渲染、差量更新演算法 `TryPatchElements`）、8 點縮放裝飾器、對齊吸附計算、裝置解析度模型、可摺疊面板排版、歷史堆疊、屬性檢查器（表單/控制項模式切換、目標語言選擇、視窗外觀/尺寸/行為屬性編輯面板、色碼輸入與色票快捷列、視窗圖示選擇、焦點保護、專屬事件與型別過濾、參數去重、圖片檔案對話框瀏覽）、`BitmapHelper` / `BitmapExtensions`、`CSharpSyntaxColorizer` (VS Code Dark+ 多語言 C#/F#/VB 語法高亮)、`SelectableTextBlock` | `DesignCanvas`, `HistoryManager`, `SnappingEngine`, `CanvasPreset`, `MainViewModel`, `InspectorViewModel`, `CanvasViewModel`, `BitmapHelper`, `BitmapExtensions`, `CSharpSyntaxColorizer` |
| **`AFG.Desktop`** | Windows/macOS/Linux 桌面應用程式進入點、最大化視窗啟動與本機平台服務 | `Program`, `MainWindow`, `DesktopFileDialogService`, `DesktopClipboardService` |
