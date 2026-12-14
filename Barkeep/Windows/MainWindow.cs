// Barkeep: The main window, and its Load & apply tab: paste box, preview, apply, undo, macros.
// The Library tab is in MainWindow.Library.cs. Applying hands off to Game/HotbarWriter.cs.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Barkeep.Game;
using Barkeep.Layouts;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;

namespace Barkeep.Windows;

/// <summary>
/// The main window: a Library tab (MainWindow.Library.cs) and a Load &amp; apply tab (this file).
/// </summary>
public partial class MainWindow : Window
{
    private readonly Plugin plugin;

    // The layout loaded for previewing and applying.
    private string pasteBox = string.Empty;
    private Layout? preview;
    private List<SkippedSlot> previewSkipped = [];
    private readonly Dictionary<int, bool> applyBars = [];
    private bool clearEmpty;
    private bool showNow;

    // Fetching a saved xivbars layout.
    private Task<XivBarsLayout>? fetching;

    // "Make macros" for the loaded layout.
    private bool showMacros;
    private bool macrosClearFirst;
    private List<string> macros = [];
    private List<SkippedSlot> macroSkipped = [];

    // Your own bars, when "Show" is pressed.
    private Layout? current;

    // Applying runs on the game's thread; this is how the window waits for it.
    private Task<ApplyResult>? running;
    private bool runningIsUndo;
    private Layout? undoBackup;
    private ulong undoCharacter; // whose bars the undo backup is, so it can't land on another character
    private List<SkippedSlot> lastSkipped = [];

    private string status = string.Empty;
    private bool statusIsError;
    private string? switchToTab;

    private const string LibraryTab = "Library";
    private const string LoadTab = "Load & apply";

    public MainWindow(Plugin plugin) : base("Barkeep###BarkeepMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(640, 440),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        CheckRunning();
        CheckFetching();
        BarView.Style = plugin.Configuration.ButtonStyle;

        // Logging out or switching character forgets the undo: it belongs to the bars it came from.
        if (undoBackup != null && Plugin.PlayerState.ContentId != undoCharacter)
            undoBackup = null;

        var job = GameData.CurrentJob();
        if (job.Length == 0)
        {
            ImGui.TextUnformatted("Log in to a character to use Barkeep.");
            return;
        }

        ImGui.TextUnformatted($"Current job: {job}");
        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 60);
        if (ImGui.Button("Settings"))
            plugin.ToggleSettingsUi();

        DrawStatus();

        using (var tabs = ImRaii.TabBar("##tabs"))
        {
            if (tabs)
            {
                DrawTab(LibraryTab, () => DrawLibrary(job));
                DrawTab(LoadTab, () => DrawLoad(job));
            }
        }
        switchToTab = null;
    }

    private void DrawTab(string name, Action draw)
    {
        var flags = switchToTab == name ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        using var tab = ImRaii.TabItem(name, flags);
        if (tab)
        {
            using var child = ImRaii.Child($"##{name}", Vector2.Zero);
            if (child)
                draw();
        }
    }

    private void DrawStatus()
    {
        if (status.Length == 0)
            return;
        ImGui.TextColored(statusIsError ? ImGuiColors.DalamudRed : ImGuiColors.HealerGreen, status);
        foreach (var skip in lastSkipped)
            ImGui.TextColored(ImGuiColors.DalamudYellow, $"Skipped bar {skip.Bar} slot {skip.Slot} ({skip.Code}): {skip.Reason}");
    }

    // --- Load & apply tab --------------------------------------------------------------------

    private void DrawLoad(string job)
    {
        DrawUndo();

        ImGui.TextUnformatted("Paste a share code or xivbars link, or pick one from the Library tab.");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextMultiline("##paste", ref pasteBox, 60_000, new Vector2(-1, 50));
        using (ImRaii.Disabled(fetching != null))
        {
            if (ImGui.Button(fetching != null ? "Fetching from xivbars..." : "Read it"))
                ReadPasted();
        }
        ImGui.SameLine();
        if (ImGui.Button("Clear"))
        {
            pasteBox = string.Empty;
            SetPreview(null, []);
            SetStatus(string.Empty);
        }

        if (preview == null)
            return;

        ImGui.Separator();
        var title = preview.Name.Length > 0 ? $"\"{preview.Name}\", " : "";
        ImGui.TextUnformatted($"{title}{preview.Job} {KindName(preview.Kind)}");
        if (preview.Author.Length > 0)
        {
            ImGui.SameLine();
            ImGui.TextDisabled($"by {preview.Author}");
        }
        if (XivBarsCodec.IsXivBarsLink(preview.Source))
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Open on xivbars"))
                Util.OpenLink(preview.Source);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(preview.Source);
        }
        if (preview.Note.Length > 0)
            ImGui.TextWrapped(preview.Note);

        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 220);
        if (ImGui.Button(showMacros ? "Hide macros" : "Make macros"))
        {
            showMacros = !showMacros;
            BuildMacros();
        }
        ImGui.SameLine();
        if (ImGui.Button("Save to library"))
            StartSave(preview);

        if (showMacros)
            DrawMacros();

        var why = HotbarWriter.WhyCantApply(preview);
        if (why != null)
        {
            // Checked every frame, so Apply shows up as soon as you switch job.
            ImGui.TextColored(ImGuiColors.DalamudYellow, why);
            BarView.DrawLayout(preview, preview.Kind == BarKind.Cross ? GameControllerSettings.Read() : null);
            return;
        }

        DrawApplyControls(preview);

        var now = HotbarReader.ReadCurrent(preview.Kind, job, out _, Enumerable.Range(1, Layout.BarCount(preview.Kind)).ToList());
        ImGui.TextDisabled("Green: will change.  Red: will be emptied.  Yellow: skipped (you don't have it, or it can't be placed), stays as it is.  Hover a slot for details.");
        BarView.DrawPreview(preview, now, applyBars, clearEmpty, previewSkipped, showNow,
            preview.Kind == BarKind.Cross ? GameControllerSettings.Read() : null);
    }

    // --- Macros -----------------------------------------------------------------------------

    private void BuildMacros()
    {
        macros = [];
        macroSkipped = [];
        if (preview != null)
            macros = MacroText.Build(preview, GameData.MacroCommandFor, macrosClearFirst, out macroSkipped);
    }

    private void DrawMacros()
    {
        ImGui.Separator();
        ImGui.TextWrapped("These macros rebuild this layout with the game's own /hotbar commands, for anyone without " +
                          "Barkeep. Barkeep only makes the text: paste each one into a macro and run it yourself, on the right job, outside PvP.");
        if (ImGui.Checkbox("Empty each bar first (adds a \"remove ... all\" line per bar)", ref macrosClearFirst))
            BuildMacros();

        for (var i = 0; i < macros.Count; i++)
        {
            using var id = ImRaii.PushId(i);
            ImGui.TextUnformatted($"Macro {i + 1} of {macros.Count}");
            ImGui.SameLine();
            if (ImGui.SmallButton("Copy"))
            {
                ImGui.SetClipboardText(macros[i]);
                SetStatus($"Copied macro {i + 1}.");
            }
            var text = macros[i];
            var lines = text.Split('\n').Length;
            ImGui.InputTextMultiline("##macro", ref text, 4000,
                new Vector2(-1, (lines + 1) * ImGui.GetTextLineHeightWithSpacing()), ImGuiInputTextFlags.ReadOnly);
        }

        foreach (var skip in macroSkipped)
            ImGui.TextColored(ImGuiColors.DalamudYellow, $"Not in the macros: bar {skip.Bar} slot {skip.Slot}. {skip.Reason}");
        if (preview?.Controller is { } controller)
            ImGui.TextWrapped($"Macros can't change controller settings. To match this layout, set these in Character " +
                              $"Configuration > Hotbar Settings > Custom: {controller.Describe()}.");
        ImGui.Separator();
    }

    private void DrawApplyControls(Layout layout)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Bars to apply:");
        foreach (var bar in layout.Bars.OrderBy(b => b.Number))
        {
            var on = applyBars.GetValueOrDefault(bar.Number);
            ImGui.SameLine();
            if (ImGui.Checkbox($"{bar.Number}##apply", ref on))
                applyBars[bar.Number] = on;
            if (ImGui.IsItemHovered() && HotbarReader.IsShared(layout.Kind, bar.Number))
                ImGui.SetTooltip("This bar is shared, so changing it changes it on every job.");
        }

        ImGui.Checkbox("Also empty slots that are empty in this layout", ref clearEmpty);
        ImGui.SameLine();
        ImGui.Checkbox("Show what's there now", ref showNow);

        var chosen = applyBars.Where(x => x.Value).Select(x => x.Key).ToList();
        using (ImRaii.Disabled(chosen.Count == 0 || running != null))
        {
            if (ImGui.Button($"Apply {chosen.Count} bar(s) to your {layout.Job} {KindName(layout.Kind)}"))
                StartApply(layout, chosen, clearEmpty, isUndo: false);
        }
        ImGui.SameLine();
        ImGui.TextDisabled("Your current bars are backed up first.");
    }

    private void DrawUndo()
    {
        if (undoBackup == null)
            return;
        var why = HotbarWriter.WhyCantApply(undoBackup);
        using (ImRaii.Disabled(why != null || running != null))
        {
            if (ImGui.Button("Undo last apply"))
                StartApply(undoBackup, undoBackup.Bars.Select(b => b.Number).ToList(), clear: true, isUndo: true);
        }
        ImGui.SameLine();
        ImGui.TextDisabled(why ?? $"Puts your {undoBackup.Job} bars back how they were.");
        ImGui.Separator();
    }

    private void StartApply(Layout layout, List<int> bars, bool clear, bool isUndo)
    {
        runningIsUndo = isUndo;
        lastSkipped = [];
        var backups = isUndo ? null : plugin.Backups;
        var leaveAlone = isUndo ? null : previewSkipped.ToList();
        // Game functions have to be called on the game's own thread.
        running = Plugin.Framework.RunOnFrameworkThread(() =>
            HotbarWriter.Apply(layout, bars, clear, backups, readFromGame: isUndo, leaveAlone: leaveAlone));
    }

    private void CheckRunning()
    {
        if (running is not { IsCompleted: true })
            return;

        var task = running;
        running = null;

        if (task.IsFaulted)
        {
            var error = task.Exception?.GetBaseException();
            if (error is not InvalidOperationException)
                Plugin.Log.Error(error, "Applying a layout failed");
            SetStatus(error?.Message ?? "Something went wrong.", true);
            return;
        }

        var result = task.Result;
        if (runningIsUndo)
        {
            undoBackup = null;
            SetStatus("Your bars are back how they were.");
        }
        else
        {
            undoBackup = result.Backup;
            undoCharacter = Plugin.PlayerState.ContentId;
            SetStatus($"Done: {result.Written} slot(s) set. Backup saved as {System.IO.Path.GetFileName(result.BackupPath)}.");
        }
        lastSkipped = result.Skipped;
    }

    private void ReadPasted()
    {
        try
        {
            Layout layout;
            List<SkippedSlot> skipped = [];
            if (LayoutFormat.LooksLikeShareCode(pasteBox))
            {
                layout = LayoutFormat.FromShareCode(pasteBox);
            }
            else
            {
                var link = XivBarsCodec.ParseLink(pasteBox);
                if (link.Inline == null)
                {
                    // A saved layout: ask xivbars for it. Only happens because you pressed Read it.
                    fetching = plugin.XivBars.FetchAsync(link.LayoutId!.Value);
                    SetStatus($"Fetching layout {link.LayoutId} from xivbars...");
                    return;
                }
                layout = XivBarsCodec.Decode(link.Inline, out skipped);
            }
            SetPreview(layout, skipped);
            SetStatus("Read it fine. Check the preview below.");
        }
        catch (LayoutFormatException e)
        {
            SetStatus(e.Message, true);
        }
    }

    private void CheckFetching()
    {
        if (fetching is not { IsCompleted: true })
            return;

        var task = fetching;
        fetching = null;
        try
        {
            var fetched = task.GetAwaiter().GetResult();
            var layout = XivBarsCodec.Decode(fetched, out var skipped);
            SetPreview(layout, skipped);
            SetStatus($"Got \"{fetched.Title}\" from xivbars. Check the preview below.");
        }
        catch (LayoutFormatException e)
        {
            SetStatus(e.Message, true);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Fetching from xivbars failed");
            SetStatus("Something went wrong fetching from xivbars.", true);
        }
    }

    /// <summary>Puts a layout in the Load &amp; apply tab and switches to it.</summary>
    private void SetPreview(Layout? layout, List<SkippedSlot> skipped)
    {
        preview = layout;
        previewSkipped = skipped;
        applyBars.Clear();
        clearEmpty = false;
        BuildMacros();
        if (layout == null)
            return;

        // Shared bars start unticked, since changing them changes every job.
        foreach (var bar in layout.Bars)
            applyBars[bar.Number] = !HotbarReader.IsShared(layout.Kind, bar.Number);
        switchToTab = LoadTab;
    }

    // --- Helpers -----------------------------------------------------------------------------

    private void ReadCurrent(BarKind kind, string job, Action<Layout> then)
    {
        var layout = HotbarReader.ReadCurrent(kind, job, out var whyNot);
        if (layout == null)
        {
            SetStatus(whyNot ?? "Couldn't read your bars.", true);
            return;
        }
        layout.Author = plugin.Configuration.AuthorName.Trim();
        then(layout);
    }

    private void OpenInXivBars(Layout layout)
    {
        try
        {
            var url = XivBarsCodec.BuildUrl(layout, GameData.IsRoleAction, out var left);
            Util.OpenLink(url);
            SetStatus(left.Count == 0
                ? "Opened on xivbars."
                : $"Opened on xivbars. {left.Count} slot(s) xivbars can't show were left empty there.");
        }
        catch (LayoutFormatException e)
        {
            SetStatus(e.Message, true);
        }
    }

    private static string KindName(BarKind kind) => kind == BarKind.Cross ? "cross hotbars" : "hotbars";

    private void SetStatus(string text, bool isError = false)
    {
        status = text;
        statusIsError = isError;
        lastSkipped = [];
    }
}
