using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Barkeep.Game;
using Barkeep.Layouts;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;

namespace Barkeep.Windows;

public class MainWindow : Window
{
    private readonly Plugin plugin;

    private string pasteBox = string.Empty;
    private Layout? preview;
    private List<SkippedSlot> previewSkipped = [];
    private Layout? current;
    private string status = string.Empty;
    private bool statusIsError;

    public MainWindow(Plugin plugin) : base("Barkeep###BarkeepMain")
    {
        this.plugin = plugin;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(460, 360),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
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
        }
    }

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

        if (current != null)
        {
            ImGui.Spacing();
            DrawLayout(current, []);
        }
    }

    private void DrawPasteBox()
    {
        ImGui.TextUnformatted("Check a share code or xivbars link");
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextMultiline("##paste", ref pasteBox, 60_000, new Vector2(-1, 60));

        if (ImGui.Button("Read it"))
            ReadPasted();
        ImGui.SameLine();
        if (ImGui.Button("Clear"))
        {
            pasteBox = string.Empty;
            preview = null;
            previewSkipped = [];
            status = string.Empty;
        }

        if (preview != null)
        {
            ImGui.Spacing();
            DrawLayout(preview, previewSkipped);
            ImGui.TextDisabled("Applying layouts to your bars comes in a later version.");
        }
    }

    private void ReadPasted()
    {
        preview = null;
        previewSkipped = [];
        try
        {
            if (LayoutFormat.LooksLikeShareCode(pasteBox))
            {
                preview = LayoutFormat.FromShareCode(pasteBox);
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
                preview = XivBarsCodec.Decode(link.Inline, out previewSkipped);
            }
            SetStatus("Read it fine.");
        }
        catch (LayoutFormatException e)
        {
            SetStatus(e.Message, true);
        }
    }

    private void ReadCurrent(BarKind kind, string job, System.Action<Layout> then)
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
                .Select(x => $"{x.i + 1}: {GameData.SlotName(x.slot)}");
            ImGui.TextWrapped($"Bar {bar.Number}{shared}  {string.Join("   ", filled)}");
        }

        foreach (var skip in skipped)
            ImGui.TextColored(ImGuiColors.DalamudYellow, $"Skipped bar {skip.Bar} slot {skip.Slot} ({skip.Code}): {skip.Reason}");
    }

    private void SetStatus(string text, bool isError = false)
    {
        status = text;
        statusIsError = isError;
    }
}
