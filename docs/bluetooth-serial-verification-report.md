# 藍牙 (`BluetoothClient`) 與序列埠 (`SerialPortService`) 跨平台升級與實機驗證報告

## 1. 變更摘要與架構升級

本次為 **Avalonia Form Generator (AFG)** 完整升級 `BluetoothClient` 與 `SerialPortService` 兩項硬體通訊元件，涵蓋 **C#、F#、Visual Basic** 三種匯出語言：

### 1.1 原生跨平台藍牙 RFCOMM (`IBluetoothClient` / `BluetoothClient`)
- **實作位置**：[HardwareServicesSource.cs](file:///D:/program/CS/Avalonia-Form-Generator/src/AFG.Generators/ProjectExport/HardwareServicesSource.cs) 與 [ProjectExportService.cs](file:///D:/program/CS/Avalonia-Form-Generator/src/AFG.Generators/ProjectExport/ProjectExportService.cs)。
- **Windows 原生層（零外部 NuGet 依賴）**：使用 Winsock2 `ws2_32.dll` (`AF_BTH = 32`, `BTHPROTO_RFCOMM = 3`) 實作 RFCOMM 伺服端監聽 (`StartListening`) 與客戶端連線 (`Connect`)，並使用 `bthprops.cpl` (`BluetoothFindFirstDevice` / `BluetoothFindNextDevice`) 實作已配對裝置探索 (`DiscoverDevices`)。
- **Linux / Raspberry Pi 原生層**：使用 `libc` (`AF_BLUETOOTH = 31`, `BTPROTO_RFCOMM = 3`) 實作 `AF_BLUETOOTH` RFCOMM Socket Server/Client 與接收執行緒，並透過 `bluetoothctl devices` 探索已配對藍牙裝置。
- **無頭測試支援**：內建 `loopback://` / `sim://` 本地回環模式，供無藍牙硬體環境或 CI 測試驗證事件流 (`Connected`、`DataReceived`、`Disconnected`)。

### 1.2 跨平台序列埠服務 (`ISerialPortService` / `SerialPortService`)
- **條件式套件注入**：在 [PackageVersions.cs](file:///D:/program/CS/Avalonia-Form-Generator/src/AFG.Generators/Constants/PackageVersions.cs) 新增 `SystemIoPorts = "10.0.1"`，並於 `ProjectExportService.cs` 僅在 AST 包含 `ControlType.SerialPortService` / `ISerialPortService` 時才於 `.Shared` 專案注入 `<PackageReference Include="System.IO.Ports" Version="10.0.1" />`；未含序列埠元件之專案不引入該相依。
- **跨平台埠位列舉 (`GetAvailablePorts`)**：整合 `System.IO.Ports.SerialPort.GetPortNames()` 與 Linux `/dev/ttyUSB*`、`/dev/ttyACM*`、`/dev/ttyAMA*`、`/dev/rfcomm*` 裝置節點探索。
- **實機發現與 Linux 3-Wire UART / PTY 相容修正**：
  - 於 Raspberry Pi 4 實測時發現：匯出程式預設於 `SerialPort.Open()` 前強制設定 `DtrEnable = true` / `RtsEnable = true`，在 3-wire UART（如 `/dev/ttyS0`）或虛擬終端 PTY (`/dev/pts/*`) 上會觸發 `Inappropriate ioctl for device` (`ENOTTY`)；此外 `.NET` `System.IO.Ports` 於開啟 `/dev/pts/*` 時亦會呼叫數據機控制腳位 `ioctl`。
  - **修正方案**：移除強制 `DtrEnable`/`RtsEnable` 初始化；在 `OperatingSystem.IsLinux()` 且目標檔案存在（如 `/dev/pts/*` 或回報 `ioctl` 錯誤）時，平滑切換至 POSIX `FileStream` 讀寫通道搭配 `libc` `poll()` (50ms timeout) 背景接收執行緒，同時保留不存在路徑（如 `/dev/ttyNONEXISTENT99`、`COM99`）立即觸發 `ErrorReceived` 之防護。

---

## 2. 新增展示範例與畫面預覽

依專案展示範例標準建構兩個獨立範例專案（含 `ShowcaseBuilder.cs`、`.afg.json`、`.slnx`、`src/`、`README.md` 與無頭 Skia 渲染截圖）：

1. **`example/BluetoothPeerShowcase`** — 雙裝置 Classic Bluetooth RFCOMM 展示範例
   - AST 建構器：[ShowcaseBuilder.cs](file:///D:/program/CS/Avalonia-Form-Generator/example/BluetoothPeerShowcase/ShowcaseBuilder.cs)
   - ViewModel 與無頭 CLI：[BluetoothPeerShowcaseViewModel.cs](file:///D:/program/CS/Avalonia-Form-Generator/example/BluetoothPeerShowcase/src/BluetoothPeerShowcase.Shared/ViewModels/BluetoothPeerShowcaseViewModel.cs)、[Program.cs](file:///D:/program/CS/Avalonia-Form-Generator/example/BluetoothPeerShowcase/src/BluetoothPeerShowcase.Desktop/Program.cs)
   - 說明與截圖：[README.md](file:///D:/program/CS/Avalonia-Form-Generator/example/BluetoothPeerShowcase/README.md)

2. **`example/SerialPortShowcase`** — 跨平台序列埠展示範例
   - AST 建構器：[ShowcaseBuilder.cs](file:///D:/program/CS/Avalonia-Form-Generator/example/SerialPortShowcase/ShowcaseBuilder.cs)
   - ViewModel 與無頭 CLI：[SerialPortShowcaseViewModel.cs](file:///D:/program/CS/Avalonia-Form-Generator/example/SerialPortShowcase/src/SerialPortShowcase.Shared/ViewModels/SerialPortShowcaseViewModel.cs)、[Program.cs](file:///D:/program/CS/Avalonia-Form-Generator/example/SerialPortShowcase/src/SerialPortShowcase.Desktop/Program.cs)
   - 說明與截圖：[README.md](file:///D:/program/CS/Avalonia-Form-Generator/example/SerialPortShowcase/README.md)

---

## 3. 實機硬體與跨平台驗證結果

### 3.1 雙裝置藍牙 RFCOMM 實測（Windows 本機 ↔ Raspberry Pi 4 `aarch64`）
兩台裝置均執行 **AFG 匯出之同一份 `BluetoothPeerShowcase.Desktop` Release 組件**（Raspberry Pi 4 使用離線 NuGet 快取原生編譯 `linux-arm64`，建置 0 警告、0 錯誤）：

| 測試項目 | 執行端與角色 | 實測結果 |
| :--- | :--- | :--- |
| 裝置探索 (`--bt-discover`) | Windows (`Intel(R) Wireless Bluetooth(R)`) | 探索 7 個裝置，含 `<PI_HOST>` (`pi`)，Exit Code 0 |
| 裝置探索 (`--bt-discover`) | Raspberry Pi 4 (`bluetoothctl`) | 探索 1 個配對裝置 (`<WIN_HOST>`)，Exit Code 0 |
| Loopback 自測 (`--bt-loopback`) | Windows 與 Raspberry Pi 4 | 雙平台皆輸出 `[BT-LOOPBACK] OK RX: ...`，Exit Code 0 |
| **雙向通訊（方向 1）** | **Pi 4 Server (`ch=4`) ← Windows Client** | Pi 4 收到 `[BT-SERVER] RX: Hello from Windows AFG` 並回傳 `ACK`；Windows 收到 `[BT-CLIENT] RX: ACK: Hello from Windows AFG`，雙方 Exit Code 0 |
| **雙向通訊（方向 2）** | **Windows Server (`ch=5`) ← Pi 4 Client** | Windows 收到 `[BT-SERVER] RX: Hello from Pi 4 AFG` 並回傳 `ACK`；Pi 4 收到 `[BT-CLIENT] RX: ACK: Hello from Pi 4 AFG`，雙方 Exit Code 0 |

### 3.2 序列埠 (`SerialPortService`) 跨平台實測
| 平台與環境 | 測試方式 | 實測結果 |
| :--- | :--- | :--- |
| **Windows 10/11 (x64)** | `SerialPortShowcase.Desktop --serial-list` | 列舉出 `COM1` (`Count=1`)；嘗試開啟不存在埠 `COM99` 正確觸發 `ErrorReceived` (`Failed to open 'COM99': Could not find file 'COM99'.`)，Exit Code 0 |
| **Raspberry Pi 4 (`linux-arm64`)** | `SerialPortShowcase.Desktop --serial-list` | 列舉出 `/dev/ttyS0` (`Count=1`)；嘗試開啟 `/dev/ttyNONEXISTENT99` 正確觸發 `ErrorReceived`，Exit Code 0 |
| **Raspberry Pi 4 (`linux-arm64` PTY 雙向實測)** | Python `os.openpty()` 雙 PTY 橋接 (`/dev/pts/0 <-> /dev/pts/1`) + `--serial-loopback ... 115200 "AFG-SERIAL-PING"` | 完整通過雙向通訊：`[SERIAL-LOOPBACK] A->B RX: AFG-SERIAL-PING`、`[SERIAL-LOOPBACK] B->A RX: ACK:AFG-SERIAL-PING` 與無效埠 `InvalidPortErrorOK`，Exit Code 0 |

*(註：實機測試完成後，Raspberry Pi 4 上暫存之 `~/afg-hw-verify` 與 `~/afg-nupkgs` 目錄已全數清除。)*

---

## 4. 自動化建置與回歸測試結果

所有測試皆於最終程式碼修改完成後重跑並全數通過：

1. **方案建置 (Release)**：
   - `dotnet build AvaloniaFormGenerator.slnx -c Release`：0 Warning(s), 0 Error(s)
   - `dotnet build example/BluetoothPeerShowcase/BluetoothPeerShowcase.slnx -c Release`：0 Warning(s), 0 Error(s)
   - `dotnet build example/SerialPortShowcase/SerialPortShowcase.slnx -c Release`：0 Warning(s), 0 Error(s)
2. **單元與整合測試 (`dotnet test AvaloniaFormGenerator.slnx --no-build --filter "FullyQualifiedName!~Android" -c Release`)**：
   - `AFG.Core.Tests`：Passed **298**, Failed 0, Skipped 0
   - `AFG.UI.Tests`：Passed **20**, Failed 0, Skipped 0
   - `AFG.Generators.Tests`：Passed **151**, Failed 0, Skipped 0（含 [ShowcaseExamplesExportTests.cs](file:///D:/program/CS/Avalonia-Form-Generator/tests/AFG.Generators.Tests/ShowcaseExamplesExportTests.cs) 19 項與 [ProjectExportServiceTests.cs](file:///D:/program/CS/Avalonia-Form-Generator/tests/AFG.Generators.Tests/ProjectExportServiceTests.cs) 新增之 C# / F# / VB 硬體服務匯出建置與 `System.IO.Ports` 條件式套件參考測試）
   - **合計**：**469 / 469 通過**（排除 Android SDK 建置過濾項；無任何失敗或跳過案例）
3. **跨平台混合架構 Harness (`dotnet run --project tools/AFG.CrossPlatformVerifier -c Release -- --filter Hybrid`)**：
   - `CSharp_Hybrid`：dotnet build + C++ CMake build + 8/8 runtime checks **PASSED**
   - `FSharp_Hybrid`：dotnet build + C++ CMake build + 8/8 runtime checks **PASSED**
   - `VisualBasic_Hybrid`：dotnet build + C++ CMake build + 8/8 runtime checks **PASSED**
