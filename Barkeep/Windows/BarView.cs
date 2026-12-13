// Barkeep: Draws bars with game icons: the preview (green, red, yellow) and plain layout views.
// Only draws; changes nothing. Uses GameData for icons and Ownership for skip reasons.

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Barkeep.Game;
using Barkeep.Layouts;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;

namespace Barkeep.Windows;

/// <summary>What a slot will do when the layout is applied.</summary>
public enum SlotChange
{
    /// <summary>Not being compared, or nothing happens.</summary>
    None,
    /// <summary>Gets something new.</summary>
    Changes,
    /// <summary>Gets emptied (only when "also empty slots" is ticked).</summary>
    Cleared,
    /// <summary>Barkeep can't place what the layout has here, so the slot is left as it is.</summary>
    Skipped,
}

/// <summary>
/// Draws bars the way they look in game, with the game's own icons: a row of 12 for hotbars,
/// and for cross hotbars, two diamonds of 4 on each side.
/// </summary>
public static class BarView
{
    private const float IconSize = 36f;
    private const float Gap = 4f;

    private static readonly uint EmptyFill = Rgba(0.15f, 0.15f, 0.15f, 0.8f);
    private static readonly uint EmptyBorder = Rgba(0.4f, 0.4f, 0.4f, 0.8f);

    // ImGui packs colours as 0xAABBGGRR.
    private static uint Rgba(float r, float g, float b, float a) =>
        ((uint)(a * 255) << 24) | ((uint)(b * 255) << 16) | ((uint)(g * 255) << 8) | (uint)(r * 255);

    private static uint Rgba(Vector4 c) => Rgba(c.X, c.Y, c.Z, c.W);

    /// <summary>Where a slot sits in its diamond of 4. The slot order itself lives in <see cref="CrossSlots"/>.</summary>
    private static Vector2 DiamondSpot(int gameIndex) => CrossSlots.Direction(gameIndex) switch
    {
        'L' => new Vector2(0, 1),
        'U' => new Vector2(1, 0),
        'R' => new Vector2(2, 1),
        _ => new Vector2(1, 2),
    };

    /// <summary>Draws one bar. <paramref name="change"/> and <paramref name="before"/> are optional, for comparing.</summary>
    public static void DrawBar(string id, BarKind kind, Slot[] slots, float alpha = 1f,
        System.Func<int, SlotChange>? change = null, System.Func<int, Slot?>? before = null,
        System.Func<int, string?>? note = null)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var size = IconSize * scale;
        var gap = Gap * scale;
        var origin = ImGui.GetCursorScreenPos();
        var drawList = ImGui.GetWindowDrawList();

        Vector2 total;
        if (kind == BarKind.Hotbar)
        {
            for (var s = 0; s < slots.Length; s++)
                DrawSlot(drawList, origin + new Vector2(s * (size + gap), 0), size, kind, slots[s], s, alpha, change, before, note);
            total = new Vector2(slots.Length * (size + gap), size);
        }
        else
        {
            // Four diamonds: left D-pad, left buttons, right D-pad, right buttons. A wider gap in the middle.
            var diamond = 3 * size;
            for (var group = 0; group < 4; group++)
            {
                var x = group * (diamond + gap * 2) + (group >= 2 ? gap * 6 : 0);
                for (var i = 0; i < 4; i++)
                {
                    var s = group * 4 + i;
                    var spot = DiamondSpot(s) * size;
                    DrawSlot(drawList, origin + new Vector2(x, 0) + spot, size, kind, slots[s], s, alpha, change, before, note);
                }
            }
            total = new Vector2(4 * (diamond + gap * 2) + gap * 6, diamond);
        }

        ImGui.Dummy(total);
    }

    private static void DrawSlot(ImDrawListPtr drawList, Vector2 min, float size, BarKind kind, Slot slot, int index, float alpha,
        System.Func<int, SlotChange>? change, System.Func<int, Slot?>? before, System.Func<int, string?>? note)
    {
        var max = min + new Vector2(size, size);
        var rounding = 4f * ImGuiHelpers.GlobalScale;
        var tint = Rgba(1, 1, 1, alpha);

        var icon = slot.IsEmpty ? 0 : GameData.IconFor(slot);
        var texture = icon == 0 ? null : Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrDefault();

        if (texture != null)
        {
            drawList.AddImage(texture.Handle, min, max, Vector2.Zero, Vector2.One, tint);
        }
        else
        {
            drawList.AddRectFilled(min, max, Faded(EmptyFill, alpha), rounding);
            drawList.AddRect(min, max, Faded(EmptyBorder, alpha), rounding);
            if (!slot.IsEmpty)
            {
                // Macros, gear sets and anything without an icon get a short label instead.
                var label = slot.Type switch
                {
                    SlotType.Macro => "M",
                    SlotType.GearSet => $"G{slot.Id + 1}",
                    _ => "?",
                };
                var textSize = ImGui.CalcTextSize(label);
                drawList.AddText(min + (new Vector2(size, size) - textSize) / 2, tint, label);
            }
        }

        var what = change?.Invoke(index) ?? SlotChange.None;
        var outline = what switch
        {
            SlotChange.Changes => ImGuiColors.HealerGreen,
            SlotChange.Cleared => ImGuiColors.DalamudRed,
            SlotChange.Skipped => ImGuiColors.DalamudYellow,
            _ => (Vector4?)null,
        };
        if (outline != null)
            drawList.AddRect(min - Vector2.One, max + Vector2.One, Rgba(outline.Value), rounding, ImDrawFlags.None, 2.5f * ImGuiHelpers.GlobalScale);

        if (ImGui.IsMouseHoveringRect(min, max) && ImGui.IsWindowHovered())
        {
            var tip = (kind == BarKind.Cross ? $"{CrossSlots.GameSlotName(index)}: " : $"Slot {index + 1}: ") + GameData.SlotName(slot);
            var was = before?.Invoke(index);
            if (was != null && was.Value != slot)
                tip += $"\nNow: {GameData.SlotName(was.Value)}";
            tip += what switch
            {
                SlotChange.Changes => "\nWill change.",
                SlotChange.Cleared => "\nWill be emptied.",
                SlotChange.Skipped => "\nStays as it is.",
                _ => "",
            };
            var extra = note?.Invoke(index);
            if (extra != null)
                tip += "\n" + extra;
            ImGui.SetTooltip(tip);
        }
    }

    private static uint Faded(uint color, float alpha)
    {
        var a = (byte)((color >> 24) * alpha);
        return (color & 0x00FFFFFF) | ((uint)a << 24);
    }

    /// <summary>Draws a whole layout, one bar per row, with nothing to compare against.</summary>
    public static void DrawLayout(Layout layout)
    {
        foreach (var bar in layout.Bars.OrderBy(b => b.Number))
        {
            ImGui.TextUnformatted(BarTitle(layout.Kind, bar.Number));
            DrawBar($"bar{bar.Number}", layout.Kind, bar.Slots);
        }
    }

    public static string BarTitle(BarKind kind, int number)
    {
        var name = kind == BarKind.Cross ? $"Cross hotbar set {number}" : $"Hotbar {number}";
        return HotbarReader.IsShared(kind, number) ? $"{name} (shared on all jobs)" : name;
    }

    /// <summary>
    /// Draws what your bars will look like after applying, compared with what's on them now.
    /// Green = changes, red = gets emptied, yellow = can't be placed so stays as it is.
    /// Unticked bars are drawn faded, since they won't be touched.
    /// </summary>
    public static void DrawPreview(Layout incoming, Layout? now, IReadOnlyDictionary<int, bool> selected,
        bool clearEmpty, IReadOnlyCollection<SkippedSlot> skipped, bool showNow)
    {
        var slotCount = Layout.SlotCount(incoming.Kind);
        foreach (var bar in incoming.Bars.OrderBy(b => b.Number))
        {
            var current = now?.Bars.FirstOrDefault(b => b.Number == bar.Number)?.Slots ?? new Slot[slotCount];
            var applying = selected.GetValueOrDefault(bar.Number);
            var skippedHere = skipped.Where(x => x.Bar == bar.Number).Select(x => x.Slot - 1).ToHashSet();

            ImGui.TextUnformatted(BarTitle(incoming.Kind, bar.Number) + (applying ? "" : "  (not applying)"));

            if (!applying)
            {
                DrawBar($"in{bar.Number}", incoming.Kind, bar.Slots, alpha: 0.35f);
                continue;
            }

            if (showNow && now != null)
            {
                ImGui.TextDisabled("Now");
                DrawBar($"now{bar.Number}", incoming.Kind, current);
                ImGui.TextDisabled("After");
            }

            // Work out exactly what the bar will hold afterwards, slot by slot.
            var after = new Slot[slotCount];
            var changes = new SlotChange[slotCount];
            var notes = new string?[slotCount];
            for (var s = 0; s < slotCount; s++)
            {
                var want = bar.Slots[s];
                var why = skippedHere.Contains(s) ? "The layout couldn't be read here."
                    : want.IsEmpty ? null : GameData.WhyCantPlace(want);
                if (why != null)
                {
                    after[s] = current[s];
                    changes[s] = SlotChange.Skipped;
                    notes[s] = want.IsEmpty ? why : $"The layout has {GameData.SlotName(want)} here, but: {why}";
                }
                else if (want.IsEmpty && !clearEmpty)
                {
                    after[s] = current[s];
                }
                else
                {
                    after[s] = want;
                    changes[s] = want == current[s] ? SlotChange.None
                        : want.IsEmpty ? SlotChange.Cleared
                        : SlotChange.Changes;
                    notes[s] = want.IsEmpty ? null : Ownership.StillToLearn(want);
                }
            }

            DrawBar($"after{bar.Number}", incoming.Kind, after, 1f, s => changes[s], s => current[s], s => notes[s]);
        }
    }
}
