using UniShell.Core.Unicode;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace UniShell.App.Services;

public enum ClipboardMediaKind
{
    None,
    Image,
    Video,
    File
}

public sealed record ClipboardMediaResult(
    ClipboardMediaKind Kind,
    string FormattedTerminalText,
    string DisplayLabel);

/// <summary>
/// Extracts Snipping Tool screenshots (Bitmap -> PNG) and copied image/video files (StorageItems)
/// from the Windows clipboard so AI CLIs (opencode, claude, gemini, etc.) can read them directly.
/// </summary>
public static class ClipboardMediaService
{
    public static string ClipsDirectory => Path.Combine(Path.GetTempPath(), "UniShell", "clips");

    public static async Task<ClipboardMediaResult?> TryExtractMediaAsync(DataPackageView content)
    {
        // 1. StorageItems: Snipping Tool video recordings (.mp4/.webm) or copied image/media files
        if (content.Contains(StandardDataFormats.StorageItems))
        {
            try
            {
                IReadOnlyList<IStorageItem> items = await content.GetStorageItemsAsync();
                var paths = items
                    .OfType<StorageFile>()
                    .Select(f => f.Path)
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .ToList();

                if (paths.Count > 0)
                {
                    ClipboardMediaKind kind = paths.Any(MediaPathFormatter.IsVideoFile)
                        ? ClipboardMediaKind.Video
                        : paths.Any(MediaPathFormatter.IsImageFile)
                            ? ClipboardMediaKind.Image
                            : ClipboardMediaKind.File;

                    string label = paths.Count == 1
                        ? Path.GetFileName(paths[0])
                        : $"{paths.Count} files";

                    return new ClipboardMediaResult(
                        kind,
                        MediaPathFormatter.FormatPathsForTerminal(paths),
                        label);
                }
            }
            catch
            {
            }
        }

        // 2. Bitmap: Windows Snipping Tool screenshot (Win + Shift + S)
        if (content.Contains(StandardDataFormats.Bitmap))
        {
            try
            {
                RandomAccessStreamReference bitmapRef = await content.GetBitmapAsync();
                using IRandomAccessStreamWithContentType stream = await bitmapRef.OpenReadAsync();
                BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);
                using SoftwareBitmap softwareBitmap = await decoder.GetSoftwareBitmapAsync();

                Directory.CreateDirectory(ClipsDirectory);
                string fileName = $"snip-{DateTime.Now:yyyyMMdd-HHmmss}.png";
                string fullPath = Path.Combine(ClipsDirectory, fileName);

                StorageFolder folder = await StorageFolder.GetFolderFromPathAsync(ClipsDirectory);
                StorageFile outFile = await folder.CreateFileAsync(fileName, CreationCollisionOption.GenerateUniqueName);

                using (IRandomAccessStream outStream = await outFile.OpenAsync(FileAccessMode.ReadWrite))
                {
                    BitmapEncoder encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outStream);
                    encoder.SetSoftwareBitmap(softwareBitmap);
                    await encoder.FlushAsync();
                }

                fullPath = outFile.Path;
                return new ClipboardMediaResult(
                    ClipboardMediaKind.Image,
                    MediaPathFormatter.FormatPathsForTerminal([fullPath]),
                    Path.GetFileName(fullPath));
            }
            catch
            {
            }
        }

        return null;
    }

    public static void CleanupOldClips(int maxAgeDays = 7)
    {
        try
        {
            if (!Directory.Exists(ClipsDirectory))
            {
                return;
            }

            DateTime cutoff = DateTime.UtcNow.AddDays(-maxAgeDays);
            foreach (string file in Directory.EnumerateFiles(ClipsDirectory))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoff)
                    {
                        File.Delete(file);
                    }
                }
                catch
                {
                }
            }
        }
        catch
        {
        }
    }

    public static int GetClipsCount()
    {
        try
        {
            return Directory.Exists(ClipsDirectory)
                ? Directory.EnumerateFiles(ClipsDirectory).Count()
                : 0;
        }
        catch
        {
            return 0;
        }
    }

    public static int ClearAllClips()
    {
        int removed = 0;
        try
        {
            if (!Directory.Exists(ClipsDirectory))
            {
                return 0;
            }

            foreach (string file in Directory.EnumerateFiles(ClipsDirectory))
            {
                try
                {
                    File.Delete(file);
                    removed++;
                }
                catch
                {
                }
            }
        }
        catch
        {
        }

        return removed;
    }
}
