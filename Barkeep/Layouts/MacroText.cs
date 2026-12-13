// Barkeep: Turns a layout into /hotbar and /crosshotbar macro text for people without plugins.
// Only makes text; never runs anything. Names come from Game/GameData.cs.
// Plain C#, tested in Barkeep.Tests/MacroTextTests.cs.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Barkeep.Layouts;

/// <summary>
/// How to place one slot with a text command: the subcommand as /hotbar uses it ("action",
/// "general", "item"...) and the name in the game's language.
/// </summary>
public sealed record MacroCommand(string Subcommand, string Name);

/// <summary>
/// Turns a layout into macro text that rebuilds it with the game's own /hotbar and
/// /crosshotbar commands (syntax from the official Lodestone pages), for sharing with people who
/// don't use plugins. Barkeep only makes the text; it never runs it.
/// </summary>
public static class MacroText
{
    /// <summary>The game allows 15 lines per macro.</summary>
    public const int LinesPerMacro = 15;

    /// <param name="describe">How to place a slot, or null if no text command can.</param>
    /// <param name="clearFirst">Start with "remove ... all" for each bar, so the result matches the layout exactly.</param>
    /// <returns>The macros, each at most <see cref="LinesPerMacro"/> lines.</returns>
    public static List<string> Build(Layout layout, Func<Slot, MacroCommand?> describe, bool clearFirst, out List<SkippedSlot> skipped)
    {
        layout.Validate();
        skipped = [];
        var cross = layout.Kind == BarKind.Cross;
        var command = cross ? "/crosshotbar" : "/hotbar";
        var lines = new List<string>();

        var bars = layout.Bars.OrderBy(b => b.Number).ToList();
        if (clearFirst)
            lines.AddRange(bars.Select(b => $"{command} remove {b.Number} all"));

        foreach (var bar in bars)
        {
            for (var s = 0; s < bar.Slots.Length; s++)
            {
                var slot = bar.Slots[s];
                if (slot.IsEmpty)
                    continue;

                var how = describe(slot);
                var name = how == null ? "" : Clean(how.Name);
                if (how == null || name.Length == 0)
                {
                    skipped.Add(new SkippedSlot(bar.Number, s + 1, $"{slot.Type} {slot.Id}", "No text command can place this."));
                    continue;
                }

                // /crosshotbar calls placing an action "set"; everything else has the same name in both.
                var sub = cross && how.Subcommand == "action" ? "set" : how.Subcommand;
                var where = cross ? CrossSlots.GameSlotName(s) : (s + 1).ToString();
                lines.Add($"{command} {sub} \"{name}\" {bar.Number} {where}");
            }
        }

        return lines
            .Select((line, i) => (line, i))
            .GroupBy(x => x.i / LinesPerMacro)
            .Select(g => string.Join("\n", g.Select(x => x.line)))
            .ToList();
    }

    /// <summary>Names go in double quotes, so they can't contain one, or a line break.</summary>
    private static string Clean(string name) =>
        new string(name.Where(c => c != '"' && !char.IsControl(c)).ToArray()).Trim();
}
