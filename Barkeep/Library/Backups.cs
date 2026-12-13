// Barkeep: Saves a backup of your bars before every apply, and removes the oldest past your setting.
// Called by: Game/HotbarWriter.cs. Backups are ordinary layout files in the Backups folder.

using System;
using System.IO;
using System.Linq;
using Barkeep.Layouts;

namespace Barkeep.Library;

/// <summary>
/// Automatic backups taken before Barkeep changes your bars. They're ordinary layout
/// files in the library's "Backups" folder, so they can be opened, shared or restored like any other.
/// </summary>
public sealed class Backups(Func<string> libraryPath, Func<int> keep)
{
    public const string FolderName = "Backups";

    public string FolderPath => Path.Combine(libraryPath(), FolderName);

    /// <summary>Saves a backup and returns its file path. Throws if it can't be written.</summary>
    public string Save(Layout layout)
    {
        Directory.CreateDirectory(FolderPath);
        var kind = layout.Kind == BarKind.Cross ? "cross" : "hotbars";
        var name = $"{DateTime.Now:yyyy-MM-dd HH-mm-ss} {layout.Job} {kind}";
        var path = Path.Combine(FolderPath, name + LayoutFormat.FileExtension);
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(FolderPath, $"{name} ({n}){LayoutFormat.FileExtension}");

        // Write to a temp file first, so a crash mid-write can't leave a half-written backup behind.
        var temp = path + ".tmp";
        File.WriteAllText(temp, LayoutFormat.ToFileJson(layout));
        File.Move(temp, path);

        Prune();
        return path;
    }

    /// <summary>
    /// Removes the oldest backups past the number set in settings. Only touches files in the
    /// Backups folder that Barkeep named itself (they start with a date).
    /// </summary>
    private void Prune()
    {
        var files = Directory.GetFiles(FolderPath, "*" + LayoutFormat.FileExtension)
            .Where(f => char.IsDigit(Path.GetFileName(f)[0]))
            .OrderByDescending(Path.GetFileName, StringComparer.Ordinal)
            .Skip(Math.Max(1, keep()));

        foreach (var file in files)
        {
            try
            {
                File.Delete(file);
            }
            catch (IOException e)
            {
                Plugin.Log.Warning(e, $"Couldn't remove old backup {file}");
            }
            catch (UnauthorizedAccessException e)
            {
                Plugin.Log.Warning(e, $"Couldn't remove old backup {file}");
            }
        }
    }
}
