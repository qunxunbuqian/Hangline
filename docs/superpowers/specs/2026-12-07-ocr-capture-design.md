# Local OCR Capture

## Goal

Add offline OCR to Hangline so a region screenshot can be recognized as text
and copied like WeChat's text extraction flow.

## User Experience

- Press `Ctrl+Alt+Shift+O` to start a region capture for OCR.
- The tray menu also exposes "Capture text with OCR".
- The captured image still hangs on the line.
- After capture, an OCR result window opens with selectable text, the detected
  language, a Copy All button, and a Close button.
- Every image card's right-click menu exposes "Recognize text" for existing
  screenshots.
- If OCR is unavailable or the image contains no text, the result window opens
  with a clear status message rather than silently doing nothing.

## Architecture

- Use `Windows.Media.Ocr.OcrEngine`, which runs locally and requires no network
  access or API key.
- Prefer Simplified Chinese when available, then the user's profile language,
  then the first installed OCR recognizer language.
- Keep OCR independent of the capture engine:
  - `OcrService` loads an image and returns structured text.
  - `OcrResultWindow` presents the result.
  - `AppServices` and card actions decide when to invoke OCR.
- Add an OCR shortcut using the existing re-bindable shortcut system.

## Error Handling

- Missing OCR language data: show an actionable message and log the failure.
- Image load failure: log and show a short error.
- Empty recognition result: keep the result window open with "No text was
  recognized".
- OCR must never crash the line or interrupt screenshot capture.

## Deployment

- Publish Hangline self-contained under `D:\AAA_browser_source`.
- Stop Clothesline, disable its startup entry, and recycle its deployed
  executable and package.
- Launch the OCR-enabled Hangline build from its published location.

## Testing

- Unit/integration test the Windows OCR service with a generated Chinese/ASCII
  image on this machine.
- Test shortcut defaults and settings persistence for the OCR shortcut.
- Run all existing Hangline tests.
- Build and publish the app.
- Manually verify that OCR can be launched from the shortcut, tray menu, and a
  card context menu.
