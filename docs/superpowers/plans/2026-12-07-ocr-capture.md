# OCR Capture Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans
> to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Add offline Windows OCR to Hangline's region capture and existing
image cards, then deploy it under `D:\AAA_browser_source`.

**Architecture:** A standalone `OcrService` converts a PNG to a WinRT
`SoftwareBitmap` and calls `Windows.Media.Ocr.OcrEngine`. `OcrResultWindow`
presents selectable text. `AppServices` owns capture-to-OCR orchestration and a
new re-bindable shortcut.

**Tech Stack:** C# 12, WPF, .NET 8 Windows 10.0.19041, Windows.Media.Ocr,
xUnit.

## Global Constraints

- OCR must work offline.
- Preserve the existing screenshot flow and line behavior.
- Keep all existing 123 tests passing.
- Deploy under `D:\AAA_browser_source`.
- Stop and uninstall Clothesline only after the new build is verified.

---

### Task 1: Windows OCR Service

**Files:**
- Create: `src/Hangline/Ocr/OcrService.cs`
- Create: `tests/Hangline.Tests/OcrServiceTests.cs`

**Interfaces:**
- `Task<OcrReadResult> OcrService.ReadAsync(string imagePath)`
- `OcrReadResult.Text`, `.LanguageTag`, `.LineCount`
- `OcrService.IsAvailable`

- [ ] Write a failing test that renders `Hangline OCR 123` into a PNG and
  asserts OCR text contains `123`.
- [ ] Run `dotnet test --filter OcrServiceTests` and verify RED.
- [ ] Implement language selection: `zh-Hans`, then user profile, then first
  available recognizer.
- [ ] Decode PNG with `BitmapDecoder` and `GetSoftwareBitmapAsync`, call
  `RecognizeAsync`, and join recognized lines with `Environment.NewLine`.
- [ ] Re-run the OCR test and verify GREEN.
- [ ] Commit.

### Task 2: OCR Result Window And Card Action

**Files:**
- Create: `src/Hangline/Overlay/OcrResultWindow.cs`
- Modify: `src/Hangline/Line/CardGestures.cs`
- Modify: `src/Hangline/Resources/Strings.resx`
- Modify: `src/Hangline/Resources/Strings.zh-Hans.resx`

**Interfaces:**
- `OcrResultWindow(string path, OcrReadResult result)`
- Card menu item "Recognize text"

- [ ] Add localized strings for OCR, Copy All, Close, language, empty result,
  and OCR failure.
- [ ] Add a topmost WPF result window with selectable text and Copy All.
- [ ] Add "Recognize text" to the image card context menu and disable it for
  recordings.
- [ ] Add a test for OCR result text formatting.
- [ ] Run all tests and verify GREEN.
- [ ] Commit.

### Task 3: OCR Shortcut, Tray Menu, And Capture Flow

**Files:**
- Modify: `src/Hangline/Shell/AppServicesInputs.cs`
- Modify: `src/Hangline/Shell/AppServicesCommands.cs`
- Modify: `src/Hangline/Shell/SettingsStore.cs`
- Modify: `src/Hangline/Shell/SettingsWindow.cs`
- Modify: `src/Hangline/Shell/MenuBuilder.cs`
- Modify: `tests/Hangline.Tests/SettingsTests.cs`

**Interfaces:**
- `AppServices.Ocr = "ocr"`
- Default shortcut: `Ctrl+Alt+Shift+O`
- `CaptureRegionForOcr()` captures, hangs, then opens OCR results.

- [ ] Add settings test proving the OCR shortcut round-trips and defaults to
  `Ctrl+Alt+Shift+O`; verify RED then GREEN.
- [ ] Bind the OCR shortcut through the existing `HotKeyManager`.
- [ ] Add tray item "Capture text with OCR".
- [ ] Add an OCR shortcut row to the Settings window.
- [ ] Ensure OCR failure logs and displays a result-window error.
- [ ] Run all tests and verify GREEN.
- [ ] Commit.

### Task 4: Publish, Replace Clothesline, And Verify

**Files:**
- Publish: `D:\AAA_browser_source\Hangline\publish`

- [ ] Run `dotnet test` with the installed .NET 8 SDK.
- [ ] Run `scripts/publish.ps1`.
- [ ] Launch Hangline and verify the tray icon and OCR shortcut registration.
- [ ] Verify OCR against a generated image and against a real region capture.
- [ ] Stop Clothesline and remove its startup entry.
- [ ] Recycle the Clothesline executable/package and leave Hangline running.
- [ ] Report final paths, process ID, and OCR shortcut.
