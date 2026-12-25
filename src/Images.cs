using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PlainLeaf;

/// <summary>Pictures live in a folder next to the notes file and are linked with relative paths.</summary>
public static class Images
{
    public const string FolderName = "immagini";
    static readonly string[] Extensions = [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".tif", ".tiff"];
    static readonly Dictionary<string, ImageSource?> Cache = [];

    /// <summary>For the dialog that chooses pictures.</summary>
    public static string Filter => L.T("Immagini") + "|*" + string.Join(";*", Extensions);

    static string Root => Path.GetDirectoryName(App.Store.FilePath)!;
    public static bool IsImage(string file) => Extensions.Contains(Path.GetExtension(file).ToLowerInvariant());

    /// <summary>Full path of a linked picture, or null when it is on the web or outside the notes folder.</summary>
    public static string? Resolve(string link, string? folder = null)
    {
        try
        {
            link = Uri.UnescapeDataString(link).Replace('/', '\\');
            if (Path.IsPathRooted(link) || link.Contains(':') || !IsImage(link)) return null;
            string root = Path.GetFullPath(folder ?? Root).TrimEnd('\\') + "\\", full = Path.GetFullPath(Path.Combine(root, link));
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }

    public static bool TryGet(string file, out ImageSource? image) => Cache.TryGetValue(file, out image);
    public static void Forget() => Cache.Clear();

    /// <summary>Loads in the background: the file may still have to come down from OneDrive.</summary>
    public static async Task<ImageSource?> Load(string file)
    {
        if (Cache.TryGetValue(file, out var known)) return known;
        var image = await Task.Run(() =>
        {
            try
            {
                using var fs = File.OpenRead(file);
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.StreamSource = fs;
                b.EndInit();
                b.Freeze();
                return b;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException or COMException or ArgumentException or OverflowException) { return null; }
        });
        Cache[file] = image; // missing ones too: retrying on every redraw would never end. Forget() tries again.
        return image;
    }

    static string NewFile(string ext)
    {
        string dir = Path.Combine(Root, FolderName);
        Directory.CreateDirectory(dir);
        // Time and a random part: two devices never pick the same name.
        return Path.Combine(dir, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}{ext}");
    }

    static string Markdown(string file) => $"![]({FolderName}/{Path.GetFileName(file)})";

    public static string Import(string source)
    {
        string file = NewFile(Path.GetExtension(source).ToLowerInvariant());
        File.Copy(source, file);
        return Markdown(file);
    }

    public static string Save(BitmapSource image)
    {
        string file = NewFile(".png");
        // Many programs put a meaningless transparency channel on the clipboard: drop it.
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(new FormatConvertedBitmap(image, PixelFormats.Bgr24, null, 0)) } };
        using var fs = File.Create(file);
        png.Save(fs);
        return Markdown(file);
    }

    /// <summary>Markdown for the pictures in a clipboard or drag operation; null when there are none (text wins).</summary>
    public static string? From(IDataObject data)
    {
        if (data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (data.GetData(DataFormats.FileDrop) as string[] ?? []).Where(IsImage).ToList();
            return files.Count == 0 ? null : string.Join("\n", files.Select(Import));
        }
        if (data.GetDataPresent(DataFormats.UnicodeText)) return null;
        if (data.GetData("PNG") is MemoryStream png)
        {
            string file = NewFile(".png");
            File.WriteAllBytes(file, png.ToArray());
            return Markdown(file);
        }
        return data.GetData(DataFormats.Bitmap, true) is BitmapSource b ? Save(b) : null;
    }

    /// <summary>A picture inside copied text: written in the page itself, or left by Word in the temporary folder. Never from the web.</summary>
    public static string? FromHtml(string source)
    {
        if (source.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
        {
            int comma = source.IndexOf(',');
            string ext = comma < 0 ? "" : source[11..comma].Split(';')[0].ToLowerInvariant() switch { "png" => ".png", "jpeg" or "jpg" => ".jpg", "gif" => ".gif", "webp" => ".webp", "bmp" => ".bmp", _ => "" };
            if (ext == "" || !source[..comma].EndsWith(";base64", StringComparison.OrdinalIgnoreCase)) return null;
            byte[] bytes;
            try { bytes = System.Convert.FromBase64String(source[(comma + 1)..]); }
            catch (FormatException) { return null; }
            if (bytes.Length < 200) return null; // the invisible dots of web pages
            string file = NewFile(ext);
            File.WriteAllBytes(file, bytes);
            return Markdown(file);
        }
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri) || !uri.IsFile || uri.IsUnc) return null;
        string path = Path.GetFullPath(uri.LocalPath);
        return path.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) && IsImage(path) && File.Exists(path) ? Import(path) : null;
    }

    /// <summary>Brings the pictures along when the notes file moves.</summary>
    public static void CopyFolder(string fromFile, string toFile)
    {
        var from = new DirectoryInfo(Path.Combine(Path.GetDirectoryName(fromFile)!, FolderName));
        if (!from.Exists) return;
        var to = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(toFile)!, FolderName));
        foreach (var f in from.GetFiles())
            if (!File.Exists(Path.Combine(to.FullName, f.Name))) f.CopyTo(Path.Combine(to.FullName, f.Name));
    }
}
