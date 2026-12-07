using System.IO;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;

namespace Hangline.Ocr;

public sealed record OcrReadResult(string Text, string LanguageTag, int LineCount)
{
    public bool HasText => !string.IsNullOrWhiteSpace(Text);
}

/// <summary>
/// Offline OCR through the recognizer built into Windows. The language data is
/// installed with Windows language packs, so this service never uploads an
/// image and never requires a separate OCR runtime.
/// </summary>
public static class OcrService
{
    public static bool IsAvailable => OcrEngine.AvailableRecognizerLanguages.Count > 0;

    public static IReadOnlyList<string> AvailableLanguageTags =>
        OcrEngine.AvailableRecognizerLanguages.Select(language => language.LanguageTag).ToList();

    public static async Task<OcrReadResult> ReadAsync(string imagePath)
    {
        if (!File.Exists(imagePath)) throw new FileNotFoundException("Image not found", imagePath);

        OcrEngine engine = CreateEngine();
        StorageFile file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));
        using var stream = await file.OpenAsync(FileAccessMode.Read);
        BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
        using SoftwareBitmap bitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

        OcrResult result = await engine.RecognizeAsync(bitmap);
        string[] lines = result.Lines.Select(line => line.Text).ToArray();
        return new OcrReadResult(
            string.Join(Environment.NewLine, lines),
            engine.RecognizerLanguage.LanguageTag,
            lines.Length);
    }

    private static OcrEngine CreateEngine()
    {
        foreach (string tag in new[] { "zh-Hans", "zh-CN", "zh" })
        {
            var language = new Language(tag);
            if (!OcrEngine.IsLanguageSupported(language)) continue;
            OcrEngine? engine = OcrEngine.TryCreateFromLanguage(language);
            if (engine is not null) return engine;
        }

        OcrEngine? profile = OcrEngine.TryCreateFromUserProfileLanguages();
        if (profile is not null) return profile;

        Language? first = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
        if (first is not null && OcrEngine.TryCreateFromLanguage(first) is { } fallback)
            return fallback;

        throw new InvalidOperationException(
            "Windows OCR is unavailable. Install an OCR language pack in Windows Settings.");
    }
}
