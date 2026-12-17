# SerialPortShowcase — 跨平台序列埠元件通訊範例

本範例展示如何使用 **Avalonia Form Generator (AFG)** 生成支援 `ISerialPortService` / `SerialPortService`（底層封裝 `System.IO.Ports.SerialPort`）的跨平台桌面應用程式，示範 **Windows COM 埠** 與 **Linux / Raspberry Pi UART (`/dev/tty*` / PTY)** 的列舉、連線、文字傳輸、接收事件與錯誤處理。

## 功能亮點

- **條件式套件注入**：僅當 AFG AST 包含 `SerialPortService` 元件時，才自動於 `.Shared` 專案加入 `System.IO.Ports` 套件參考，保持無硬體專案零冗餘依賴。
- **跨平台裝置探索 (`GetAvailablePorts`)**：於 Windows 透過 `SerialPort.GetPortNames()` 探索 COM 埠；於 Linux 額外掃描 `/dev/ttyUSB*`、`/dev/ttyACM*`、`/dev/ttyAMA*` 與 `/dev/rfcomm*`。
- **安全非同步事件回報**：所有 `DataReceived` 與 `ErrorReceived` 皆妥善封裝並透過 `Dispatcher.UIThread` 安全更新 ViewModel 與 `DebugConsole`。
- **無頭 CLI 自測模式**：支援 `--serial-list` 與 `--serial-loopback <portA> <portB> <baud>` 進行雙向 UART / PTY 驗證。

## 畫面預覽

| 設計檢視 (`editor_design_view`) | 執行結果 (`runtime_result`) |
| :---: | :---: |
| ![Editor Design View](screenshots/editor_design_view.png) | ![Runtime Result](screenshots/runtime_result.png) |

## 快速開始

### 1. 建置與執行桌面應用程式

```bash
dotnet build SerialPortShowcase.slnx -c Release
dotnet run --project src/SerialPortShowcase.Desktop/SerialPortShowcase.Desktop.csproj -c Release
```

### 2. 列舉序列埠與錯誤防護驗證

```bash
dotnet run --project src/SerialPortShowcase.Desktop/SerialPortShowcase.Desktop.csproj -c Release -- --serial-list
```

### 3. Linux / Raspberry Pi (`<PI_HOST>`) PTY 雙向通訊測試

將兩個虛擬序列端點 (`<PTY_A>`, `<PTY_B>`) 進行雙向通訊測試：

```bash
dotnet run --project src/SerialPortShowcase.Desktop/SerialPortShowcase.Desktop.csproj -c Release -- --serial-loopback /dev/pts/1 /dev/pts/2 115200 "AFG-SERIAL-PING"
```
