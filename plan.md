# Avalonia Form Generator (AFG) 專案執行計劃書

視覺化拖曳式 Avalonia MVVM 介面與程式碼生成工具  
遵照 `csharp-master-architect` 規範與 .NET 10 / C# 14 最高標準

---

## 1. 系統架構與專案結構設計 (.NET 10 / C# 14)

專案遵循 **模式 A（多專案跨平台與分層架構）** 與 **SRP 單一職責原則**，將核心 AST 模型、Roslyn 程式碼生成引擎、視覺化設計器 UI、展示層與平台進入點完全解耦。

```text
AvaloniaFormGenerator/
├── src/
│   ├── AFG.Core/                         # [核心層] UI AST 中介模型、驗證器、序列化合約（純 C#，無 UI 依賴）
│   │   ├── Models/Ast/                   # UI 節點定義 (AstNode, BindingDefinition, EventMapping, FormDocument)
│   │   ├── Enums/                        # 控制項類型、佈局模式、對齊等列舉
│   │   ├── Validation/                   # AST 語法與防禦性驗證器 (Fail-Fast)
│   │   └── Serialization/                # AfgSerializer (.afg.json 專案檔讀寫與容錯)
│   │
│   ├── AFG.Generators/                   # [程式碼生成引擎] Roslyn 格式化、C# Markup 生成器、ViewModel 生成器
│   │   ├── Abstractions/                 # ICodeGenerator, IRoslynCompilerService 介面
│   │   ├── CSharpMarkup/                 # Fluent C# Markup (View) 鏈式代碼生成器 (支援 Lambda/Compiled Binding)
│   │   ├── Mvvm/                         # CommunityToolkit.Mvvm (ViewModel) 生成器 (支援動態 DI 與自訂型別)
│   │   ├── ProjectExport/                # 跨平台多專案方案 (.slnx, .Shared, .Desktop, .Android) 匯出服務
│   │   └── Roslyn/                       # Roslyn 記憶體編譯、語法樹格式化與即時診斷服務
│   │
│   ├── AFG.Shared/                       # [跨平台共用 UI] 視覺化畫布、工具箱、屬性檢查器、Adorner 系統
│   │   ├── Controls/                     # 自訂設計畫布 (DesignCanvas - 支援遞迴容器渲染、Zoom/Pan 矩陣、多選橡皮筋)
│   │   ├── History/                      # Undo/Redo 歷史堆疊管理器 (Memento 模式)
│   │   ├── Views/                        # 主視窗、畫布視圖、屬性檢查器、代碼預覽視圖
│   │   ├── ViewModels/                   # MainViewModel, CanvasViewModel, InspectorViewModel
│   │   └── Services/                     # 剪貼簿、檔案對話框、熱重載通知介面定義 (IFileDialogService, etc.)
│   │
│   └── AFG.Desktop/                      # [桌面端進入點] Windows / macOS / Linux 桌面執行環境
│       ├── Services/                     # 桌面端 IFileDialogService, DesktopClipboardService 實作
│       └── Program.cs                    # 應用程式進入點 (ClassicDesktopStyleLifetime)
│
├── tests/
│   ├── AFG.Core.Tests/                   # AST 模型、節點階層操作、驗證器之單元測試 (xUnit)
│   └── AFG.Generators.Tests/             # C# Markup 轉譯、ViewModel 生成、Roslyn 格式化與記憶體編譯測試 (xUnit)
│
├── .github/workflows/                    # GitHub Actions 跨平台 CI/CD 工作流 (Ubuntu, Windows, macOS)
├── .editorconfig                         # 統一 C# 14 / .NET 10 編碼風格與 UTF-8 BOM 規則
├── .gitattributes                        # Git 換行與檔案屬性控管
├── .gitignore                            # .NET 10 / Visual Studio / JetBrains 忽略檔
└── AvaloniaFormGenerator.slnx            # 方案主檔
```

---

## 2. 核心技術選型與規範

| 模組領域 | 選用技術 / 函式庫 | 規範與用途說明 |
| :--- | :--- | :--- |
| **目標運行時** | `.NET 10` / `C# 14` | 全面啟用 `<Nullable>enable</Nullable>`、Primary Constructors、集合表達式 `[]`、File-scoped namespaces |
| **UI 基礎框架** | `Avalonia 11.2.5+ / 12.x` | 跨平台渲染底層、佈局引擎與視覺樹，集中版本號常數管理 |
| **C# Markup 規範** | Fluent Extension Builder / Declarative UI | 生成純 C# Declarative UI View，支援雙向資料綁定與強型別 Lambda 綁定模式 |
| **MVVM 架構** | `CommunityToolkit.Mvvm (8.x+)` | 產出 `[ObservableProperty]` 與 `[RelayCommand]`，支援同步與非同步命令及動態 DI 注入 |
| **相依性注入** | `Microsoft.Extensions.DependencyInjection` | 匯出專案內建標準服務容器生命週期配置 |
| **代碼分析與生成** | `Microsoft.CodeAnalysis.CSharp` (Roslyn) | 代碼格式化、AST 轉譯、背景記憶體編譯診斷（即時綁定語法檢查） |
| **測試框架** | `xUnit` + `FluentAssertions` | 針對所有純函式與生成引擎進行邊界測試與防禦性測試 |
| **CI / CD** | GitHub Actions | 多作業系統矩陣 (Ubuntu, Windows, macOS) 自動化建置與測試 |

---

## 3. 專案開發階段與進度追蹤 (Phased Milestones & Tracking)

### 🔹 階段 1 至 階段 5：基礎建設與第一期功能 (已完成)
- [x] **階段 1：環境基建與核心 AST 模型 (`AFG.Core`)**
- [x] **階段 2：程式碼生成引擎與 Roslyn 診斷 (`AFG.Generators`)**
- [x] **階段 3：視覺化設計畫布與 Adorner 裝飾器系統 (`AFG.Shared`)**
- [x] **階段 4：屬性與事件檢查器 (`AFG.Shared`)**
- [x] **階段 5：即時代碼預覽、匯出與端到端整合 (`ProjectExportService`)**
- [x] **增強項目：相依性注入 (DI)、自訂解析度、同步/非同步命令與 MIT 授權**

---

### 🔹 階段 6：視覺化畫布與互動體驗重大升級 (Canvas & UX Core Overhaul)
- [x] **階段狀態：已完成**
- **目標**：解決畫布無法嵌套容器、缺乏復原重做、無法多選/對齊、縮放座標偏移與缺乏快捷鍵之核心 UX 缺陷。
- **任務清單**：
  - [x] 6.1 **巢狀容器遞迴渲染**：重構 `DesignCanvas.cs` 中的 `CreateControlFromNode` 與 `RebuildElements`，當節點為容器（`IsContainer == true` 或 Grid/StackPanel/Canvas）時，遞迴建立子節點控制項並正確加入父容器的 Children 集合。
  - [x] 6.2 **復原 / 重做 (Undo / Redo) 歷史堆疊**：
    - 引入基於不可變 `FormDocument` 的 `HistoryManager`（Memento 模式），維護 `UndoStack` 與 `RedoStack`。
    - 在控制項移動結束、尺寸縮放完成、屬性修改、節點增刪時發布快照。
    - 支援快捷鍵 `Ctrl + Z`（復原）與 `Ctrl + Y` / `Ctrl + Shift + Z`（重做），並在頂部工具列提供對應按鈕。
  - [x] 6.3 **多選支援與對齊工具列**：
    - 將選取狀態升級為多節點支援 (`SelectedNodeIds`)，支援 `Ctrl + 左鍵` 多選與畫布橡皮筋選取框（Rubberband Selection Box）。
    - 新增對齊與分佈工具列：靠左對齊、水平居中、靠右對齊、靠頂對齊、垂直居中、靠底對齊、水平均勻分佈、垂直均勻分佈。
  - [x] 6.4 **畫布縮放平移與座標矩陣修正**：
    - 整合 `ZoomLevel` 與平移（Pan），外層支援 `Ctrl + 滑鼠滾輪` 縮放與 `滑鼠中鍵 / 空白鍵 + 拖曳` 平移。
    - 修正滑鼠點擊與 8 點手柄縮放計算，套用逆變換矩陣（Inverse Matrix Transform）確保任何縮放比率下零座標偏移。
  - [x] 6.5 **鍵盤快捷鍵與微調 (Nudge & Hotkeys)**：
    - 方向鍵微調（上下左右鍵移動 1px；`Shift + 方向鍵` 移動 8px/10px 網格）。
    - `Delete` / `Backspace` 鍵刪除選取控制項。
    - `Ctrl + C`（複製）、`Ctrl + V`（貼上）節點與 AST 複製純函式。
  - [x] 6.6 **畫布邊界與負數座標防禦機制**：防止控制項被拖出負數座標或超出畫布邊界過多。
- **驗證方式**：
  - 撰寫單元測試驗證 `HistoryManager` 堆疊操作、`AstTreeOperations` 批次對齊與多選複製純函式；手動操作畫布驗證巢狀容器渲染、快捷鍵與縮放座標精準度。

---

### 🔹 階段 7：屬性檢查器、MVVM 綁定機制與視覺化強化 (Inspector & MVVM Enhancement)
- [x] **階段狀態：已完成**
- **目標**：解耦寫死的服務注入、支援自訂 ViewModel 資料型別、提供視覺化調色盤。
- **任務清單**：
  - [x] 7.1 **解耦寫死之 DI 服務注入**：
    - 移除 ViewModel 與 `App.cs` 中強制的 `IGreetingService` 依賴。
    - 在 FormDocument 或 Inspector 中提供「相依性注入配置」清單，讓使用者自由勾選是否啟用 DI，並可自訂注入的服務介面名稱（例如 `IOrderService`, `IAuthService`）；預設產出乾淨無參數 ViewModel。
  - [x] 7.2 **自訂 ViewModel 資料型別**：
    - 在屬性檢查器的「資料綁定」分頁中，允許使用者手動輸入或下拉選擇自訂 C# 型別（如 `int`, `decimal`, `DateTime?`, `ObservableCollection<T>`, `List<string>` 等），覆寫自動推斷機制。
  - [x] 7.3 **視覺化調色盤與筆刷設定 (Color Picker)**：
    - 在外觀屬性中整合視覺化顏色選擇器與十六進制色碼（`#RRGGBB` / `#AARRGGBB`）輸入框，支援 Background 與 Foreground 顏色自訂。
- **驗證方式**：
  - 測試 ViewModel 生成器產出自訂型別與自訂 DI 服務；透過 Roslyn 編譯器驗證自訂型別 ViewModel 之語法正確性。

---

### 🔹 階段 8：程式碼生成引擎現代化與工具箱擴充 (Code Generation & Components)
- [x] **階段狀態：已完成**
- **目標**：統一套件版本管理、支援強型別 Compiled/Lambda Bindings、擴充不可視與通訊控制項。
- **任務清單**：
  - [x] 8.1 **統一套件依賴版本管理**：
    - 在全域常數中抽離 Avalonia 與 CommunityToolkit.Mvvm 之版本號（建立 `PackageVersions.cs` 於 `AFG.Generators`），消除各處寫死字串的維護隱患。
  - [x] 8.2 **C# Markup 強型別 Lambda 綁定支援**：
    - 擴充 View 生成器，支援切換輸出為強型別 Compiled Binding / Lambda 語法（例如 `.Text((ViewModel vm) => vm.Username)`）與標準字串 binding 模式（`nameof(ViewModel.Property)`）。
    - 在 `FormDocument` 增加 `bool UseCompiledBindings { get; init; }` 開關。
  - [x] 8.3 **擴充工具箱控制項 (不可視元件與通訊控制項)**：
    - 在 `ControlType.cs` 與 `ToolboxService.cs` 增加不可視元件與通訊服務模型：
      - `DispatcherTimer` (計時器元件)
      - `BackgroundWorker` (背景工作元件)
      - `BluetoothClient` (藍牙客戶端)
      - `SerialPortService` (序列埠通訊)
    - 在畫布上提供專屬元件卡片 Badge 渲染與綁定支援。
- **驗證方式**：
  - 驗證生成的 C# 代碼可切換輸出強型別 Lambda 綁定並無語法警告；驗證新增不可視控制項於工具箱與畫布可正常操作與序列化。

---

### 🔹 階段 9：多表單導航、可摺疊工作區排版、例外容錯與 CI/CD (Multi-Form, UI Polish & CI/CD)
- [x] **階段狀態：已完成**
- **目標**：支援多表單架構、最佳化工作區佈局（可摺疊面板）、完善例外提示，並建立 GitHub Actions 跨平台 CI/CD。
- **任務清單**：
  - [x] 9.1 **多表單 (Multi-Form / Multi-View Navigation) 支援**
  - [x] 9.2 **畫面排版重構（可摺疊/可隱藏面板）**
  - [x] 9.3 **例外與容錯處理 (Defensive & Friendly Errors)**
  - [x] 9.4 **GitHub Actions 跨平台 CI/CD 建置**

---

### 🔹 階段 10：物件名稱註解與對話方塊元件整合 (Object Name Comments & Dialogs Integration)
- [x] **階段狀態：已完成**
- **目標**：在生成的 View 中為每個控制項建構子上方產生該物件名稱註解；實作開檔 (`OpenFileDialog`)、存檔 (`SaveFileDialog`) 與 `MessageBox` 對話方塊並加入工具箱與程式碼生成器中。
- **任務清單**：
  - [x] 10.1 **Phase 1: 物件名稱註解生成 (Object Name Comments in Generated Views)**
    - 在 `CSharpMarkupViewGenerator.GenerateNodeCode` 中，於每個控制項/容器建構子（`new Button()`, `new TextBox()`, `new Canvas()` 等）上方加入 `// {node.Name}` 註解。
    - 撰寫單元測試驗證所有控制項與巢狀容器均包含精準的名稱註解。
  - [x] 10.2 **Phase 2: 對話方塊 AST 模型、事件目錄與工具箱擴充 (Dialogs in AST & Toolbox)**
    - 在 `ControlType` 加入 `OpenFileDialog`, `SaveFileDialog`, `MessageBox`。
    - 在 `ToolboxService` 新增「對話方塊」分類，包含三種對話方塊工具箱項目。
    - 在 `DesignCanvas` 支援不可視對話方塊徽章卡片渲染（`[OpenFileDialog]`, `[SaveFileDialog]`, `[MessageBox]`）。
    - 在 `ControlEventCatalog` 註冊對話方塊專屬事件（`FileOk`, `Confirmed` 等）與預設回呼參數。
    - 撰寫單元測試驗證對話方塊的事件目錄、參數及工具箱整合。
  - [x] 10.3 **Phase 3: 專案匯出對話方塊服務與 ViewModel 整合 (Dialog Services & CodeGen Integration)**
    - 在 `ProjectExportService` 產出跨平台 `IDialogService.cs`、`DialogService.cs` 與純 C# 原生現代化 `MessageBoxWindow.cs`。
    - 在 `MvvmViewModelGenerator` 支援不可視對話方塊欄位宣告與事件建構子掛載。
    - 撰寫單元與整合測試，包含匯出包含對話方塊的專案並驗證 `dotnet build`。
  - [x] 10.4 **Phase 4: 技術文件更新與全專案驗證 (Documentation & Final Verification)**
    - 更新 `README.md`、`docs/architecture.md`、`docs/ast-schema.md`、`docs/csharp-markup-spec.md`、`docs/user-guide.md`。
    - 執行全專案 100% 測試驗證並完成各階段 Git Commit。

---

### 🔹 階段 11：內嵌 Debug Console / Log Console 元件整合 (Embedded Debug Console & Logging Integration)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：提供開箱即用的「內嵌 Debug Console」元件 (`DebugConsole`)，支援 `Microsoft.Extensions.Logging` 攔截、繼承 `System.IO.TextWriter` 支援標準輸出重定向、畫布視覺渲染、C# Declarative UI 綁定與 ViewModel 自動相依性注入。
- **任務清單**：
  - [x] 11.1 **Phase 1: AST 模型、工具箱與畫布視覺支援 (AST, Toolbox & Canvas for DebugConsole)**
    - 在 `ControlType` 加入 `DebugConsole`。
    - 在 `ToolboxService` 新增「除錯工具」分類，包含 `DebugConsole` 工具箱項目。
    - 在 `DesignCanvas` 支援 `DebugConsole` 畫布深色面板視覺渲染（包含標題列、Clear 按鈕與日誌列表）。
    - 撰寫單元測試驗證 AST、工具箱與事件目錄整合。
  - [x] 11.2 **Phase 2: View 與 ViewModel 程式碼生成支援 (View & ViewModel CodeGen for DebugConsole)**
    - 在 `CSharpMarkupViewGenerator` 將 `DebugConsole` 轉譯為 C# Declarative UI 結構（Border, Grid, Header, Clear Button, ListBox ItemsSource）。
    - 在 `MvvmViewModelGenerator` 當偵測到 `DebugConsole` 時，自動注入 `InMemoryLogService` 與 `ILogger<TViewModel>`，宣告 `LogEntries` 與 `ClearLogsCommand`。
    - 撰寫單元測試驗證 View 與 ViewModel 生成及 Roslyn 語法診斷。
  - [x] 11.3 **Phase 3: 專案匯出服務、Logging DI 與 ConsoleRedirectWriter 實作 (Project Export Services, Logging & TextWriter Redirection)**
    - 在 `PackageVersions` 定義 `MicrosoftExtensionsLogging = "9.0.2"`。
    - 在 `ProjectExportService` 匯出 `LogEntry.cs`、`InMemoryLogService.cs`、`InMemoryLoggerProvider.cs` 與 `ConsoleRedirectWriter.cs`（繼承 `System.IO.TextWriter` 支援 `Console.Out` / `Console.Error` 重定向）。
    - 在 `App.cs` 與 `GlobalUsings.cs` 配置全域 `Microsoft.Extensions.Logging` 與 `InMemoryLoggerProvider`。
    - 撰寫匯出專案實體端到端編譯整合測試（執行 `dotnet build` 驗證 0 錯誤 0 警告成功通過）。
  - [x] 11.4 **Phase 4: 技術文件更新與全專案驗證 (Documentation & Final Verification)**
---

### 🔹 階段 12：PictureBox 體驗優化與 Bitmap 初始化/工具函式庫整合 (PictureBox UX Enhancement, Bitmap Initialization & Helper Library)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：優化 PictureBox 使用者體驗（檔案對話框選取、即時縮圖預覽、相對/絕對路徑切換與專案匯出 Assets 自動複製）；支援 PictureBox 快速初始化（尺寸、背景色預設 #F0F0F0、表單載入建立 Bitmap）；提供操作 Bitmap 的靜態類別（`ConvertToWriteableBitmap`, `ConvertToRenderTargetBitmap`, `SetPixel`, `GetPixel`）。
- **任務清單**：
  - [x] 12.1 **Phase 1: AST 模型擴充、Inspector 視覺化選檔與即時縮圖預覽 (AST Models, Inspector UX & Live Thumbnail Preview)**
    - 在 `AstNode` 新增 `UseRelativePath`（預設 true）、`InitBitmap`（預設 false）、`BitmapBackgroundColor`（預設 `#F0F0F0`）屬性。
    - 在 `IFileDialogService` 與 `DesktopFileDialogService` 新增圖片選擇對話框方法（支援常見圖片副檔名過濾）。
    - 在 `InspectorViewModel` 與 `InspectorView.axaml` 實作瀏覽圖片命令、即時縮圖預覽、相對/絕對路徑切換、Bitmap 初始化開關與背景色選擇。
    - 在 `DesignCanvas.cs` 支援本機實體圖片預覽與 Bitmap 初始化背景色視覺預覽。
    - 撰寫單元測試驗證 AST 序列化、Inspector 屬性同步與選檔互動。
  - [x] 12.2 **Phase 2: 靜態類別 BitmapHelper / BitmapExtensions 與 C# Markup 擴充 (Bitmap Helper Library & C# Markup Source)**
    - 實作靜態類別 `BitmapHelper`，提供 `ConvertToWriteableBitmap`、`ConvertToRenderTargetBitmap`、`SetPixel`、`GetPixel`、`CreateInitializedBitmap` 與 `LoadBitmap`。
    - 在 `AvaloniaMarkupExtensionsSource.cs` 整合靜態影像載入與擴充方法。
    - 撰寫單元測試驗證 `BitmapHelper` 各功能（像素讀寫、色彩格式轉換、邊界保護）。
  - [x] 12.3 **Phase 3: View/ViewModel 生成與專案匯出 Assets 自動複製 (CodeGen & Project Export Assets Integration)**
    - 在 `CSharpMarkupViewGenerator` 與 `MvvmViewModelGenerator` 支援 PictureBox Bitmap 初始化生成與相對資源路徑 (`avares://`) 產生。
    - 在 `ProjectExportService` 匯出 `Helpers/BitmapHelper.cs`，並於匯出時自動複製相對路徑圖片至 `src/{AppName}.Shared/Assets/`，在 `.Shared.csproj` 加入 `<AvaloniaResource Include="Assets\**" />`。
    - 撰寫單元與實體端到端編譯整合測試（執行 `dotnet build` 驗證 0 錯誤通過）。
  - [x] 12.4 **Phase 4: 技術文件更新與全專案驗證 (Documentation & Final Verification)**
    - 更新 `README.md`、`docs/architecture.md`、`docs/ast-schema.md`、`docs/csharp-markup-spec.md`、`docs/user-guide.md` 與 `plan.md`。
    - 執行全專案 100% 測試驗證並完成各階段 Git Commit。

### 🔹 階段 13：修復相對路徑 (Assets 資源) 圖片載入路徑與動態組件解析機制 (Fix Relative Assets Image Loading & Dynamic Assembly Resolution)
- [x] **階段狀態：已完成**
- **目標**：修復用相對路徑（複製到 Assets 的資源）時圖片載入路徑出錯導致生成的專案無法正常加載圖片的問題。
- **任務清單**：
  - [x] 13.1 **Phase 1: BitmapHelper 與 AvaloniaMarkupExtensionsSource 健全化 (Robust BitmapHelper & Dynamic Assembly Fallback)**
    - 在 `BitmapHelper.LoadBitmap` 實作多層次解析：支援直接 `avares://`、組件名稱不匹配自動校正（typeof Assembly, EntryAssembly, AppDomain 組件掃描）、純相對路徑（`Assets/`）、磁碟輸出目錄後備（`AppContext.BaseDirectory`）。
    - 同步更新 `AvaloniaMarkupExtensionsSource.cs` 確保匯出專案之 `BitmapHelper` 具備相同健全機制。
    - 在 `DesignCanvas.cs` 使用 `BitmapHelper.LoadBitmap` 統一畫布圖片載入。
  - [x] 13.2 **Phase 2: View / ViewModel 代碼生成與專案匯出 csproj 配置修正 (CodeGen & Project Export Fixes)**
    - 在 `CSharpMarkupViewGenerator` 與 `MvvmViewModelGenerator` 修正 `avares://` URI 生成，確保組件名稱正確指向 `{rootNamespace}.Shared`。
    - 在 `ProjectExportService` 為 `.Shared.csproj` 增加 `<None Update="Assets\**" CopyToOutputDirectory="PreserveNewest" />` 確保實體與嵌入資源雙重保證，並加強匯出時本機檔案路徑搜尋與複製。
  - [x] 13.3 **Phase 3: 單元測試、整合測試與技術文件更新 (Testing & Documentation)**
    - 撰寫 `BitmapHelper` 各種路徑情境（組件名稱差異容錯、相對字串、實體檔案）單元測試。
    - 執行包含 `dotnet build` 的全專案測試並確認 0 Error, 0 Warning。
    - 更新 `docs/csharp-markup-spec.md`、`docs/user-guide.md` 與 `plan.md`，並完成 Git Commit。

### 🔹 階段 14：表單與視窗控制屬性系統 (Form & Window Control Properties System)
- [x] **階段狀態：已完成**
- **目標**：為表單與視窗加入完整控制屬性（如 Title、BackgroundColor、Size/CanvasWidth/CanvasHeight、MinWidth/MinHeight/MaxWidth/MaxHeight、WindowStartupLocation、WindowState、CanResize、Topmost、ShowInTaskbar、Icon 等），支援 Inspector 視覺化設定、畫布即時渲染、歷史堆疊與 View/MainWindow 程式碼生成。
- **任務清單**：
  - [x] 14.1 **Phase 1: AST 與 FormDocument 模型擴充、列舉定義與單元測試 (Form Model & Enum Extensions)**
  - [x] 14.2 **Phase 2: Inspector 表單屬性編輯面板、畫布即時渲染與歷史堆疊 (Inspector Form UI, Live Canvas Sync & Undo/Redo)**
  - [x] 14.3 **Phase 3: C# Markup View 生成器與多專案匯出 MainWindow / Config 整合 (CodeGen & Project Export Integration)**
  - [x] 14.4 **Phase 4: 全套技術文件更新與最終全專案驗證 (Documentation & Final Verification)**

---

### 🔹 階段 15：控制項專屬資料綁定屬性擴充、屬性白名單屏蔽與強型別型態約束機制 (Control-Specific Data Bindings, Property Whitelist & Strong Type Constraints)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：為所有控制項（特別是 `MediaPlayerControl`、對話方塊與通訊元件）建立嚴謹的屬性白名單目錄，屏蔽自身沒有的屬性並完整包含自身獨有屬性；實作強型別型態約束驗證器（如禁止 `IImage` / `CurrentFrame` 綁定 `bool`，禁止 `IsChecked` 綁定 `IImage` 等）；連動 Inspector 下拉選單與 ViewModel / View 程式碼生成引擎。
- **任務清單**：
  - [x] 15.1 **Phase 1: 核心資料綁定目錄與型態約束系統 (`ControlBindingCatalog` in `AFG.Core`)**
  - [x] 15.2 **Phase 2: AST 防禦性驗證器與屬性屏蔽強化 (`AstValidator` Integration)**
  - [x] 15.3 **Phase 3: 屬性檢查器 UI 聯動與型別下拉限制 (`InspectorViewModel` & `BindingItemViewModel`)**
  - [x] 15.4 **Phase 4: 程式碼生成引擎與 Fluent 擴充強化 (`MvvmViewModelGenerator` & `AvaloniaMarkupExtensionsSource`)**
  - [x] 15.5 **Phase 5: 全套單元測試驗證、技術文件更新與 Git Commit**

---

### 🔹 階段 16：Code-Behind 友好強型別欄位生成與 Avalonia NameScope 整合 (Code-Behind Partial Class Fields & NameScope Registration)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：在 C# Markup View 生成器中加入 partial class 強型別私有欄位（如 `private Button _btnSubmit;`）與 `.Name(...)` NameScope 註冊機制，兼顧 MVVM 與 Code-Behind 開發者；具備智慧過濾、命名衝突保護與可選設定（預設開啟 Code-Behind Friendly 模式）。
- **任務清單**：
  - [x] 16.1 **Phase 1: AST 模型擴充與 FormDocument 設定 (AST Model Extension & FormDocument Config)**
  - [x] 16.2 **Phase 2: Fluent 擴充方法 `.Name(...)` 支援 (`AvaloniaMarkupExtensionsSource.cs`)**
  - [x] 16.3 **Phase 3: C# Markup View 生成器欄位分析、命名清理與衝突保護演算法 (`CSharpMarkupViewGenerator.cs`)**
  - [x] 16.4 **Phase 4: 專案匯出與實體編譯驗證 (`ProjectExportServiceTests`)**
  - [x] 16.5 **Phase 5: 全套單元測試驗證、技術文件更新與 Git Commit**

---

### 🔹 階段 17：三種架構生成模式重構（Code-Behind / Event-Driven、Pure MVVM、Hybrid 混合模式）
- [x] **階段狀態：已完成 (Completed)**
- **目標**：重構程式碼生成架構與 UI 屬性檢查器，支援三種架構模式切換（1. Code-Behind / Event-Driven 模式、2. Pure MVVM 模式、3. Hybrid 混合模式），兼顧 WinForms / WPF 快速原型驗證與企業級可測試架構需求。
- **任務清單**：
  - [x] 17.1 **Phase 1: 核心模型與架構模式列舉 (`ArchitectureMode` in `AFG.Core`)**
    - 新增 `ArchitectureMode` 列舉（`Hybrid = 0`, `CodeBehind = 1`, `PureMvvm = 2`）。
    - 更新 `FormDocument.cs`：新增 `ArchitectureMode ArchitectureMode { get; init; } = ArchitectureMode.Hybrid;`。
    - 撰寫 `AfgSerializerTests` 驗證序列化/反序列化 roundtrip 與向下相容。
  - [x] 17.2 **Phase 2: Fluent 事件直接傳遞擴充方法 (`AvaloniaMarkupExtensionsSource.cs`)**
    - 擴充 `AvaloniaMarkupExtensionsSource.cs` 支援 `OnClick(Action)`、`OnClick(EventHandler<RoutedEventArgs>)` 等直接事件綁定。
  - [x] 17.3 **Phase 3: C# Markup View 與 ViewModel 生成器重構 (`CSharpMarkupViewGenerator` & `FormCodeGenerator`)**
    - `CSharpMarkupViewGenerator`：
      - `CodeBehind` 模式：產出強型別欄位 + 事件直接綁定 View 內部事件方法 stub（如 `_btnSubmit.Click += BtnSubmit_Click;` 或 `.OnClick(BtnSubmit_Click)`），不產生 DataContext 命令綁定。
      - `PureMvvm` 模式：產出純 Inline View（無強型別欄位宣告），事件與屬性轉為 `[RelayCommand]` / `[ObservableProperty]`。
      - `Hybrid` 模式：產出強型別欄位 + RelayCommand / ObservableProperty 雙重支援。
    - `FormCodeGenerator`：`CodeBehind` 模式僅輸出 View 檔案，不輸出 ViewModel 檔案。
    - 撰寫 `CSharpMarkupViewGeneratorTests` 與 `FormCodeGeneratorTests` 驗證三種模式語法正確性。
  - [x] 17.4 **Phase 4: 專案匯出引擎與 DI 容器整合 (`ProjectExportService.cs`)**
    - 適配 `ProjectExportService`：在 `CodeBehind` 模式下，`App.cs` 與 DI 容器直接註冊 View（無 ViewModel 依賴），不生成冗餘 ViewModel 檔案。
    - 撰寫 `ProjectExportServiceTests` 驗證三種架構模式匯出之專案皆能以 `dotnet build` 0 錯誤 0 警告編譯通過。
  - [x] 17.5 **Phase 5: 屬性檢查器 UI 連動與即時預覽更新 (`InspectorViewModel` & `MainViewModel`)**
    - 在 `InspectorViewModel` 提供 `ArchitectureMode` 選項清單與 `FormArchitectureMode` 雙向綁定。
    - 在 `InspectorView.axaml` 呈現「架構生成模式」下拉選單。
    - 切換模式時即時觸發 `FormUpdated`，同步更新 `MainViewModel` 預覽程式碼。
    - 撰寫 `InspectorViewModelTests` 與 `MainViewModelTests` 驗證 UI 連動。
  - [x] 17.6 **Phase 6: 全專案自動化測試、技術文件更新與 Git Commit**
    - 執行全專案自動化測試，確保 0 Error, 0 Warning 且 100% 通過（290 項單元測試全數通過）。
    - 更新技術文件 `docs/csharp-markup-spec.md` 與 `plan.md`。

---

### 🔹 階段 18：Code-Behind 模式支援不可視元件、對話方塊與硬體通訊生成 (Code-Behind Non-Visual Components & Hardware Services Support)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：修復在 `ArchitectureMode.CodeBehind` 模式下，因無 ViewModel 導致畫布上的不可視元件（`DispatcherTimer`, `BackgroundWorker`）、對話方塊（`OpenFileDialog`, `SaveFileDialog`, `MessageBox`）、硬體通訊（`BluetoothClient`, `SerialPortService`）以及注入服務未能生成的問題；直接在 `View.cs` 宣告私有欄位、在 `InitializeComponent()` 註冊事件監聽，並產出強型別事件 Method Stubs 與 DI 建構子。
- **任務清單**：
  - [x] 18.1 **Phase 1: C# Markup View 生成器擴充不可視元件、對話方塊與服務宣告 (`CSharpMarkupViewGenerator.cs`)**
    - 掃描 AST 樹收集所有不可視元件與對話方塊。
    - 在 CodeBehind 模式下於 View 類別產出 `private readonly DispatcherTimer/BackgroundWorker/BluetoothClient/SerialPortService/OpenFileDialog/SaveFileDialog/MessageBox` 私有欄位與初始化。
    - 產出注入服務欄位與 DI 多載建構子（`public MainView(IService service) : this()`）。
    - 在 `InitializeComponent()` 內掛載不可視元件事件處理常式（如 `_timer.Tick += Timer_Tick;`, `_backgroundWorker.DoWork += BackgroundWorker_DoWork;`）。
    - 產出對應之強型別事件處理常式 Method Stubs。
  - [x] 18.2 **Phase 2: 單元測試與語法驗證 (`CSharpMarkupViewGeneratorTests.cs`)**
    - 撰寫包含所有不可視元件、對話方塊與硬體通訊之 CodeBehind View 生成單元測試與 Roslyn 語法樹診斷驗證。
  - [x] 18.3 **Phase 3: 專案匯出與實體編譯測試 (`ProjectExportServiceTests.cs`)**
    - 撰寫包含不可視元件、對話方塊與硬體通訊之 CodeBehind 專案匯出整合測試，執行 `dotnet build` 驗證 0 錯誤 0 警告通過。
  - [x] 18.4 **Phase 4: 全專案自動化測試、技術文件更新與 Git Commit**
    - 執行全專案自動化測試，確保 0 Error, 0 Warning 且 100% 通過（292 項單元測試全數通過）。
    - 更新技術規格文件 `docs/csharp-markup-spec.md` 與 `plan.md`。

---

### 🔹 階段 19：Code-Behind 模式非同步事件生成修復與對話方塊同步 `Show()` 支援 (Code-Behind Async Events & Dialog Synchronous Show)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：修復在純 Code-Behind 模式下事件標記非同步時未能產出 `async void` 事件常式之問題，並為對話方塊（`OpenFileDialog`, `SaveFileDialog`, `MessageBox`, `IDialogService`）加入無死結之同步 `Show()` 呼叫指令與靜態捷徑方法。
- **任務清單**：
  - [x] 19.1 **Phase 1: Code-Behind View 生成器非同步事件 Stubs 支援 (`CSharpMarkupViewGenerator.cs`)**
    - 支援表單生命週期事件、控制項事件與不可視元件事件之 `IsAsync` 標記，自動產出 `private async void ...` 與 `await Task.CompletedTask;`。
  - [x] 19.2 **Phase 2: 對話方塊元件與服務層加入同步 `Show()` 指令 (`ProjectExportService.cs`)**
    - 在 `IDialogService` 與 `DialogService` 實作 `ShowOpenFileDialog`, `ShowSaveFileDialog`, `ShowMessageBox` 同步方法（採用 Avalonia `DispatcherFrame` 避免 UI 執行緒死結）。
    - 在 `OpenFileDialog`, `SaveFileDialog`, `MessageBox` 提供實例與靜態同步 `Show()` 方法。
  - [x] 19.3 **Phase 3: 單元測試、專案匯出編譯測試與技術文件更新**
    - 撰寫非同步事件 Stubs 生成單元測試與專案實體編譯測試（293 項單元測試 100% 通過，0 錯誤 0 警告）。
    - 更新技術文件 `docs/csharp-markup-spec.md` 與 `plan.md`。

---

### 🔹 階段 20：物件可選且可自訂之框線 (Border) 與陰影 (BoxShadow) 系統
- [x] **階段狀態：已完成 (Completed)**
- **目標**：在 AST 模型、C# Markup 程式碼生成器、Fluent 擴充方法、畫布渲染引擎與屬性檢查器中，全面支援控制項與容器之可選且可自訂的框線顏色 (`BorderBrush`)、框線粗細 (`BorderThickness`)、圓角 (`CornerRadius`) 以及陰影 (`BoxShadowModel`：`OffsetX`, `OffsetY`, `Blur`, `Spread`, `Color`, `IsInset`)。
- **任務清單**：
  - [x] 20.1 **Phase 1: AST 語意模型擴充 (`BoxShadowModel` & `AstNode` in `AFG.Core`)**
    - 新增 `BoxShadowModel.cs`，支援 `OffsetX`, `OffsetY`, `Blur`, `Spread`, `Color`, `IsInset` 與 `ToString()`、`Parse()`。
    - 更新 `AstNode.cs`：新增 `BorderBrush`、`BorderThickness`、`BoxShadow` 屬性。
    - 撰寫 `AfgSerializerTests` 驗證序列化/反序列化 roundtrip 與相容性。
  - [x] 20.2 **Phase 2: Fluent C# Markup 擴充方法庫更新 (`AvaloniaMarkupExtensionsSource.cs`)**
    - 新增 `.BorderBrush(...)`、`.BorderThickness(...)`、`.CornerRadius(...)`、`.BoxShadow(...)` 之 Fluent 鏈式調用重載（支援 `Border` 以及一般控制項之 `DropShadowEffect` / `BoxShadows`）。
  - [x] 20.3 **Phase 3: C# Declarative View 生成器擴充 (`CSharpMarkupViewGenerator.cs`)**
    - 支援依據 `AstNode` 的 `BorderBrush`、`BorderThickness`、`CornerRadius`、`BoxShadow` 自動輸出鏈式調用程式碼。
    - 撰寫 `CSharpMarkupViewGeneratorTests` 驗證生成程式碼與 Roslyn 語法樹診斷。
  - [x] 20.4 **Phase 4: 畫布即時渲染與屬性檢查器 UI (`DesignCanvas.cs`, `InspectorViewModel.cs`, `InspectorView.axaml`)**
    - 更新 `DesignCanvas.cs`，在畫布建立控制項時即時套用邊框與陰影效果。
    - 在 `InspectorViewModel.cs` 新增邊框與陰影相關可觀測屬性與雙向綁定邏輯。
    - 在 `InspectorView.axaml` 呈現「邊框與陰影樣式 (Borders & Shadows)」專屬屬性編輯分組。
    - 撰寫 `InspectorViewModelTests` 驗證屬性變更與 Form/Node 更新事件。
  - [x] 20.5 **Phase 5: 全專案自動化測試、專案匯出編譯驗證、技術文件更新與 Git Commit**
    - 執行包含邊框與陰影之專案匯出與 `dotnet build` 實體編譯測試。
    - 執行全套單元測試，確保 0 Error, 0 Warning 且 100% 通過（297 項單元測試全數通過）。
    - 更新技術規格文件 `docs/csharp-markup-spec.md`、`docs/ast-schema.md` 與 `plan.md`。

---

### 🔹 階段 21：修復 Android 跨平臺專案範本生成與 APK 編譯支援 (Fix Android Project Template Generation & APK Build Support)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：修復跨平台生成之 Android 專案範本因缺少 Android 資源定義（styles、icons）、引用已廢棄/不存在之 `AvaloniaSplashActivity` 以及專案屬性不完備導致無法編譯 APK 的問題；加入完整的 Android 資源生成（`Resources/values/styles.xml`, `Resources/drawable/icon.xml`）；在單元測試中新增 Android APK 實體編譯測試項目，並具備環境偵測能力，於未安裝 Android SDK 之環境中自動安全略過。
- **任務清單**：
  - [x] 21.1 **Phase 1: 修復 Android 專案生成結構、資源定義與專案屬性 (`ProjectExportService.cs`)**
    - 移除 Avalonia 11+ 已廢棄且不存在之 `SplashActivity.cs`，統一以 `MainActivity.cs` 作為入口。
    - 生成 Android 必備資源目錄與檔案：
      - `Resources/values/styles.xml`：定義 `MyTheme.NoActionBar` 主題（繼承 `@android:style/Theme.DeviceDefault.NoActionBar`）。
      - `Resources/drawable/icon.xml`：定義向量圖示 Vector Drawable 資源。
    - 完善 `.Android.csproj` 專案組態：加入 `<ApplicationId>`, `<ApplicationVersion>`, `<ApplicationDisplayVersion>`, `<AndroidPackageFormat>apk</AndroidPackageFormat>`, `<AndroidEnablePreBuildValidation>true</AndroidEnablePreBuildValidation>`，並抑制 `XA4211`、`NU1903` 等非必要警告。
    - 完善 `AndroidManifest.xml`：加入 `android:icon="@drawable/icon"` 與 `android:theme="@style/MyTheme.NoActionBar"`。
  - [x] 21.2 **Phase 2: 更新現有單元測試與 Android 檔案結構斷言 (`ProjectExportServiceTests.cs`)**
    - 更新現有 `GenerateFullProject` 與 `ExportToFolderAsync` 測試中的檔案清單斷言（移除 `SplashActivity.cs`，加入 `styles.xml` 與 `icon.xml`）。
  - [x] 21.3 **Phase 3: 新增 Android APK 實體編譯與自動跳過測試 (`ProjectExportServiceTests.cs`)**
    - 實作 `IsAndroidSdkInstalled()` 智慧環境偵測函式，檢查環境變數（`ANDROID_HOME`, `ANDROID_SDK_ROOT`）與 Windows / macOS / Linux 系統標準 SDK 目錄中的 `platforms` 與 `build-tools`。
    - 新增實體編譯測試 `ExportedProject_Android_ShouldCompileAndGenerateApk_WhenAndroidSdkAvailable`：匯出專案後執行 `dotnet build -c Release -t:SignAndroidPackage`，驗證建置成功（ExitCode 0）且確實產出 `.apk` 檔案；若檢測到未安裝 Android SDK 則自動略過。
  - [x] 21.4 **Phase 4: 技術文件更新、全專案自動化測試與 Git Commit**
    - 更新 `docs/architecture.md`、`docs/user-guide.md` 與 `plan.md`。
    - 執行全套單元與整合測試（保持 0 錯誤 0 警告，298 項測試全數通過）。
    - 依規範完成 Git Commit。

---

### 🔹 階段 22：修復 Android 執行時 Theme.AppCompat 主題依賴問題 (Fix Android Runtime Theme.AppCompat Dependency)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：修復 Android 應用程式啟動時由 `AvaloniaMainActivity` (底層繼承 `AppCompatActivity`) 所引發的 `Java.Lang.IllegalStateException: You need to use a Theme.AppCompat theme (or descendant) with this activity.` 執行時崩潰；將 `Resources/values/styles.xml` 中之 `MyTheme.NoActionBar` 主題父級由 `@android:style/Theme.DeviceDefault.NoActionBar` 修正為標準之 `Theme.AppCompat.DayNight.NoActionBar`，以完美支援 Android 淺色/深色主題自動適配並符合 AppCompat 要求。
- **任務清單**：
  - [x] 22.1 **Phase 1: 修正 `styles.xml` 主題繼承為 `Theme.AppCompat.DayNight.NoActionBar` (`ProjectExportService.cs`)**
    - 在 `ProjectExportService.cs` 中更新 `Resources/values/styles.xml`，將 `<style name="MyTheme.NoActionBar" parent="Theme.AppCompat.DayNight.NoActionBar">` 設定為標準父級。
  - [x] 22.2 **Phase 2: 更新單元測試與 `styles.xml` 內容斷言 (`ProjectExportServiceTests.cs`)**
    - 在 `ProjectExportServiceTests.cs` 中驗證產生的 `styles.xml` 包含 `Theme.AppCompat.DayNight.NoActionBar`。
    - 執行 Android 專案建置與 APK 生成測試。
  - [x] 22.3 **Phase 3: 技術文件更新、全專案自動化測試與 Git Commit**
    - 更新技術文件與 `plan.md`。
    - 執行全專案 100% 測試驗證（0 錯誤 0 警告，298 項測試全數通過）。
    - 完成 Git Commit。

---

### 🔹 階段 23：多語言程式碼生成架構擴充（C# / F# / Visual Basic）(Multi-Language Code Generation Architecture)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：重構 AST 模型、程式碼生成引擎、專案匯出服務與屬性檢查器，全面支援 C#、F# 與 Visual Basic (.NET) 三種目標語言之 View、ViewModel、輔助服務與跨平台專案檔（.csproj / .fsproj / .vbproj 與 .slnx）生成與一鍵匯出。
- **任務清單**：
  - [x] 23.1 **Phase 1: 核心模型與目標語言列舉 (`TargetLanguage` in `AFG.Core`)**
    - 新增 `TargetLanguage` 列舉（`CSharp = 0`, `FSharp = 1`, `VisualBasic = 2`）。
    - 更新 `FormDocument.cs` 與 `FormProjectDefinition.cs`：新增 `TargetLanguage TargetLanguage { get; init; } = TargetLanguage.CSharp;`。
    - 更新 `AfgSerializerTests` 驗證序列化/反序列化 round-trip 與向下相容。
  - [x] 23.2 **Phase 2: F# 程式碼生成引擎實作 (`AFG.Generators`)**
    - 實作 `FSharpViewGenerator`：將 AST 轉譯為符合 F# 規範之 `UserControl` 類別定義與子樹建構。
    - 實作 `FSharpViewModelGenerator`：產生符合 F# 語法之 ViewModel 類別與命令/屬性宣告。
    - 實作 F# 輔助模組（`App.fs`、`Config.fs`、`Program.fs`、`Services/*.fs`）。
    - 撰寫 `FSharpViewGeneratorTests` 與 `FSharpViewModelGeneratorTests` 單元測試。
  - [x] 23.3 **Phase 3: Visual Basic (VB.NET) 程式碼生成引擎實作 (`AFG.Generators`)**
    - 實作 `VisualBasicViewGenerator`：將 AST 轉譯為標準 VB.NET `UserControl` 類別（含 `WithEvents` 欄位、`InitializeComponent` 幾何屬性）。
    - 實作 `VisualBasicViewModelGenerator`：產生標準 VB.NET ViewModel 類別與命令/屬性。
    - 實作 VB.NET 輔助模組（`App.vb`、`Config.vb`、`Program.vb`、`Services/*.vb`）。
    - 撰寫 `VisualBasicViewGeneratorTests` 與 `VisualBasicViewModelGeneratorTests` 單元測試。
  - [x] 23.4 **Phase 4: 程式碼生成外觀與跨語言專案匯出整合 (`FormCodeGenerator` & `ProjectExportService`)**
    - 重構 `FormCodeGenerator`：依據 `document.TargetLanguage` 動態分派至對應語言生成器。
    - 重構 `ProjectExportService`：支援匯出 C# (`.csproj`)、F# (`.fsproj` 嚴格編譯順序) 與 VB.NET (`.vbproj`) 方案與專案。
    - 撰寫 `ProjectExportServiceTests` 多語言專案匯出與 `dotnet build` 實體編譯測試。
  - [x] 23.5 **Phase 5: 屬性檢查器與 UI 展示層多語言聯動 (`AFG.Shared`)**
    - 在 `InspectorViewModel` 提供 `FormTargetLanguage` 雙向綁定與 `TargetLanguageOptions`。
    - 在 `InspectorView.axaml` 表單外觀面板提供「目標生成語言 (C# / F# / VB)」下拉選單。
    - 在 `MainViewModel` 即時響應語言變更，刷新代碼預覽與語法高亮 (`CSharpSyntaxColorizer`)。
  - [x] 23.6 **Phase 6: 全專案自動化測試、實體多語言專案編譯驗證、技術文件更新與 Git Commit**
    - 執行全套單元測試與實體編譯測試（C# / F# / VB.NET 專案 100% 通過 `dotnet build`，0 錯誤 0 警告，309 項測試全數通過）。
    - 更新 `README.md`、`docs/architecture.md`、`docs/user-guide.md` 與 `plan.md`。
    - 依規範完成 Git Commit。

---

### 🔹 階段 24：修復跨平台 CI/CD (Ubuntu / macOS) 測試涵蓋與編譯問題 (Fix Cross-Platform CI/CD Non-Windows & VB Build Issues)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：修復 GitHub Actions 跨平台（Ubuntu / macOS / Windows）CI/CD 執行 `dotnet test` 時在 VB.NET 專案中 `'WithInterFont' is not a member of 'AppBuilder'` 的命名空間缺失問題，以及修正 Android APK 實體編譯測試之 .NET Android Workload 環境偵測邏輯，確保 CI/CD 100% 綠燈通過。
- **任務清單**：
  - [x] 24.1 **Phase 1: 修復 VB.NET 專案範本之 InterFont 依賴與命名空間 (`ProjectExportService.cs`)**
    - 在 `desktopVbprojContent` 加入 `<PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />`。
    - 在 `Program.vb` 加入 `Imports Avalonia.Fonts.Inter`。
    - 執行 `ExportedProject_VisualBasic_ShouldCompileDirectlyWithDotnetCli` 驗證編譯通過。
  - [x] 24.2 **Phase 2: 健全化 Android 跨平台測試環境偵測邏輯 (`ProjectExportServiceTests.cs`)**
    - 實作 `IsDotNetAndroidWorkloadInstalled()` 檢查 .NET SDK 是否安裝 `android` workload。
    - 實作 `IsAndroidBuildEnvironmentAvailable()` 同時檢核 Android SDK 原生目錄與 .NET Android Workload，未完整安裝環境自動略過，完整環境執行 APK 實體編譯驗證。
  - [x] 24.3 **Phase 3: 全方案跨平台自動化測試與 Git Commit**
    - 執行全套單元測試與實體編譯測試（309 項測試 100% 通過，0 錯誤 0 警告）。
    - 依規範完成 Git Commit。

---

### 🔹 階段 25：修復 macOS / Linux CI 環境下 F# 專案編譯問題 (Fix macOS / Linux F# InterFont Namespace & Package Issues)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：修復 macOS 與 Linux 平台 F# 編譯器無法解析 `WithInterFont()` 擴充方法之問題，於 `desktopFsprojContent` 補齊 `Avalonia.Fonts.Inter` 套件引用，並在 `Program.fs` 加入 `open Avalonia.Fonts.Inter`。
- **任務清單**：
  - [x] 25.1 **Phase 1: 修復 F# 專案範本之 InterFont 依賴與命名空間 (`ProjectExportService.cs`)**
    - 在 `desktopFsprojContent` 加入 `<PackageReference Include="Avalonia.Fonts.Inter" Version="{PackageVersions.Avalonia}" />`。
    - 在 `Program.fs` 加入 `open Avalonia.Fonts.Inter`。
    - 執行 `ExportedProject_FSharp_ShouldCompileDirectlyWithDotnetCli` 驗證編譯通過。
  - [x] 25.2 **Phase 2: 全方案跨平台自動化測試與 Git Commit**
    - 執行全套單元測試與實體編譯測試（309 項測試 100% 通過，0 錯誤 0 警告）。
    - 依規範完成 Git Commit。

### 🔹 階段 26：PictureBox 與 MediaPlayer URL 載入、初始化、檔案對話方塊與靜態資源複製修復 (PictureBox & MediaPlayer Robust Loading, File Dialog & Asset Export Fixes)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：全面修復 PictureBox 與 MediaPlayer 輸入 URL 無法正常初始化、MediaPlayer 初始化機制、缺少本機媒體檔案選擇對話方塊與專案匯出時自動複製媒體至靜態資源 (`Assets/`) 之功能。
- **任務清單**：
  - [x] 26.1 **Phase 1: `BitmapHelper` 與 `MediaPlayerControl` URL 載入與初始化修復**
    - 在 `BitmapHelper.cs` 與 `AvaloniaMarkupExtensionsSource.cs` 實作 HTTP/HTTPS URL 圖片非同步/同步下載與例外防禦。
    - 在 `MediaPlayerControl.cs` 與 `AvaloniaMarkupExtensionsSource.cs` 重構 `LoadAsync`，安全處理視訊/音訊/圖片各類格式，杜絕 Bitmap 解析例外導致之錯誤狀態。
    - 在 `DesignCanvas.cs` 確保 `MediaPlayerControl` 依據 `node.Source` 正確執行載入與視覺初始化。
  - [x] 26.2 **Phase 2: 多媒體檔案對話方塊與屬性檢查器 UI 整合**
    - 在 `IFileDialogService` 與 `DesktopFileDialogService` 實作 `OpenMediaFileDialogAsync`（支援視訊、音訊與圖片格式篩選）。
    - 在 `InspectorViewModel` 實作 `BrowseMediaCommand`、`MediaFileInfo` 與即時檔案大小/網路 URL 資訊顯示。
    - 在 `InspectorView.axaml` MediaPlayer 設定區塊新增「瀏覽...」按鈕、檔案資訊卡與「使用專案相對路徑」核取方塊。
  - [x] 26.3 **Phase 3: 專案匯出 Assets 自動複製與多語言程式碼生成**
    - 在 `ProjectExportService.ExportToFolderAsync` 中將 `ControlType.MediaPlayer` 納入 Assets 自動複製清單。
    - 在 `CSharpMarkupViewGenerator`、`MvvmViewModelGenerator`、`FSharpViewGenerator`、`VisualBasicViewGenerator` 中將 `MediaPlayer` 的本機相對路徑正確轉換為 `avares://{sharedAsmName}/Assets/{fileName}`。
  - [x] 26.4 **Phase 4: 全套單元測試驗證、技術文件更新與 Git Commit**
    - 撰寫 `BitmapHelperTests` URL 容錯測試、`InspectorTests` 媒體選檔測試與 `ProjectExportServiceTests` 媒體 Assets 匯出測試。
    - 執行全專案 312 項測試 100% 通過，`dotnet build -c Release` 0 Error 0 Warning。
    - 依規範完成 Git Commit。

---

### 🔹 階段 27：工具箱「業務邏輯函數 (Logic Function)」元件與跨語言程式碼生成系統 (Logic Function Toolbox Component & Cross-Language Generation)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：在工具箱新增「業務邏輯」分類與 `LogicFunction` 元件；在畫布提供專屬邏輯卡片呈現；在屬性檢查器提供包含名稱、路徑、命名空間、程式語言 (C#, F#, VB, C++)、傳回型態、非同步模式、多參數清單與自訂實作碼之配置面板；支援多 Logic 依「路徑+名稱+語言」智能合併或分離生成；支援跨語言專案配置與 C++ DllImport P/Invoke Bridge。
- **任務清單**：
  - [x] 27.1 **Phase 1: AST 模型擴充與多 Logic 聚合器 (`AFG.Core`)**
    - 新增 `ControlType.LogicFunction` 列舉值。
    - 擴充 `AstNode.cs` 支援 `LogicFunction`、`OutputPath`、`TargetNamespace`、`TargetLanguage` 等屬性與 JSON 序列化。
    - 實作 `LogicServiceAggregator.cs`：依據 `OutputPath + ServiceName + TargetLanguage` 智能聚合多個 Logic 節點。
    - 撰寫單元測試 `LogicServiceAggregatorTests.cs` 與 `AfgSerializerTests`。
  - [x] 27.2 **Phase 2: 工具箱註冊與畫布卡片渲染 (`AFG.Shared`)**
    - 在 `ToolboxService.cs` 註冊「業務邏輯」分類與 `LogicFunction` 項目。
    - 在 `DesignCanvas.cs` 實作專屬邏輯卡片渲染（深紫漸層、`[Fn]` 圖示、`[C#]` / `[F#]` / `[VB]` / `[C++]` 語言徽章、函數簽章與命名空間）。
  - [x] 27.3 **Phase 3: 屬性檢查器 ViewModel 與 View 實作 (`AFG.Shared`)**
    - 在 `InspectorViewModel.cs` 實作邏輯函數專屬屬性雙向綁定與參數增刪命令。
    - 在 `InspectorView.axaml` 打造「業務邏輯函數設定」面板（參數列表與多行實作碼編輯框）。
    - 撰寫單元測試 `InspectorViewModelTests` 驗證屬性更新與 AST 同步。
  - [x] 27.4 **Phase 4: 代碼即時預覽與跨語言專案匯出整合 (`AFG.Generators`)**
    - 在 `MainViewModel.cs` / `FormCodeGenerator.cs` 整合邏輯函數即時程式碼預覽（選中 Logic 節點時即時產生 C#/F#/VB/C++ 介面與實作原型）。
    - 在 `ProjectExportService.cs` 整合畫布 Logic 節點的匯出流程，支援 .NET 跨語言專案配置與 C++ DllImport Interop 完整生成。
    - 撰寫匯出編譯測試 `ProjectExportServiceTests` 驗證實體 `dotnet build` 與跨語言專案編譯。
  - [x] 27.5 **Phase 5: 全套單元測試、技術文件更新與 Git Commit**
    - 執行全套單元測試（確保 0 error, 0 warning 且 100% 通過）。
    - 更新 `docs/ast-schema.md`、`docs/csharp-markup-spec.md` 與 `plan.md`。
    - 執行 Git Commit。

---

### 🔹 階段 28：獨立視窗與表單即時預覽功能 (Independent Windows & Real-time Form Preview)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：移除主畫面中央畫布下方內嵌之程式碼預覽區塊，改由獨立視窗 (`CodePreviewWindow`) 呈現並即時同步；於「檢視(_V)」選單新增「表單視窗預覽(_W)」選項 (快速鍵 `F5`)，點擊後依據 AST 動態生成具備真實可互動元件之獨立表單預覽視窗 (`FormPreviewWindow`)。
- **任務清單**：
  - [x] 28.1 **Phase 1: 預覽服務介面與獨立程式碼預覽視窗 (`AFG.Shared` & `AFG.Desktop`)**
    - 於 `ServiceInterfaces.cs` 定義 `IPreviewWindowService` 抽象介面。
    - 實作獨立 UserControl `CodePreviewView.axaml`，整合語法著色與一鍵複製按鈕。
    - 於 `AFG.Desktop` 建立專屬獨立視窗 `CodePreviewWindow.axaml`。
    - 修改 `MainView.axaml` 移除下方內嵌預覽區塊與 GridSplitter，中央畫布獲得 100% 垂直高度。
  - [x] 28.2 **Phase 2: 動態表單控制項生成器與獨立表單預覽視窗 (`AFG.Shared` & `AFG.Desktop`)**
    - 實作 `FormRuntimePreviewBuilder.cs`，支援所有可視元件之動態 Avalonia 控制項實體化、樣式與幾何配置，啟用真實使用者互動 (`IsHitTestVisible = true`)，並自動過濾非可視元件。
    - 於 `AFG.Desktop` 建立動態預覽視窗 `FormPreviewWindow.axaml`，依據表單屬性動態設定視窗標題、寬高、背景色、啟動位置與視窗狀態，並支援 `ReloadDocument` 即時更新。
    - 實作 `DesktopPreviewWindowService.cs`，支援單例聚焦、即時刷新與隨主視窗關閉之資源安全清理。
  - [x] 28.3 **Phase 3: 選單項、命令與主 ViewModel 聯動 (`AFG.Shared` & `AFG.Desktop`)**
    - 於 `MainViewModel.cs` 整合 `IPreviewWindowService`，新增 `OpenCodePreviewCommand`、`OpenFormPreviewCommand` 與即時同步通知機制。
    - 於 `MainView.axaml` 檢視選單新增「表單視窗預覽」與快捷鍵 `F5`。
    - 於 `MainWindow.axaml.cs` 註冊注入 `DesktopPreviewWindowService`。
  - [x] 28.4 **Phase 4: 單元測試與自動化驗證**
    - 撰寫 `FormRuntimePreviewBuilderTests` 驗證元件動態建立、樣式套用與非可視元件過濾。
    - 撰寫 `MainViewModelPreviewTests` 驗證選單命令與視窗服務同步。
    - 執行全專案單元測試，確保 100% 通過（348 測試 0 失敗，0 Warning, 0 Error）。
  - [x] 28.5 **Phase 5: 技術文件更新與 Git Commit**
    - 更新 `docs/ast-schema.md`、`docs/csharp-markup-spec.md` 與 `plan.md`。
    - 執行 Git Commit。

---

### 🔹 階段 29：BMI 計算機實機範例與展示系統 (BMI Calculator Example & Real-World Showcase)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：在專案根目錄建立 `example/` 目錄，實作高品質的「BMI 健康體位計算機」範例，包含完整的 `BmiCalculator.afg.json` 專案檔、由 `ProjectExportService` 匯出之可編譯跨平台專案原始碼，並自動化擷取 AFG 設計器真實編輯畫面與實機運行計算結果截圖，建立完整說明文件。
- **任務清單**：
  - [x] 29.1 **Phase 1: 啟動參數增強與 AST 專案檔建置 (`AFG.Desktop` & `example/`)**
    - 於 `AFG.Desktop` 實作命令列參數支援開啟指定 `.afg.json` 檔案。
    - 建立 `example/BmiCalculator/BmiCalculator.afg.json`，涵蓋完整 UI 階層、樣式、卡片與邏輯函數。
    - 撰寫單元測試驗證 `BmiCalculator.afg.json` 能透過 `AfgSerializer` 完美序列化與反序列化。
  - [x] 29.2 **Phase 2: 實際檔案生成與專案匯出建置 (`example/BmiCalculator/src/`)**
    - 透過 `ProjectExportService` 匯出 `example/BmiCalculator/src/`。
    - 完善 ViewModel 計算與體位判定邏輯。
    - 執行 `dotnet build example/BmiCalculator/src/BmiCalculator.Desktop/BmiCalculator.Desktop.csproj` 確保 0 warning 0 error。
  - [x] 29.3 **Phase 3: 真實編輯畫面與實機結果截圖 (example/BmiCalculator/screenshots/)**
    - 執行 AFG 設計器載入 BMI 範例並捕捉真實視窗截圖 `editor_design_view.png`。
    - 執行 BMI 實機視窗並捕捉計算結果截圖 `runtime_result.png`。
    - 建立 `example/BmiCalculator/README.md`，嵌入真實截圖與操作說明。
  - [x] 29.4 **Phase 4: 全方案測試、技術文件更新與 Git Commit**
    - 執行全專案單元測試，確保 100% 通過（>348 測試無失敗）。
    - 更新 `plan.md` 標記 Phase 29 完成並執行 Git Commit。


### 🔹 階段 30~37：擴充 7 大核心實機範例專案 (Examples Expansion)
- [x] **階段狀態：已完成 (Completed)**
- **目標**：擴充 `example/` 目錄，建立涵蓋基本元件、對話框系統、圖片縮放、擴充圖形函數、高效繪圖與 C++ Skia 橋接、多媒體控制項、多語言分散式協同運算等 7 大範例，包含 `.afg.json` 專案檔、可編譯方案原始碼、Win32 真實視窗像素截圖與手冊。
- **任務清單**：
  - [x] **Phase 30: 基本常見控制項展示 (`example/BasicControlsShowcase`)**
    - 建立 `BasicControlsShowcase.afg.json`，涵蓋 TextBox, CheckBox, RadioButton, ComboBox, ListBox, Slider, ProgressBar, DatePicker, TimePicker。
    - 匯出方案並實作 ViewModel 設定儲存與重設命令，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 31: 對話方塊與訊息視窗展示 (`example/DialogsShowcase`)**
    - 建立 `DialogsShowcase.afg.json`，配置 MessageBox, OpenFileDialog, SaveFileDialog 與 IDialogService。
    - 匯出方案並實作對話框觸發與日誌紀錄邏輯，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 32: PictureBox / Image 圖片展示與縮放模式 (`example/PictureBoxShowcase`)**
    - 建立 `PictureBoxShowcase.afg.json`，支援 4 種 Stretch 縮放模式切換。
    - 匯出方案並以 WriteableBitmap 產生高對比棋盤光譜測試卡，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 33: 擴充圖形函數與向量繪圖應用 (`example/VectorGraphicsShowcase`)**
    - 建立 `VectorGraphicsShowcase.afg.json`，呈現複合圓角、多層立體陰影、霓虹光暈與動態長條圖。
    - 匯出方案並實作振幅拉桿與隨機資料命令，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 34: 表單高效繪圖與橋接 C++ 運算 (`example/HighPerformanceDrawingShowcase`)**
    - 建立 `HighPerformanceDrawingShowcase.afg.json`，宣告 C++ 原生波形填充 LogicFunction。
    - 匯出方案，包含 C# WriteableBitmap 記憶體直接寫入與 C++ Native 模組，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 35: 多媒體控制項應用 (`example/MediaPlayerShowcase`)**
    - 建立 `MediaPlayerShowcase.afg.json`，配置 MediaPlayerControl、傳輸控制列與音量進度拉桿。
    - 匯出方案並實作 Play/Pause/Stop 播放控制邏輯，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 36: 多語言交互協同運算展示 (`example/MultiLanguageInteropShowcase`)**
    - 建立 `MultiLanguageInteropShowcase.afg.json`，配置 F#、VB.NET 與 C++ 三組邏輯函數。
    - 匯出方案包含 C# 主專案、F# 函數式專案、VB.NET 商業規則專案與 C++ 原生模組，`dotnet build` 0 warning 0 error。
    - 擷取真實編輯器畫面與實機執行截圖，建立 `README.md`。
  - [x] **Phase 37: 整合測試、方案驗證與 Git Commit**
    - AST 序列化測試 (`ShowcaseExamplesTests`) 與匯出測試 (`ShowcaseExamplesExportTests`) 100% 通過。
    - 全方案 Release 編譯 `/warnaserror` 0 Warning, 0 Error。
    - 建立 `tools/capture_showcases.ps1` 自動化視窗擷取引擎。
    - 執行 Git Commit。

---
### 🔹 階段 38：多表單完整設計工作流、導覽事件 AST、三語言程式碼生成與互動預覽
- [x] **階段狀態：已完成**
- **目標**：補齊階段 9.1 尚未串接的設計器多表單工作流、導覽事件 AST、專案驗證、三語言 MVVM / Hybrid / Code-Behind 導覽程式碼生成、統一執行期導覽服務以及 `FormPreviewWindow` 即時互動多表單預覽，採 TDD 開發並維持全方案 > 95% 行與分支覆蓋率。
- **任務清單**：
  - [x] 38.1 **`AFG.Core` 模型、序列化與驗證**：新增 `NavigationMode`、`NavigationActionDefinition`、`EventMappingDefinition.Navigation`、`AfgSerializer.SerializeProject` / `DeserializeProject`（舊版單表單自動升級）與 `AstValidator.ValidateProject`（`AFG401`–`AFG405`）。
  - [x] 38.2 **`AFG.Generators` 導覽程式碼生成與統一服務模板**：升級 C#、F#、VB.NET 的 `INavigationService`、`IWindowNavigationService`、`INavigationAware` 與 `DesktopWindowNavigationService`（`.Android` 自動降級 `NavigateTo`；F# 採用字串鍵 `viewRegistry`），同步串接三語言 ViewModel 與 Code-Behind View 生成器（含 VB 保留字跳脫與去重注入）。
  - [x] 38.3 **`AFG.Shared` & `AFG.Desktop` 設計器與互動預覽**：實作 `CanvasViewModel.SwitchDocument` 獨立歷史堆疊、`MainViewModel` 多表單狀態／4 點連動重新命名／智慧存檔／多表單匯出、`MainView.axaml` 水平表單分頁列與重新命名對話框、`InspectorView.axaml` 導覽動作設定區、`FormRuntimePreviewBuilder` 導覽回呼重載與 `FormPreviewWindow` 多表單互動預覽。
  - [x] 38.4 **驗證結果**：`Release /warnaserror` 0 Warning / 0 Error；6 個真實跨語言匯出多表單專案通過 `dotnet build -c Release`；全方案測試 **504/504 通過（0 失敗、0 跳過）**；合併覆蓋率 **Line 98.58% (20549/20844) / Branch 95.26% (8599/9027)**（`AFG.Core` 99.65% L / 95.55% B、`AFG.Desktop` 99.31% L / 96.55% B、`AFG.Generators` 99.08% L / 95.20% B、`AFG.Shared` 97.65% L / 95.15% B）。

---

## 4. 驗證標準與品質指標

1. **單元測試覆蓋率**：所有純函式、AST 操作、歷史堆疊、生成器與序列化演算法 100% 覆蓋。
2. **零警告與零錯誤**：`dotnet build` 與 `dotnet test` 保持 0 Error, 0 Warning。
3. **實體跨平台編譯保障**：匯出之專案在 Windows / macOS / Linux 平台均可一鍵執行 `dotnet run` 成功啟動，且在具備 Android SDK 之環境下可成功建置產出 APK 檔案；支援之 C#、F#、VB.NET 專案均可 100% 通過 `dotnet build`。




