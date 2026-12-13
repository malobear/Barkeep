// Barkeep: Notices when layout files appear, change or disappear in the library folder,
// so the Library tab refreshes by itself. Only raises a flag; changes nothing.

using System;
using System.IO;
using Barkeep.Layouts;

namespace Barkeep.Library;

/// <summary>
/// Notices when layout files are added, changed or removed in the library folder (say, a friend's
/// file dropped in from Discord). It only raises a flag; the window refreshes on its next frame.
/// </summary>
public sealed class FolderWatcher : IDisposable
{
    private FileSystemWatcher? watcher;
    private string watching = string.Empty;
    private volatile bool changed = true;

    /// <summary>True once since the last call if anything changed. Also starts or moves the watcher.</summary>
    public bool TakeChanged(string folder)
    {
        if (!string.Equals(folder, watching, StringComparison.OrdinalIgnoreCase))
            Watch(folder);

        if (!changed)
            return false;
        changed = false;
        return true;
    }

    private void Watch(string folder)
    {
        watcher?.Dispose();
        watcher = null;
        watching = folder;
        changed = true;

        try
        {
            Directory.CreateDirectory(folder);
            watcher = new FileSystemWatcher(folder, "*" + LayoutFormat.FileExtension)
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
            };
            watcher.Created += OnChange;
            watcher.Changed += OnChange;
            watcher.Deleted += OnChange;
            watcher.Renamed += OnChange;
            watcher.EnableRaisingEvents = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // The Refresh button still works without the watcher.
            Plugin.Log.Warning(e, $"Couldn't watch the library folder {folder}");
        }
    }

    private void OnChange(object sender, FileSystemEventArgs e) => changed = true;

    public void Dispose() => watcher?.Dispose();
}
