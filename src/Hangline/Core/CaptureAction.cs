namespace Hangline.Core;

public enum CaptureAction
{
    Save,
    RecognizeText,
}

public static class CaptureActionRules
{
    public static bool ShouldRecognize(CaptureAction action) =>
        action == CaptureAction.RecognizeText;
}
