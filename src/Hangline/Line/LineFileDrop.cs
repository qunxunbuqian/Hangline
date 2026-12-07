using System.Windows;
using Hangline.Core;

namespace Hangline.Line;

internal static class LineFileDrop
{
    internal static bool CanAccept(IDataObject data, DragDropEffects allowed) =>
        (allowed & DragDropEffects.Copy) != 0 && data.GetDataPresent(DataFormats.FileDrop, autoConvert: false);

    internal static string[] Images(IDataObject data, DragDropEffects allowed)
    {
        if (!CanAccept(data, allowed) || data.GetData(DataFormats.FileDrop, autoConvert: false) is not string[] paths)
            return [];

        return paths.Where(path => !string.IsNullOrWhiteSpace(path) && Path.IsPathFullyQualified(path) &&
                                   FileKind.IsImage(path) && File.Exists(path))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
    }
}
