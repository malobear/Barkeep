// Barkeep: The Library tab of the main window: your bars right now, and your saved layout files.
// File work is done by Library/LayoutLibrary.cs; this file only draws it and reports errors.

using System;
using System.IO;
using System.Linq;
using Barkeep.Layouts;
using Barkeep.Library;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Utility;

namespace Barkeep.Windows;

/// <summary>The Library tab: your saved layouts, one file each, grouped by subfolder.</summary>
public partial class MainWindow
{
    private string search = string.Empty;
    private string jobFilter = string.Empty;

    // The inline "save" form.
    private Layout? saveTarget;
    private string saveName = string.Empty;
    private string saveGroup = string.Empty;
    private string saveNote = string.Empty;
    private string saveAuthor = string.Empty;
    private bool saveAskOverwrite;

    // The row being renamed or deleted, by file path.
    private string? renaming;
    private string renameText = string.Empty;
    private string? deleting;

    private void DrawLibrary(string job)
    {
        if (plugin.Watcher.TakeChanged(plugin.LibraryPath))
            RefreshLibrary();

        DrawYourBarsRow(job);
        DrawSaveForm();
        if (current != null)
        {
            ImGui.Separator();
            ImGui.TextUnformatted($"Your {current.Job} {KindName(current.Kind)} right now:");
            ImGui.SameLine();
            if (ImGui.SmallButton("Hide"))
                current = null;
            else
                BarView.DrawLayout(current, current.Kind == BarKind.Cross ? Game.GameControllerSettings.Read() : null);
        }

        ImGui.Separator();
        DrawLibraryToolbar();
        DrawLibraryList();
    }

    private void DrawYourBarsRow(string job)
    {
        var kinds = plugin.Configuration.CrossHotbarsFirst
            ? new[] { BarKind.Cross, BarKind.Hotbar }
            : new[] { BarKind.Hotbar, BarKind.Cross };
        foreach (var kind in kinds)
        {
            using var id = ImRaii.PushId((int)kind);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted($"Your {KindName(kind)}");
            ImGui.SameLine(150);
            if (ImGui.Button("Show"))
                ReadCurrent(kind, job, layout => current = layout);
            ImGui.SameLine();
            if (ImGui.Button("Save to library"))
                ReadCurrent(kind, job, StartSave);
            ImGui.SameLine();
            if (ImGui.Button("Copy share code"))
                ReadCurrent(kind, job, layout =>
                {
                    ImGui.SetClipboardText(LayoutFormat.ToShareCode(layout));
                    SetStatus($"Copied a share code for your {job} {KindName(kind)}.");
                });
            ImGui.SameLine();
            if (ImGui.Button("Open in xivbars"))
                ReadCurrent(kind, job, OpenInXivBars);
            ImGui.SameLine();
            if (ImGui.Button("Macros"))
                ReadCurrent(kind, job, layout =>
                {
                    showMacros = true;
                    SetPreview(layout, []);
                    SetStatus($"Macros for your {job} {KindName(kind)} are in the Load & apply tab.");
                });
        }
    }

    // --- Saving ------------------------------------------------------------------------------

    private void StartSave(Layout layout)
    {
        saveTarget = layout;
        saveName = layout.Name.Length > 0 ? layout.Name : $"{layout.Job} {KindName(layout.Kind)}";
        saveGroup = string.Empty;
        saveNote = layout.Note;
        saveAuthor = layout.Author;
        saveAskOverwrite = false;
        switchToTab = LibraryTab;
    }

    private void DrawSaveForm()
    {
        if (saveTarget == null)
            return;

        ImGui.Separator();
        ImGui.TextUnformatted($"Save {saveTarget.Job} {KindName(saveTarget.Kind)} to the library");
        ImGui.SetNextItemWidth(260);
        if (ImGui.InputText("Name##save", ref saveName, LayoutFormat.MaxNameLength))
            saveAskOverwrite = false;
        ImGui.SameLine();
        ImGui.SetNextItemWidth(160);
        if (ImGui.InputText("Group (optional)##save", ref saveGroup, 60))
            saveAskOverwrite = false;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("A subfolder name, like Raid or Crafting. Leave empty for the top level.");
        ImGui.SetNextItemWidth(260);
        ImGui.InputText("Made by (optional)##save", ref saveAuthor, LayoutFormat.MaxAuthorLength);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Shown to anyone you share this with. Set a default in Settings.");
        ImGui.InputTextMultiline("Note (optional)##save", ref saveNote, LayoutFormat.MaxNoteLength,
            new System.Numerics.Vector2(-120, 3 * ImGui.GetTextLineHeightWithSpacing()));

        if (saveAskOverwrite)
        {
            ImGui.TextColored(ImGuiColors.DalamudYellow, "There's already a layout with that name.");
            ImGui.SameLine();
            if (ImGui.Button("Replace it"))
                DoSave(overwrite: true);
            ImGui.SameLine();
            if (ImGui.Button("Pick another name"))
                saveAskOverwrite = false;
            return;
        }

        using (ImRaii.Disabled(saveName.Trim().Length == 0))
        {
            if (ImGui.Button("Save"))
            {
                if (plugin.Library.Exists(saveName, saveGroup))
                    saveAskOverwrite = true;
                else
                    DoSave(overwrite: false);
            }
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel##save"))
            saveTarget = null;
    }

    private void DoSave(bool overwrite)
    {
        if (saveTarget == null)
            return;
        var copy = LayoutFormat.FromFileJson(LayoutFormat.ToFileJson(saveTarget));
        copy.Name = saveName.Trim();
        copy.Note = saveNote.Trim();
        copy.Author = saveAuthor.Trim();
        copy.Saved = DateTime.UtcNow;
        LibraryAction(() =>
        {
            var path = plugin.Library.Save(copy, saveGroup.Trim(), overwrite);
            SetStatus($"Saved as {Path.GetFileName(path)}.");
            saveTarget = null;
        });
    }

    // --- The list ----------------------------------------------------------------------------

    private void DrawLibraryToolbar()
    {
        ImGui.SetNextItemWidth(200);
        ImGui.InputTextWithHint("##search", "Search names, notes and authors", ref search, 100);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100);
        using (var combo = ImRaii.Combo("##job", jobFilter.Length == 0 ? "All jobs" : jobFilter))
        {
            if (combo)
            {
                if (ImGui.Selectable("All jobs", jobFilter.Length == 0))
                    jobFilter = string.Empty;
                foreach (var j in plugin.Library.Entries.Select(e => e.Layout?.Job).OfType<string>().Distinct().Order())
                {
                    if (ImGui.Selectable(j, jobFilter == j))
                        jobFilter = j;
                }
            }
        }
        ImGui.SameLine();
        if (ImGui.Button("Refresh"))
            RefreshLibrary();
        ImGui.SameLine();
        if (ImGui.Button("Open folder"))
            LibraryAction(() =>
            {
                Directory.CreateDirectory(plugin.LibraryPath);
                Util.OpenLink(plugin.LibraryPath);
            });
    }

    private void DrawLibraryList()
    {
        var entries = plugin.Library.Entries.Where(Matches).ToList();
        if (entries.Count == 0)
        {
            ImGui.TextDisabled(plugin.Library.Entries.Count == 0
                ? "No saved layouts yet. Save your bars above, or drop .barkeep.json files into the folder."
                : "Nothing matches.");
            return;
        }

        // Top level first, then subfolders A to Z, with Backups last.
        var groups = entries
            .GroupBy(e => e.Group)
            .OrderBy(g => g.Key == Backups.FolderName ? 2 : g.Key.Length == 0 ? 0 : 1)
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var label = group.Key.Length == 0 ? "Layouts" : group.Key;
            var flags = group.Key == Backups.FolderName ? ImGuiTreeNodeFlags.None : ImGuiTreeNodeFlags.DefaultOpen;
            if (!ImGui.CollapsingHeader($"{label} ({group.Count()})##{group.Key}", flags))
                continue;

            using var table = ImRaii.Table($"##lib{group.Key}", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp);
            if (!table)
                continue;
            ImGui.TableSetupColumn("Name", ImGuiTableColumnFlags.WidthStretch, 3);
            ImGui.TableSetupColumn("Job", ImGuiTableColumnFlags.WidthFixed, 110);
            ImGui.TableSetupColumn("Saved", ImGuiTableColumnFlags.WidthFixed, 90);
            ImGui.TableSetupColumn("Actions", ImGuiTableColumnFlags.WidthFixed, 330);

            foreach (var entry in group)
                DrawEntry(entry);
        }
    }

    private bool Matches(LibraryEntry entry)
    {
        if (jobFilter.Length > 0 && entry.Layout?.Job != jobFilter)
            return false;
        if (search.Length == 0)
            return true;
        return entry.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase)
               || (entry.Layout?.Note.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
               || (entry.Layout?.Author.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    private void DrawEntry(LibraryEntry entry)
    {
        using var id = ImRaii.PushId(entry.Path);
        ImGui.TableNextRow();

        ImGui.TableNextColumn();
        if (renaming == entry.Path)
        {
            ImGui.SetNextItemWidth(-1);
            if (ImGui.InputText("##rename", ref renameText, LayoutFormat.MaxNameLength, ImGuiInputTextFlags.EnterReturnsTrue))
                DoRename(entry);
        }
        else if (entry.Layout == null)
        {
            ImGui.TextDisabled(entry.DisplayName);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip($"Can't read this file: {entry.Error}");
        }
        else
        {
            ImGui.TextUnformatted(entry.DisplayName);
            var hover = ImGui.IsItemHovered();
            if (entry.Layout.Author.Length > 0)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"by {entry.Layout.Author}");
                hover |= ImGui.IsItemHovered();
            }
            var tip = string.Join("\n\n", new[] { entry.Layout.Note, entry.Layout.Source }.Where(t => t.Length > 0));
            if (hover && tip.Length > 0)
                ImGui.SetTooltip(tip);
        }

        ImGui.TableNextColumn();
        if (entry.Layout != null)
            ImGui.TextUnformatted($"{entry.Layout.Job} {(entry.Layout.Kind == BarKind.Cross ? "cross" : "bars")}");

        ImGui.TableNextColumn();
        if (entry.Layout is { Saved.Year: > 2000 })
            ImGui.TextUnformatted(entry.Layout.Saved.ToLocalTime().ToString("yyyy-MM-dd"));

        ImGui.TableNextColumn();
        DrawEntryActions(entry);
    }

    private void DrawEntryActions(LibraryEntry entry)
    {
        if (renaming == entry.Path)
        {
            if (ImGui.SmallButton("OK"))
                DoRename(entry);
            ImGui.SameLine();
            if (ImGui.SmallButton("Cancel"))
                renaming = null;
            return;
        }

        if (deleting == entry.Path)
        {
            ImGui.TextColored(ImGuiColors.DalamudYellow, "Move to Recycle Bin?");
            ImGui.SameLine();
            if (ImGui.SmallButton("Yes"))
                LibraryAction(() =>
                {
                    plugin.Library.Delete(entry);
                    SetStatus($"Moved {Path.GetFileName(entry.Path)} to the Recycle Bin.");
                });
            ImGui.SameLine();
            if (ImGui.SmallButton("No"))
                deleting = null;
            return;
        }

        var layout = entry.Layout;
        using (ImRaii.Disabled(layout == null))
        {
            if (ImGui.SmallButton("Load") && layout != null)
            {
                SetPreview(layout, []);
                SetStatus($"Loaded \"{entry.DisplayName}\". Check the preview.");
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Rename"))
            {
                renaming = entry.Path;
                renameText = entry.DisplayName;
                deleting = null;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Copy"))
                LibraryAction(() => SetStatus($"Made {Path.GetFileName(plugin.Library.Duplicate(entry))}."));
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Make a copy of this layout.");
            ImGui.SameLine();
            if (ImGui.SmallButton("Code") && layout != null)
            {
                ImGui.SetClipboardText(LayoutFormat.ToShareCode(layout));
                SetStatus($"Copied a share code for \"{entry.DisplayName}\".");
            }
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Copy a share code to send to someone.");
            ImGui.SameLine();
            if (ImGui.SmallButton("xivbars") && layout != null)
                OpenInXivBars(layout);
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("Delete"))
        {
            deleting = entry.Path;
            renaming = null;
        }
    }

    private void DoRename(LibraryEntry entry)
    {
        var name = renameText.Trim();
        if (name.Length == 0)
            return;
        LibraryAction(() =>
        {
            var path = plugin.Library.Rename(entry, name);
            SetStatus($"Renamed to {Path.GetFileName(path)}.");
            renaming = null;
        });
    }

    private void RefreshLibrary() => LibraryAction(plugin.Library.Refresh);

    /// <summary>Runs a file action and turns file errors into a message instead of a crash.</summary>
    private void LibraryAction(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or LayoutFormatException or ArgumentException)
        {
            SetStatus(e.Message, true);
        }
        finally
        {
            deleting = null;
        }
    }
}
