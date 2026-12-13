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

public class MainWindow : Window
{
    private readonly Plugin plugin;

    private string pasteBox = string.Empty;
    private Layout? preview;
    private List<SkippedSlot> previewSkipped = [];
    private readonly Dictionary<int, bool> applyBars = [];
    private bool clearEmpty;

    private Layout? current;

    private Task<ApplyResult>? running;
    private bool runningIsUndo;
    private Layout? undoBackup;
    private List<SkippedSlot> lastSkipped = [];

    private string status = string.Empty;
    private bool statusIsError;

    public MainWindow(Plugin plugin) : base("Barkeep###BarkeepMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(480, 380),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        CheckRunning();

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

        ImGui.Separator();
        DrawYourBars(job);
        ImGui.Separator();
        DrawPasteBox();

        if (status.Length > 0)
        {
            ImGui.Separator();
            ImGui.TextColored(statusIsError ? ImGuiColors.DalamudRed : ImGuiColors.HealerGreen, status);
            foreach (var skip in lastSkipped)
                ImGui.TextColored(ImGuiColors.DalamudYellow, $"Skipped bar {skip.Bar} slot {skip.Slot} ({skip.Code}): {skip.Reason}");
        }
    }

    // --- Your bars ---------------------------------------------------------------------------

    private void DrawYourBars(string job)
    {
        ImGui.TextUnformatted("Your bars");
        foreach (var kind in new[] { BarKind.Hotbar, BarKind.Cross })
        {
            var label = kind == BarKind.Cross ? "Cross hotbars" : "Hotbars";
            ImGui.PushID((int)kind);
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(label);
            ImGui.SameLine(130);

            if (ImGui.Button("Show"))
                ReadCurrent(kind, job, layout => current = layout);
            ImGui.SameLine();
            if (ImGui.Button("Copy share code"))
                ReadCurrent(kind, job, layout =>
                {
                    ImGui.SetClipboardText(LayoutFormat.ToShareCode(layout));
                    SetStatus($"Copied a share code for your {job} {label.ToLowerInvariant()}.");
                });
            ImGui.SameLine();
            if (ImGui.Button("Open in xivbars"))
                ReadCurrent(kind, job, layout =>
                {
                    var url = XivBarsCodec.BuildUrl(layout, GameData.IsRoleAction, out var left);
                    Util.OpenLink(url);
                    SetStatus(left.Count == 0
                        ? "Opened your bars on xivbars."
                        : $"Opened your bars on xivbars. {left.Count} slot(s) xivbars can't show were left empty there.");
                });
            ImGui.PopID();
        }

        if (undoBackup != null)
        {
            var why = HotbarWriter.WhyCantApply(undoBackup);
            using (ImRaii.Disabled(why != null || running != null))
            {
                if (ImGui.Button("Undo last apply"))
                    StartApply(undoBackup, undoBackup.Bars.Select(b => b.Number).ToList(), clear: true, isUndo: true);
            }
            ImGui.SameLine();
            ImGui.TextDisabled(why ?? $"Puts back your {undoBackup.Job} bars from before.");
        }

        if (current != null)
        {
            ImGui.Spacing();
            DrawLayout(current, []);
        }
    }

    // --- Paste, preview, apply ---------------------------------------------------------------

    private void DrawPasteBox()
    {
        ImGui.TextUnformatted("Load a share code or xivbars link");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextMultiline("##paste", ref pasteBox, 60_000, new Vector2(-1, 60));

        if (ImGui.Button("Read it"))
            ReadPasted();
        ImGui.SameLine();
        if (ImGui.Button("Clear"))
        {
            pasteBox = string.Empty;
            SetPreview(null, []);
            SetStatus(string.Empty);
        }

        if (preview == null)
            return;

        ImGui.Spacing();
        DrawLayout(preview, previewSkipped);
        ImGui.Spacing();
        DrawApplyPanel(preview);
    }

    private void DrawApplyPanel(Layout layout)
    {
        var why = HotbarWriter.WhyCantApply(layout);
        if (why != null)
        {
            // This is checked every frame, so Apply lights up as soon as you switch job.
            ImGui.TextColored(ImGuiColors.DalamudYellow, why);
            return;
        }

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

        var chosen = applyBars.Where(x => x.Value).Select(x => x.Key).ToList();
        var kind = layout.Kind == BarKind.Cross ? "cross hotbars" : "hotbars";
        using (ImRaii.Disabled(chosen.Count == 0 || running != null))
        {
            if (ImGui.Button($"Apply {chosen.Count} bar(s) to your {layout.Job} {kind}"))
                StartApply(layout, chosen, clearEmpty, isUndo: false);
        }
        ImGui.SameLine();
        ImGui.TextDisabled("Your current bars are backed up first.");
    }

    private void StartApply(Layout layout, List<int> bars, bool clear, bool isUndo)
    {
        runningIsUndo = isUndo;
        lastSkipped = [];
        var backups = isUndo ? null : plugin.Backups;
        // Game functions have to be called on the game's own thread.
        running = Plugin.Framework.RunOnFrameworkThread(() => HotbarWriter.Apply(layout, bars, clear, backups, readFromGame: isUndo));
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
        lastSkipped = result.Skipped;
        if (runningIsUndo)
        {
            undoBackup = null;
            SetStatus("Your bars are back how they were.");
            return;
        }

        undoBackup = result.Backup;
        SetStatus($"Done: {result.Written} slot(s) set. Backup saved as {System.IO.Path.GetFileName(result.BackupPath)}.");
    }

    private void ReadPasted()
    {
        SetPreview(null, []);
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
                    SetStatus("Saved xivbars layouts need fetching from the site, which comes in a later version. " +
                              "For now, open the layout on xivbars and copy its \"new\" link.", true);
                    return;
                }
                layout = XivBarsCodec.Decode(link.Inline, out skipped);
            }
            SetPreview(layout, skipped);
            SetStatus("Read it fine.");
        }
        catch (LayoutFormatException e)
        {
            SetStatus(e.Message, true);
        }
    }

    private void SetPreview(Layout? layout, List<SkippedSlot> skipped)
    {
        preview = layout;
        previewSkipped = skipped;
        applyBars.Clear();
        clearEmpty = false;
        if (layout == null)
            return;

        // Shared bars start unticked, since changing them changes every job.
        foreach (var bar in layout.Bars)
            applyBars[bar.Number] = !HotbarReader.IsShared(layout.Kind, bar.Number);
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
        then(layout);
    }

    private static void DrawLayout(Layout layout, List<SkippedSlot> skipped)
    {
        var title = layout.Name.Length > 0 ? $"\"{layout.Name}\" " : "";
        ImGui.TextUnformatted($"{title}{layout.Job} {(layout.Kind == BarKind.Cross ? "cross hotbars" : "hotbars")}, " +
                              $"{layout.Bars.Count} bar(s) with something on them");

        foreach (var bar in layout.Bars.OrderBy(b => b.Number))
        {
            var shared = HotbarReader.IsShared(layout.Kind, bar.Number) ? " (shared on all jobs)" : "";
            var filled = bar.Slots
                .Select((slot, i) => (slot, i))
                .Where(x => !x.slot.IsEmpty)
                .Select(x => $"{x.i + 1}: {GameData.SlotName(x.slot)}")
                .ToList();
            ImGui.TextWrapped($"Bar {bar.Number}{shared}  {(filled.Count == 0 ? "(empty)" : string.Join("   ", filled))}");
        }

        foreach (var skip in skipped)
            ImGui.TextColored(ImGuiColors.DalamudYellow, $"Can't place bar {skip.Bar} slot {skip.Slot} ({skip.Code}): {skip.Reason}");
    }

    private void SetStatus(string text, bool isError = false)
    {
        status = text;
        statusIsError = isError;
        if (text.Length == 0)
            lastSkipped = [];
    }
}
