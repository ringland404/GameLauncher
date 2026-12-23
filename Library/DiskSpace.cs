namespace GameLauncher.Library;

/// <summary>Works out how much room things take on the drive. Only ever looks.</summary>
public static class DiskSpace
{
    /// <summary>The size of the game's folder, or null when that can't be told.</summary>
    public static long? Of(Game game, CancellationToken cancel)
    {
        if (game.Rom is { } rom) return File.Exists(rom) ? new FileInfo(rom).Length : null; // It may share its folder with many others.
        if (game.Folder is not { Length: > 0 } folder || !Directory.Exists(folder)) return null;
        // A game added by its .exe alone may sit in a folder full of other things.
        if (game.Source == GameSource.Manual && IsShared(folder)) return null;
        var size = Files(folder, cancel).Sum(f => f.Length);
        return size > 0 ? size : null; // Nothing there, or Windows won't let us look.
    }

    private static bool IsShared(string folder)
    {
        if (Path.GetPathRoot(folder) is { } root && FolderImport.Same(root, folder)) return true;
        Environment.SpecialFolder[] places =
        [
            Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments,
            Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows, Environment.SpecialFolder.System,
        ];
        return places.Select(Environment.GetFolderPath).Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"))
                     .Any(p => FolderImport.Same(p, folder));
    }

    /// <summary>Every file below a folder. Skips what can't be read, and links, which lead somewhere else.</summary>
    public static IEnumerable<FileInfo> Files(string folder, CancellationToken cancel)
    {
        var left = new Stack<DirectoryInfo>([new DirectoryInfo(folder)]);
        while (left.TryPop(out var dir))
        {
            cancel.ThrowIfCancellationRequested();
            FileSystemInfo[] entries;
            try { entries = dir.GetFileSystemInfos(); }
            catch (Exception e) when (Stores.IsReadError(e)) { continue; }
            foreach (var entry in entries)
            {
                if (entry is FileInfo file) yield return file;
                else if (entry is DirectoryInfo sub && ((sub.Attributes & FileAttributes.ReparsePoint) == 0 || sub.LinkTarget is null)) left.Push(sub);
            }
        }
    }

    /// <summary>"84.2 GB", "310 MB" or "12 KB".</summary>
    public static string Format(long bytes)
    {
        const double kilo = 1024, mega = kilo * 1024, giga = mega * 1024;
        return bytes >= giga ? $"{bytes / giga:N1} GB" : bytes >= mega ? $"{bytes / mega:N0} MB" : $"{Math.Ceiling(bytes / kilo):N0} KB";
    }
}
