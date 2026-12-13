// Barkeep: The layout files in your library folder: listing, saving, renaming, copying, deleting.
// Never overwrites without asking; deletes go to the Recycle Bin (RecycleBin.cs).
// Plain C#, tested in Barkeep.Tests/LayoutLibraryTests.cs. Shown in Windows/MainWindow.Library.cs.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Barkeep.Layouts;

namespace Barkeep.Library;

// Plain C# with no game code, so the tests can build it on its own.

/// <summary>One file in the library. <see cref="Layout"/> is null if the file couldn't be read.</summary>
public sealed record LibraryEntry(string Path, string Group, Layout? Layout, string? Error)
{
    public string DisplayName =>
        Layout is { Name.Length: > 0 } ? Layout.Name : System.IO.Path.GetFileName(Path)[..^LayoutFormat.FileExtension.Length];
}

/// <summary>
/// The folder of saved layouts. One <c>.barkeep.json</c> file per layout; subfolders show as groups.
/// Never overwrites or deletes a file unless asked to, and never touches files that aren't layouts.
/// </summary>
/// <param name="root">The library folder, read fresh each time so a settings change takes effect.</param>
/// <param name="recycle">How to delete a file. The plugin sends it to the Recycle Bin; tests use a fake.</param>
public sealed class LayoutLibrary(Func<string> root, Action<string> recycle)
{
    private const int MaxFileNameLength = 80;
    private const int MaxFileBytes = 512 * 1024;

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public string Root => root();

    public IReadOnlyList<LibraryEntry> Entries { get; private set; } = [];

    /// <summary>Group names (subfolders) that have at least one layout, plus the top level as "".</summary>
    public IEnumerable<string> Groups => Entries.Select(e => e.Group).Distinct().OrderBy(g => g, StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads every layout file in the folder and one level of subfolders.</summary>
    public void Refresh()
    {
        var list = new List<LibraryEntry>();
        var dir = Root;
        if (Directory.Exists(dir))
        {
            ReadFolder(dir, "", list);
            foreach (var sub in Directory.EnumerateDirectories(dir))
                ReadFolder(sub, System.IO.Path.GetFileName(sub), list);
        }

        Entries = list
            .OrderBy(e => e.Group, StringComparer.OrdinalIgnoreCase)
            .ThenBy(e => e.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void ReadFolder(string dir, string group, List<LibraryEntry> into)
    {
        foreach (var file in Directory.EnumerateFiles(dir, "*" + LayoutFormat.FileExtension))
        {
            try
            {
                if (new FileInfo(file).Length > MaxFileBytes)
                {
                    into.Add(new LibraryEntry(file, group, null, "Too big to be a layout."));
                    continue;
                }
                into.Add(new LibraryEntry(file, group, LayoutFormat.FromFileJson(File.ReadAllText(file)), null));
            }
            catch (LayoutFormatException e)
            {
                into.Add(new LibraryEntry(file, group, null, e.Message));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                into.Add(new LibraryEntry(file, group, null, $"Couldn't open it: {e.Message}"));
            }
        }
    }

    /// <summary>True if saving under this name and group would replace a file that's already there.</summary>
    public bool Exists(string name, string group) => File.Exists(PathFor(name, group));

    /// <summary>Saves a layout as a new file. Replaces an existing one only if <paramref name="overwrite"/> is set.</summary>
    public string Save(Layout layout, string group, bool overwrite = false)
    {
        var path = PathFor(layout.Name, group);
        if (File.Exists(path) && !overwrite)
            throw new IOException($"There's already a layout called \"{System.IO.Path.GetFileName(path)}\".");

        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        WriteSafely(path, layout);
        Refresh();
        return path;
    }

    /// <summary>Renames a layout: changes its name inside the file and the file name to match.</summary>
    public string Rename(LibraryEntry entry, string newName)
    {
        var layout = entry.Layout ?? throw new IOException("That file can't be read, so it can't be renamed.");
        var newPath = PathFor(newName, entry.Group);
        var samePath = string.Equals(newPath, entry.Path, StringComparison.OrdinalIgnoreCase);
        if (!samePath && File.Exists(newPath))
            throw new IOException($"There's already a layout called \"{System.IO.Path.GetFileName(newPath)}\".");

        layout.Name = newName.Trim();
        // Write the new file first; the old one only goes once the new one is safely there.
        WriteSafely(newPath, layout);
        if (!samePath)
            File.Delete(entry.Path);
        Refresh();
        return newPath;
    }

    /// <summary>Makes a copy next to the original, named "... (copy)".</summary>
    public string Duplicate(LibraryEntry entry)
    {
        var layout = entry.Layout ?? throw new IOException("That file can't be read, so it can't be copied.");
        var copy = LayoutFormat.FromFileJson(LayoutFormat.ToFileJson(layout));
        var baseName = $"{DisplayNameOf(entry)} (copy)";
        copy.Name = baseName;
        for (var n = 2; Exists(copy.Name, entry.Group); n++)
            copy.Name = $"{baseName} {n}";
        return Save(copy, entry.Group);
    }

    /// <summary>Removes a layout file, the gentle way (the plugin sends it to the Recycle Bin).</summary>
    public void Delete(LibraryEntry entry)
    {
        recycle(entry.Path);
        Refresh();
    }

    /// <summary>The file path a layout with this name and group is saved at.</summary>
    public string PathFor(string name, string group)
    {
        var folder = string.IsNullOrWhiteSpace(group) ? Root : System.IO.Path.Combine(Root, SafeFileName(group));
        return System.IO.Path.Combine(folder, SafeFileName(name) + LayoutFormat.FileExtension);
    }

    /// <summary>
    /// Turns any name into something Windows accepts as a file name: no \ / : * ? " &lt; &gt; |,
    /// no trailing dots or spaces, not a reserved name like CON, and not too long.
    /// </summary>
    public static string SafeFileName(string name)
    {
        var invalid = System.IO.Path.GetInvalidFileNameChars().Concat(['\\', '/', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        var sb = new StringBuilder();
        foreach (var c in name.Trim())
            sb.Append(invalid.Contains(c) || char.IsControl(c) ? '_' : c);

        var result = sb.ToString().TrimEnd('.', ' ');
        if (result.Length > MaxFileNameLength)
            result = result[..MaxFileNameLength].TrimEnd('.', ' ');
        if (result.Length == 0 || result.All(c => c == '.' || c == '_'))
            result = "Untitled";
        if (ReservedNames.Contains(result.Split('.')[0]))
            result = "_" + result;
        return result;
    }

    /// <summary>
    /// Moves every layout file (and one level of subfolders) from one library folder to another.
    /// A file that already exists in the new folder is left where it is, never overwritten.
    /// </summary>
    /// <returns>How many files moved, and how many were left behind because the name was taken.</returns>
    public static (int Moved, int LeftBehind) MoveAll(string from, string to)
    {
        if (!Directory.Exists(from))
            return (0, 0);
        if (string.Equals(System.IO.Path.GetFullPath(from).TrimEnd('\\', '/'), System.IO.Path.GetFullPath(to).TrimEnd('\\', '/'),
                StringComparison.OrdinalIgnoreCase))
            return (0, 0);

        var moved = 0;
        var left = 0;
        var folders = new[] { from }.Concat(Directory.EnumerateDirectories(from));
        foreach (var folder in folders)
        {
            var relative = System.IO.Path.GetRelativePath(from, folder);
            var target = relative == "." ? to : System.IO.Path.Combine(to, relative);
            foreach (var file in Directory.EnumerateFiles(folder, "*" + LayoutFormat.FileExtension))
            {
                var dest = System.IO.Path.Combine(target, System.IO.Path.GetFileName(file));
                if (File.Exists(dest))
                {
                    left++;
                    continue;
                }
                Directory.CreateDirectory(target);
                File.Move(file, dest);
                moved++;
            }
        }
        return (moved, left);
    }

    private static string DisplayNameOf(LibraryEntry entry) => entry.DisplayName;

    private static void WriteSafely(string path, Layout layout)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, LayoutFormat.ToFileJson(layout));
        File.Move(temp, path, overwrite: true);
    }
}
