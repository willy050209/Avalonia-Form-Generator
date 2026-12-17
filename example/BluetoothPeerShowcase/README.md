# BluetoothPeerShowcase — 跨平台雙裝置藍牙 RFCOMM 通訊範例

本範例展示如何使用 **Avalonia Form Generator (AFG)** 生成純淨 MVVM / Hybrid 架構專案，並透過內建的跨平台原生藍牙服務 (`IBluetoothClient` / `BluetoothClient`) 在 **Windows** 與 **Raspberry Pi 4 (Linux BlueZ)** 之間建立雙向 Classic Bluetooth RFCOMM 通訊。

## 功能亮點

- **零外部 NuGet 依賴**：Windows 使用 Winsock2 (`ws2_32.dll`, `AF_BTH`) 與 `bthprops.cpl` 裝置探索；Linux / Raspberry Pi 使用 `libc` (`AF_BLUETOOTH`, `BTPROTO_RFCOMM`) 與 `bluetoothctl` 裝置探索。
- **完整雙向角色 (Peer-to-Peer)**：同一套匯出程式碼可同時作為 **RFCOMM Server (`StartListening`)** 或 **RFCOMM Client (`Connect`)**，支援雙向 UTF-8 資料傳輸。
- **無頭 CLI 自測模式**：支援 `--bt-discover`、`--bt-server`、`--bt-client` 與 `--bt-loopback` 進行自動化連線驗證。
- **內建即時除錯主控台 (`DebugConsole`)**：於 UI 底部即時顯示探索、連線、TX/RX 位元組與錯誤日誌。

## 畫面預覽

| 設計檢視 (`editor_design_view`) | 執行結果 (`runtime_result`) |
| :---: | :---: |
| ![Editor Design View](screenshots/editor_design_view.png) | ![Runtime Result](screenshots/runtime_result.png) |

## 快速開始

### 1. 建置與執行桌面應用程式

```bash
dotnet build BluetoothPeerShowcase.slnx -c Release
dotnet run --project src/BluetoothPeerShowcase.Desktop/BluetoothPeerShowcase.Desktop.csproj -c Release
```

### 2. 跨裝置 RFCOMM 雙向通訊測試

在 **Device A (例如 Raspberry Pi 4)** 啟動 RFCOMM 伺服端（Channel 4）：

```bash
dotnet run --project src/BluetoothPeerShowcase.Desktop/BluetoothPeerShowcase.Desktop.csproj -c Release -- --bt-server 4 30
```

在 **Device B (例如 Windows)** 連線並傳送訊息（請先確認雙方已在系統層完成藍牙配對）：

```bash
dotnet run --project src/BluetoothPeerShowcase.Desktop/BluetoothPeerShowcase.Desktop.csproj -c Release -- --bt-client <PI_BT_MAC> 4 "Hello from Windows AFG"
```

反向測試（Windows 作為 Server Channel 5、Raspberry Pi 4 作為 Client）：

```bash
# Windows
dotnet run --project src/BluetoothPeerShowcase.Desktop/BluetoothPeerShowcase.Desktop.csproj -c Release -- --bt-server 5 30

# Raspberry Pi 4 (<PI_HOST>)
dotnet run --project src/BluetoothPeerShowcase.Desktop/BluetoothPeerShowcase.Desktop.csproj -c Release -- --bt-client <WIN_BT_MAC> 5 "Hello from Pi 4 AFG"
```

### 3. 無頭 Loopback 快速驗證

```bash
dotnet run --project src/BluetoothPeerShowcase.Desktop/BluetoothPeerShowcase.Desktop.csproj -c Release -- --bt-loopback "AFG Loopback OK"
```
