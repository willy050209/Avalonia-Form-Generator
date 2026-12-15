# Cross-Platform Control & Export Verification Report

**Timestamp (UTC):** `2026-12-15T15:36:58Z`  
**Verifier Tool:** [`tools/AFG.CrossPlatformVerifier`](../tools/AFG.CrossPlatformVerifier/AFG.CrossPlatformVerifier.csproj)  
**Fixtures:** [`tests/fixtures/cross-platform/`](../tests/fixtures/cross-platform)

## 1. Executive Summary

A full end-to-end verification of all **31 `ControlType` variants** in `AFG.Core` was executed across **Windows (`win-x64`)**, **WSL (`linux-x64`)**, and **Raspberry Pi 4 (`linux-arm64`)**:

- **Matrix:** 9 exported solutions per platform (`CSharp`, `FSharp`, `VisualBasic` × `Hybrid`, `CodeBehind`, `PureMvvm`), each embedding multi-language `LogicServices` (`CSharp`, `FSharp`, `VisualBasic`, and native `Cpp` shared library + P/Invoke bridges) and `LogicFunction` AST nodes.
- **Pipeline per combination:** Programmatic `.afg.json` serialization (`AfgSerializer`) → AST validation (`AstValidator`) → solution export (`ProjectExportService`, desktop + shared + logic projects, `IncludeMobileProject: false`) → `.NET 10` Release build (`dotnet build`) + native C++ CMake shared library build → attached **Avalonia Headless + Skia** runtime harness executing **8 control & service verification suites**.
- **Result:** **27 / 27 runs PASSED (9/9 Windows, 9/9 WSL, 9/9 Raspberry Pi 4)** with zero runtime failures across all platforms.
- **Unit & Regression Tests (Release, `FullyQualifiedName!~Android`):** **416 / 416 PASSED** (`AFG.Core.Tests`: 290 passed, 0 failed; `AFG.Generators.Tests`: 126 passed, 0 failed).

---

## 2. Platform Environments & Hardware Telemetry

| Platform | OS Description | Arch | .NET Runtime | C++ Toolchain | `Vector.IsHardwareAccelerated` | `Vector<byte>.Count` | Result |
| --- | --- | --- | --- | --- | --- | --- | --- |
| **Windows** | `Microsoft Windows 10.0.26300` | `X64` | `.NET 10.0.15` | `windows-msvc-cmake` | `True` | `32` (256-bit AVX2) | **9 / 9 PASSED** |
| **WSL (Ubuntu)** | `Ubuntu 24.04.3 LTS` | `X64` | `.NET 10.0.1` (SDK `10.0.101`) | `unix-cmake` (`cmake 3.28.3`, `g++ 16.0.1`) | `True` | `32` (256-bit AVX2) | **9 / 9 PASSED** |
| **Raspberry Pi 4** | `Debian GNU/Linux 13 (trixie)` (`6.12.75+rpt-rpi-v8`) | `Arm64` | `.NET 10.0.5` (SDK `10.0.201`) | `unix-cmake` (`cmake 3.31.6`, `g++ 14.2.0`) | `True` | `16` (128-bit NEON) | **9 / 9 PASSED** |

### Raspberry Pi 4 Telemetry (`<PI_USER>@<PI_HOST>` via `USB-LinkLocal`)

- Measured with `measure_run.py` (`resource.getrusage(RUSAGE_CHILDREN)`) using an isolated offline NuGet package feed (`offline-afg`):
  - **Wall Time (`wall_sec`):** `502.248 s` (all 9 full solution restores, MSBuild builds, CMake C++ builds, and Headless Skia runs)
  - **CPU Time (`user_sec` / `sys_sec`):** `483.603 s` / `44.941 s`
  - **Peak RSS (`max_rss_kb`):** `258,972 KB` (`252.90 MB`)
  - **SoC Temperature:** `46.7'C` before → `50.6'C` after (`vcgencmd measure_temp`)
  - **Throttling Flags:** `throttled=0x0` before → `throttled=0x0` after (`vcgencmd get_throttled`, zero thermal or under-voltage throttling)

---

## 3. Runtime Verification Coverage (8 Check Suites per Combination)

Every exported solution ran under Avalonia Headless + Skia and verified all 8 suites:

1. `DI_And_Navigation_And_ViewModel`: DI container resolution, `View` / `ViewModel` instantiation for the target `ArchitectureMode` and `TargetLanguage`.
2. `Layout_Containers_Tree`: Visual tree instantiation and child population across `Canvas`, `Grid`, `StackPanel`, `DockPanel`, `WrapPanel`, `Border`, and `ScrollViewer`.
3. `Basic_Controls_And_Bindings`: Runtime properties and bindings across interactive & data controls (`Button`, `TextBlock`, `TextBox`, `CheckBox`, `RadioButton`, `ComboBox`, `ListBox`, `Slider`, `ProgressBar`, `DatePicker`, `TimePicker`, `DataGrid`).
4. `Image_And_PictureBox_Controls`: `Image`, `PictureBox` (`InitBitmap`), and asset-backed `PictureBox` loading.
5. `BitmapExtensions_Pixel_And_Simd_Filters`: All 4 `PixelProcessingMode` paths and convolution kernels on `BitmapHelper` with SIMD acceleration (`Vector.IsHardwareAccelerated=True`).
6. `MediaPlayerControl_Methods`: Lifecycle & control methods (`LoadAsync`, `Play`, `Seek`, `SetVolume`, `SetSpeedRatio`, `Pause`, `CaptureFrame`, `Stop`) across C#, F#, and VB implementations.
7. `NonVisual_Hardware_Dialogs_DebugConsole`: `DispatcherTimer`, `BackgroundWorker`, `BluetoothClient`, `SerialPortService`, `OpenFileDialog`, `SaveFileDialog`, `MessageBox`, `DebugConsole`, and `InMemoryLogService`.
8. `CrossLanguage_LogicServices_And_NativeCpp`: Cross-language DI calls (`CSharp`, `FSharp`, `VisualBasic`), native `Cpp` shared library P/Invoke calls, and AST `LogicFunction` execution returning exact expected values (`42` / `36`).

---

## 4. Per-Combination Build & Runtime Timings

### Windows (`win-x64`)

| Language | Architecture Mode | Build | Native Method | Runtime | Checks | `dotnet` (ms) | `cpp` (ms) | Harness Run (ms) |
| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: |
| CSharp | Hybrid | PASS | `windows-msvc-cmake` | PASS | 8/8 | 5,526 | 6,684 | 2,848 |
| CSharp | CodeBehind | PASS | `windows-msvc-cmake` | PASS | 8/8 | 2,735 | 6,020 | 2,724 |
| CSharp | PureMvvm | PASS | `windows-msvc-cmake` | PASS | 8/8 | 2,368 | 6,085 | 2,866 |
| FSharp | Hybrid | PASS | `windows-msvc-cmake` | PASS | 8/8 | 3,243 | 6,032 | 2,757 |
| FSharp | CodeBehind | PASS | `windows-msvc-cmake` | PASS | 8/8 | 3,009 | 6,068 | 2,725 |
| FSharp | PureMvvm | PASS | `windows-msvc-cmake` | PASS | 8/8 | 3,136 | 6,033 | 2,749 |
| VisualBasic | Hybrid | PASS | `windows-msvc-cmake` | PASS | 8/8 | 1,969 | 5,920 | 2,902 |
| VisualBasic | CodeBehind | PASS | `windows-msvc-cmake` | PASS | 8/8 | 2,087 | 6,024 | 2,701 |
| VisualBasic | PureMvvm | PASS | `windows-msvc-cmake` | PASS | 8/8 | 1,916 | 5,910 | 2,742 |

### WSL (`Ubuntu 24.04.3 LTS`, `linux-x64`)

| Language | Architecture Mode | Build | Native Method | Runtime | Checks | `dotnet` (ms) | `cpp` (ms) | Harness Run (ms) |
| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: |
| CSharp | Hybrid | PASS | `unix-cmake` | PASS | 8/8 | 9,229 | 4,278 | 1,248 |
| CSharp | CodeBehind | PASS | `unix-cmake` | PASS | 8/8 | 2,599 | 5,080 | 1,169 |
| CSharp | PureMvvm | PASS | `unix-cmake` | PASS | 8/8 | 2,564 | 3,973 | 1,340 |
| FSharp | Hybrid | PASS | `unix-cmake` | PASS | 8/8 | 7,109 | 5,223 | 1,148 |
| FSharp | CodeBehind | PASS | `unix-cmake` | PASS | 8/8 | 4,310 | 4,320 | 1,084 |
| FSharp | PureMvvm | PASS | `unix-cmake` | PASS | 8/8 | 5,273 | 4,131 | 1,127 |
| VisualBasic | Hybrid | PASS | `unix-cmake` | PASS | 8/8 | 2,341 | 5,816 | 1,186 |
| VisualBasic | CodeBehind | PASS | `unix-cmake` | PASS | 8/8 | 2,355 | 5,604 | 1,139 |
| VisualBasic | PureMvvm | PASS | `unix-cmake` | PASS | 8/8 | 2,296 | 4,409 | 1,123 |

### Raspberry Pi 4 (`Debian GNU/Linux 13 (trixie)`, `linux-arm64`)

| Language | Architecture Mode | Build | Native Method | Runtime | Checks | `dotnet` (ms) | `cpp` (ms) | Harness Run (ms) |
| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: |
| CSharp | Hybrid | PASS | `unix-cmake` | PASS | 8/8 | 44,396 | 2,723 | 7,944 |
| CSharp | CodeBehind | PASS | `unix-cmake` | PASS | 8/8 | 26,545 | 4,208 | 7,547 |
| CSharp | PureMvvm | PASS | `unix-cmake` | PASS | 8/8 | 23,209 | 6,358 | 8,963 |
| FSharp | Hybrid | PASS | `unix-cmake` | PASS | 8/8 | 35,693 | 3,636 | 9,887 |
| FSharp | CodeBehind | PASS | `unix-cmake` | PASS | 8/8 | 32,463 | 4,407 | 8,990 |
| FSharp | PureMvvm | PASS | `unix-cmake` | PASS | 8/8 | 33,850 | 3,624 | 8,739 |
| VisualBasic | Hybrid | PASS | `unix-cmake` | PASS | 8/8 | 21,467 | 2,749 | 8,867 |
| VisualBasic | CodeBehind | PASS | `unix-cmake` | PASS | 8/8 | 21,920 | 2,878 | 8,316 |
| VisualBasic | PureMvvm | PASS | `unix-cmake` | PASS | 8/8 | 20,880 | 2,678 | 8,418 |

---

## 5. Generator & Export Defects Fixed

1. **C# Markup (`CSharpMarkupViewGenerator`, `AvaloniaMarkupExtensionsSource`, `MvvmViewModelGenerator`):**
   - Emitted `.Content(...)` for `ScrollViewer` instead of `.Children(...)`, and `.Minimum(...)` / `.Maximum(...)` for `Slider` and `ProgressBar`.
   - Added `.Minimum(double)`, `.Maximum(double)`, `.SelectedDate(...)` (`DatePicker`), `.SelectedTime(...)` (`TimePicker`), and relaxed `ItemsSource`/`SelectedItem`/`SelectedIndex` extension constraints with `AvaloniaPropertyRegistry` fallback.
   - Mapped `AFG.Core.Enums.MediaState` cleanly to `MediaState` in exported ViewModels.
2. **F# & Visual Basic Generators (`FSharpViewGenerator`, `FSharpViewModelGenerator`, `VisualBasicViewGenerator`, `VisualBasicViewModelGenerator`):**
   - Fixed `PureMvvm` undeclared backing field assignments and filtered non-visual components from visual container trees.
   - Added `DataGrid` and `DebugConsole` generation, `Border.Child` vs `ScrollViewer.Content` container emission, `CodeBehind` event wiring, float `TimeSpan.FromMilliseconds(50.0)`, and property type guards.
   - Resolved `FS0072` in `FSharpViewModelGenerator` by hoisting non-visual `let` command bindings before `do`.
   - Resolved `BC30561` in `VisualBasicViewGenerator` by qualifying `Services.OpenFileDialog`, `Services.SaveFileDialog`, and `Services.MessageBox`.
3. **Cross-Language Logic & Project Export (`CppLogicGenerator`, `FSharpLogicGenerator`, `ProjectExportService`):**
   - Added F# extern P/Invoke type mapping (`GetFSharpExternType` / `BuildFSharpPinvokeParams`), `FSharpLogicGenerator(..., interfaceOnly: true)`, and multi-file C++ aggregation via `GenerateNativeCMake(string, IEnumerable<string>)`.
   - Added conditional `Avalonia.Controls.DataGrid` package references, forward-slash `/` project path normalization, complete `MediaPlayerControl.fs`/`.vb` APIs, and `Services/PlatformServices` registration for F# and VB.
4. **Regression Tests Added (`tests/AFG.Generators.Tests/`):**
   - Added targeted regression `[Fact]` / `[Theory]` cases across `CSharpMarkupViewGeneratorTests.cs`, `MvvmViewModelGeneratorTests.cs`, `FSharpGeneratorTests.cs`, `VisualBasicGeneratorTests.cs`, `LogicServiceGeneratorTests.cs`, and `ProjectExportServiceTests.cs`.

---

## 6. Reproduction Commands

```powershell
# 1. Run full solution unit & regression tests (excluding Android)
dotnet test AvaloniaFormGenerator.slnx --filter "FullyQualifiedName!~Android" -c Release

# 2. Run all 9 cross-platform export, build, CMake & Avalonia Headless runtime checks
dotnet run --project tools/AFG.CrossPlatformVerifier -c Release
```
