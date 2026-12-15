# Android Build, ADB & Emulator Runtime Verification Report

**Timestamp:** `2026-12-16T01:05:18+08:00`  
**Verified Languages:** `CSharp`, `FSharp`, `VisualBasic` (all 31 `ControlType` variants via [`tests/fixtures/cross-platform/`](../tests/fixtures/cross-platform))

## 1. Environment & Tooling Verification

- **.NET SDK & Workload:** `.NET SDK 11.0.100` (`Microsoft.Android.Sdk.Windows 36.1.118`, `android` workload `37.2.31/11.0.100`).
- **Android SDK (`ANDROID_HOME`):** Configured Windows User `ANDROID_HOME` = `C:\Users\Willy\AppData\Local\Android\Sdk` (contains `platforms/android-34`, `android-35`, `android-36`, `build-tools/34.0.0`, `35.0.0`, `ndk/26.1.10909125`, `28.2.13676358`, `platform-tools`, `emulator`, and AVDs `pixel_5_-_api_34_0`, `Pixel_6_Pro`, `pixel_7_-_api_36_0`).
- **ADB (`PATH`):** Added `C:\Users\Willy\AppData\Local\Android\Sdk\platform-tools` to Windows User `PATH`. Verified `adb.exe` (`Android Debug Bridge version 1.0.41`, `Version 35.0.2-12147458`) and confirmed `adb logcat -d` + crash buffer capture via `adb shell log -p e -t AFG_PROBE`.
- **Emulator Setup (`pixel_5_-_api_34_0`):**
  - Windows Hyper-V excluded TCP port range (`5510–5609`) overlapped default emulator ports (`5554–5584`), causing `too many emulator instances` on default startup.
  - Launched AVD cleanly on free ports `-ports 5620,5621` (`-no-window -no-snapshot-load -no-audio -gpu swiftshader_indirect`) and connected via `adb connect localhost:5621`.
  - Device properties: `ABI=x86_64`, `SDK=34` (Android `14`), `1080x2340` @ `440dpi`.

---

## 2. APK Packaging, Execution & Logcat Verification

All 3 multi-language full-control projects (`AllControlsCsHybrid`, `AllControlsFsHybrid`, `AllControlsVbHybrid`) exported with `IncludeMobileProject: true` compiled via `dotnet build -c Release -t:SignAndroidPackage` into dual-ABI (`android-arm64;android-x64`) signed APKs with **0 errors**, installed cleanly via `adb install -r`, stayed alive in foreground, and produced **0 crashes or managed/native errors** in `adb logcat -d -b crash` and `adb logcat -d *:E`:

| Project | Package ID | APK Build Errors | Install & Launch | Scroll Survival (`pidof`) | `logcat` Errors / Crash Buffer |
| --- | --- | --- | --- | --- | --- |
| `AllControlsCsHybrid` | `com.afg.allcontrolscshybrid` | 0 | Pass | Pass (alive) | 0 |
| `AllControlsFsHybrid` | `com.afg.allcontrolsfshybrid` | 0 | Pass | Pass (alive) | 0 |
| `AllControlsVbHybrid` | `com.afg.allcontrolsvbhybrid` | 0 | Pass | Pass (alive) | 0 |

---

## 3. Defects Found & Fixed

1. **`App.GetTopLevel()` Invalid Cast on Mobile (`src/AFG.Generators/ProjectExport/ProjectExportService.cs`):**
   - Replaced `(TopLevel?)s_singleViewLifetime?.MainView` with `TopLevel.GetTopLevel(s_singleViewLifetime?.MainView)` so `DialogService` / file pickers do not throw `InvalidCastException` under `ISingleViewApplicationLifetime`.
2. **Mobile Viewport Scrolling & System Safe-Area Insets (`ProjectExportService.cs`):**
   - Added `WrapForMobileViewport(Control view)` in `App.cs`, `App.fs`, and `App.vb` for both `ISingleViewApplicationLifetime` initialization and `SetActiveView(...)`. Wraps desktop-sized forms in a bidirectional `ScrollViewer` (`HorizontalScrollBarVisibility = Auto`, `VerticalScrollBarVisibility = Auto`, top-left content alignment) and tracks `TopLevel.GetTopLevel(scrollViewer)?.InsetsManager` (`SafeAreaPadding` & `SafeAreaChanged`) to prevent clipping and status/navigation bar overlap.
   - Added `<item name="android:fitsSystemWindows">true</item>` to generated Android `styles.xml` across C#, F#, and VB.
3. **`DataGrid` Theme & Theme Variant Consistency (`ProjectExportService.cs`):**
   - Conditionally loaded `avares://Avalonia.Controls.DataGrid/Themes/Fluent.xaml` via `StyleInclude` when `hasDataGrid` is true across C#, F#, and VB, and aligned `ThemeVariant.Dark` in `App.fs` and `App.vb`.
4. **Release APK ABI & Reflection Binding Stability (`ProjectExportService.cs`):**
   - Added `<RuntimeIdentifiers>android-arm64;android-x64</RuntimeIdentifiers>`, `<PublishTrimmed>false</PublishTrimmed>`, and `<RunAOTCompilation>false</RunAOTCompilation>` to exported `*.Android.csproj` files so Release APKs package both ARM64 device and x86_64 emulator native libs and preserve reflection-based MVVM bindings (`DataGrid`, `FSharp.Core`, `Microsoft.VisualBasic`).
5. **F# & VB ViewModel AST Initial Value Extraction (caught via emulator `screencap`):**
   - Visual inspection of initial F# and VB screenshots revealed blank button text (`Submit`), empty `TextBox`/`TextBlock` (`InitialText`), unchecked `Agree Terms`, and zeroed `Slider` because `FSharpViewModelGenerator` and `VisualBasicViewModelGenerator` omitted initial AST values.
   - Added `ExtractFSharpInitialValue` in `FSharpViewModelGenerator.cs` and `ExtractVBInitialValue` in `VisualBasicViewModelGenerator.cs` (`Text`, `Content`, `IsChecked`, `AutoPlay`, `IsLooping`, `Value`, `Volume`, `Position`, and `MediaPlayer.Source`), rebuilt, and confirmed via updated `screencap` inspection that C#, F#, and VB now render identically.

---

## 4. Visual Rendering Inspection Summary (`adb screencap`)

Screenshots captured after splash completion (`MainActivity` focused) and horizontal/vertical pan gestures confirmed:
- Status bar (`12:50`–`12:59`) and bottom navigation pill are unobstructed (`fitsSystemWindows` + `SafeAreaPadding`).
- Horizontal and vertical `ScrollViewer` scrollbars appear automatically for the `1280x960` canvas and pan cleanly across quadrants.
- Visible controls verified in rendered pixels across C#, F#, and VB: `Submit` button, `InitialText` `TextBlock` & `TextBox`, checked `Agree Terms` `CheckBox`, `Option A` `RadioButton`, centered `Slider` (`50`), `ProgressBar` (`75`), `ComboBox`, `TimePicker` (`12 | 00`), rounded `CardBorder` with `Inside Border` button, `Verifier Console` (`DebugConsole` with `Clear`), gradient `Image` & `PictureBox`, and `MediaPlayerControl` (`Play`/`Stop`/seek bar).

---

## 5. Full Solution Test Results (Post-Final Edit)

- `dotnet build AvaloniaFormGenerator.slnx -c Release`: **0 Warning(s), 0 Error(s)**
- `dotnet test AvaloniaFormGenerator.slnx -c Release`: **426 / 426 PASSED, 0 Failed, 0 Skipped**
  - `AFG.Core.Tests.dll`: `290 / 290 PASSED`
  - `AFG.Generators.Tests.dll`: `136 / 136 PASSED` (includes all `Android` APK build integration tests and newly added C#/F#/VB Android & AST initial-value regression tests)
