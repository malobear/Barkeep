// Barkeep: The settings window: library folder (with moving your files over) and backups to keep.
// Saves to Configuration.cs.

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Barkeep.Layouts;
using Barkeep.Library;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;

namespace Barkeep.Windows;

public class SettingsWindow : Window
{
    private readonly Plugin plugin;
    private string folderInput;
    private string? pendingFolder;
    private string message = string.Empty;
    private bool messageIsError;

    public SettingsWindow(Plugin plugin) : base("Barkeep Settings###BarkeepSettings")
    {
        this.plugin = plugin;
        folderInput = plugin.Configuration.LibraryFolder;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(480, 200),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        var config = plugin.Configuration;

        ImGui.TextUnformatted("Layout library folder");
        ImGui.TextDisabled("Each saved layout is a file in here. Backing up this folder backs up everything, backups included.");
        ImGui.SetNextItemWidth(-90);
        ImGui.InputTextWithHint("##folder", "Empty = the default folder", ref folderInput, 260);
        ImGui.SameLine();
        if (ImGui.Button("Use this"))
            ChooseFolder(folderInput.Trim());

        ImGui.TextDisabled($"In use: {plugin.LibraryPath}");
        ImGui.SameLine();
        if (ImGui.SmallButton("Open"))
        {
            Directory.CreateDirectory(plugin.LibraryPath);
            Util.OpenLink(plugin.LibraryPath);
        }

        if (pendingFolder != null)
            DrawMoveQuestion();

        if (message.Length > 0)
            ImGui.TextColored(messageIsError ? ImGuiColors.DalamudRed : ImGuiColors.HealerGreen, message);

        ImGui.Separator();
        var keep = config.BackupsToKeep;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt("Backups to keep", ref keep))
        {
            config.BackupsToKeep = Math.Clamp(keep, 1, 100);
            config.Save();
        }
        ImGui.TextDisabled("A backup is saved every time you apply a layout. The oldest go once there are more than this.");

        ImGui.Separator();
        var author = config.AuthorName;
        ImGui.SetNextItemWidth(260);
        if (ImGui.InputText("Name to put on layouts you share", ref author, LayoutFormat.MaxAuthorLength))
        {
            config.AuthorName = author;
            config.Save();
        }
        ImGui.TextDisabled("Optional. Added to layouts made from your own bars, so friends know who shared them.\n" +
                           "Barkeep never uses your character name unless you type it here.");

        ImGui.Separator();
        ImGui.TextUnformatted("Controller");
        var style = (int)config.ButtonStyle;
        ImGui.SetNextItemWidth(260);
        if (ImGui.Combo("Button names", ref style, "PlayStation (Triangle, Circle, L2...)\0Xbox (Y, B, LT...)\0"))
        {
            config.ButtonStyle = (ButtonStyle)style;
            config.Save();
        }
        var crossFirst = config.CrossHotbarsFirst;
        if (ImGui.Checkbox("Show cross hotbars first", ref crossFirst))
        {
            config.CrossHotbarsFirst = crossFirst;
            config.Save();
        }
    }

    private void ChooseFolder(string folder)
    {
        message = string.Empty;
        if (folder.Length > 0 && !Path.IsPathFullyQualified(folder))
        {
            SetMessage("Use a full path, like C:\\Users\\You\\Documents\\Barkeep.", true);
            return;
        }

        var oldPath = plugin.LibraryPath;
        var newPath = folder.Length == 0 ? DefaultPath() : folder;
        if (string.Equals(Path.GetFullPath(oldPath).TrimEnd('\\'), Path.GetFullPath(newPath).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            SetMessage("That's already the folder in use.");
            return;
        }

        var hasLayouts = Directory.Exists(oldPath)
                         && Directory.EnumerateFiles(oldPath, "*" + LayoutFormat.FileExtension, SearchOption.AllDirectories).Any();
        if (hasLayouts)
            pendingFolder = folder;
        else
            Apply(folder, move: false);
    }

    private void DrawMoveQuestion()
    {
        ImGui.TextColored(ImGuiColors.DalamudYellow, "Move your saved layouts to the new folder too?");
        if (ImGui.Button("Move them"))
            Apply(pendingFolder!, move: true);
        ImGui.SameLine();
        if (ImGui.Button("Leave them, just switch"))
            Apply(pendingFolder!, move: false);
        ImGui.SameLine();
        if (ImGui.Button("Cancel"))
        {
            pendingFolder = null;
            folderInput = plugin.Configuration.LibraryFolder;
        }
    }

    private void Apply(string folder, bool move)
    {
        pendingFolder = null;
        var oldPath = plugin.LibraryPath;
        try
        {
            var newPath = folder.Length == 0 ? DefaultPath() : folder;
            Directory.CreateDirectory(newPath);

            var note = string.Empty;
            if (move)
            {
                var (moved, left) = LayoutLibrary.MoveAll(oldPath, newPath);
                note = left == 0
                    ? $" Moved {moved} layout(s)."
                    : $" Moved {moved} layout(s); {left} stayed in the old folder because the new one already had that name.";
            }

            plugin.Configuration.LibraryFolder = folder;
            plugin.Configuration.Save();
            plugin.Library.Refresh();
            SetMessage("Library folder changed." + note);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            SetMessage($"Couldn't use that folder: {e.Message}", true);
        }
    }

    private string DefaultPath() => Path.Combine(Plugin.PluginInterface.ConfigDirectory.FullName, "Layouts");

    private void SetMessage(string text, bool isError = false)
    {
        message = text;
        messageIsError = isError;
    }
}
