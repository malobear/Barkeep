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
using Dalamud.Interface.Utility.Raii;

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
/// and for cross hotbars, the L2 and R2 halves with a D-pad and a face button diamond each.
/// </summary>
public static class BarView
{
    private const float IconSize = 36f;
    private const float Gap = 4f;

    /// <summary>Which button names to show for cross hotbars. Set from the settings each frame.</summary>
    public static ButtonStyle Style { get; set; }

    private static readonly uint HintColor = Rgba(0.75f, 0.75f, 0.75f, 0.55f);
    private static readonly uint TriggerColor = Rgba(0.85f, 0.85f, 0.85f, 1f);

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
            // Like the game's cross hotbar: the left half (hold L2) and the right half (hold R2),
            // each a D-pad diamond and a face button diamond, with a wider gap in the middle.
            var diamond = 3 * size;
            var labelHeight = ImGui.GetTextLineHeight() + gap;
            var halfWidth = 2 * diamond + gap * 2;
            for (var side = 0; side < 2; side++)
            {
                var label = CrossSlots.Trigger(side == 0, Style);
                var labelX = side * (halfWidth + gap * 8) + (halfWidth - ImGui.CalcTextSize(label).X) / 2;
                drawList.AddText(origin + new Vector2(labelX, 0), Faded(TriggerColor, alpha), label);
            }

            for (var group = 0; group < 4; group++)
            {
                var x = group * (diamond + gap * 2) + (group >= 2 ? gap * 6 : 0);
                for (var i = 0; i < 4; i++)
                {
                    var s = group * 4 + i;
                    var spot = DiamondSpot(s) * size;
                    DrawSlot(drawList, origin + new Vector2(x, labelHeight) + spot, size, kind, slots[s], s, alpha, change, before, note);
                }
            }
            total = new Vector2(4 * (diamond + gap * 2) + gap * 6, labelHeight + diamond);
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
            if (slot.IsEmpty && kind == BarKind.Cross)
                DrawButtonHint(drawList, min, size, index, alpha);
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
            var tip = kind == BarKind.Cross
                ? $"{CrossSlots.ControllerName(index, Style)}  ({CrossSlots.GameSlotName(index)})\n{GameData.SlotName(slot)}"
                : $"Slot {index + 1}: {GameData.SlotName(slot)}";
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

    /// <summary>
    /// The faint button symbol the game shows in an empty cross hotbar slot: an arrow for the D-pad,
    /// and the face button's shape (PlayStation) or letter (Xbox).
    /// </summary>
    private static void DrawButtonHint(ImDrawListPtr drawList, Vector2 min, float size, int index, float alpha)
    {
        var color = Faded(HintColor, alpha);
        var c = min + new Vector2(size / 2, size / 2);
        var r = size * 0.2f;
        var thickness = 1.5f * ImGuiHelpers.GlobalScale;
        var direction = CrossSlots.Direction(index);

        if (CrossSlots.IsDPad(index))
        {
            // A small arrow pointing the way the D-pad is pressed.
            var (tip, side) = direction switch
            {
                'L' => (new Vector2(-1, 0), new Vector2(0, 1)),
                'U' => (new Vector2(0, -1), new Vector2(1, 0)),
                'R' => (new Vector2(1, 0), new Vector2(0, 1)),
                _ => (new Vector2(0, 1), new Vector2(1, 0)),
            };
            drawList.AddTriangleFilled(c + tip * r, c - tip * r * 0.6f + side * r, c - tip * r * 0.6f - side * r, color);
            return;
        }

        if (Style == ButtonStyle.Xbox)
        {
            var letter = CrossSlots.ButtonName(index, ButtonStyle.Xbox);
            drawList.AddText(c - ImGui.CalcTextSize(letter) / 2, color, letter);
            return;
        }

        switch (direction)
        {
            case 'U': // Triangle
                drawList.AddTriangle(c + new Vector2(0, -r), c + new Vector2(r, r * 0.8f), c + new Vector2(-r, r * 0.8f), color, thickness);
                break;
            case 'R': // Circle
                drawList.AddCircle(c, r, color, 0, thickness);
                break;
            case 'D': // Cross
                drawList.AddLine(c + new Vector2(-r, -r), c + new Vector2(r, r), color, thickness);
                drawList.AddLine(c + new Vector2(-r, r), c + new Vector2(r, -r), color, thickness);
                break;
            default: // Square
                drawList.AddRect(c - new Vector2(r, r), c + new Vector2(r, r), color, 0, ImDrawFlags.None, thickness);
                break;
        }
    }

    private static uint Faded(uint color, float alpha)
    {
        var a = (byte)((color >> 24) * alpha);
        return (color & 0x00FFFFFF) | ((uint)a << 24);
    }

    /// <summary>Draws a whole layout, one bar per row, with nothing to compare against.</summary>
    public static void DrawLayout(Layout layout, GameControllerSettings? game = null)
    {
        DrawControllerInfo(layout, game);
        foreach (var bar in layout.Bars.OrderBy(b => b.Number))
        {
            DrawBarTitle(layout, bar.Number, "");
            DrawBar($"bar{bar.Number}", layout.Kind, bar.Slots);
        }
    }

    private static bool showPresses;

    /// <summary>A small table: each controller press and which cross hotbar it brings up in your game.</summary>
    private static void DrawPresses(GameControllerSettings game)
    {
        using (var table = ImRaii.Table("##presses", 2, ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.SizingFixedFit))
        {
            if (table)
            {
                foreach (var (press, shows) in game.Presses(Style))
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(press);
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(shows);
                }
            }
        }
    }

    /// <summary>The bar's name, then what the controller uses it for (Main, W cross hotbar...) in colour.</summary>
    private static void DrawBarTitle(Layout layout, int number, string suffix)
    {
        ImGui.TextUnformatted(BarTitle(layout.Kind, number));
        var roles = layout.Controller?.RolesOf(number);
        if (roles is { Count: > 0 })
        {
            ImGui.SameLine();
            ImGui.TextColored(ImGuiColors.TankBlue, string.Join(" + ", roles));
        }
        if (suffix.Length > 0)
        {
            ImGui.SameLine();
            ImGui.TextDisabled(suffix);
        }
    }

    /// <summary>
    /// For cross hotbar layouts: which sets the layout's controller settings use, and what your
    /// game is set to, so you can match them in Character Configuration. Barkeep never changes them.
    /// </summary>
    public static void DrawControllerInfo(Layout layout, GameControllerSettings? game)
    {
        if (layout.Kind != BarKind.Cross)
            return;

        if (layout.Controller != null)
            ImGui.TextUnformatted($"This layout's controller sets: {layout.Controller.Describe()}.");
        if (game != null)
        {
            ImGui.TextDisabled($"Your game right now: {game.Describe()}.");
            ImGui.SameLine();
            using (ImRaii.PushId("presses"))
            {
                if (ImGui.SmallButton(showPresses ? "Hide buttons" : "What each button brings up"))
                    showPresses = !showPresses;
            }
            if (showPresses)
                DrawPresses(game);
        }
        if (layout.Controller != null || game != null)
        {
            ImGui.SameLine();
            ImGui.TextDisabled("(?)");
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip("Which cross hotbar set is your main one, and which sets the W cross hotbar\n" +
                                 "(double tap L2 or R2) and expanded hold (L2 then R2, or R2 then L2) use, and which sets\n" +
                                 "the game switches to when you draw or sheathe your weapon.\n" +
                                 "Set them in game: Character Configuration > Hotbar Settings > Custom.\n" +
                                 "Barkeep only shows them; it never changes your settings.");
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
        bool clearEmpty, IReadOnlyCollection<SkippedSlot> skipped, bool showNow, GameControllerSettings? game = null)
    {
        var slotCount = Layout.SlotCount(incoming.Kind);
        DrawControllerInfo(incoming, game);
        foreach (var bar in incoming.Bars.OrderBy(b => b.Number))
        {
            var current = now?.Bars.FirstOrDefault(b => b.Number == bar.Number)?.Slots ?? new Slot[slotCount];
            var applying = selected.GetValueOrDefault(bar.Number);
            var skippedHere = skipped.Where(x => x.Bar == bar.Number).Select(x => x.Slot - 1).ToHashSet();

            DrawBarTitle(incoming, bar.Number, applying ? "" : "(not applying)");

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
