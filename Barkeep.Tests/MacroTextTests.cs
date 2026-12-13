using System.Collections.Generic;
using System.Linq;
using Barkeep.Layouts;
using Xunit;

namespace Barkeep.Tests;

public class MacroTextTests
{
    private static readonly Dictionary<(SlotType, uint), MacroCommand> Names = new()
    {
        [(SlotType.Action, 141)] = new("action", "Fire"),
        [(SlotType.Action, 152)] = new("action", "Fire III"),
        [(SlotType.GeneralAction, 4)] = new("general", "Sprint"),
        [(SlotType.Emote, 1)] = new("emote", "Say \"hi\""),
    };

    private static MacroCommand? Describe(Slot slot) => Names.GetValueOrDefault((slot.Type, slot.Id));

    private static Layout One(BarKind kind, int barNumber, params (int Slot, Slot What)[] slots)
    {
        var array = new Slot[Layout.SlotCount(kind)];
        foreach (var (index, what) in slots)
            array[index] = what;
        return new Layout { Job = "BLM", Kind = kind, Bars = [new Bar { Number = barNumber, Slots = array }] };
    }

    [Fact]
    public void Hotbar_lines_use_bar_and_slot_numbers()
    {
        var layout = One(BarKind.Hotbar, 2, (0, new Slot(SlotType.Action, 141)), (11, new Slot(SlotType.GeneralAction, 4)));
        var macros = MacroText.Build(layout, Describe, clearFirst: false, out var skipped);

        Assert.Equal(["/hotbar action \"Fire\" 2 1\n/hotbar general \"Sprint\" 2 12"], macros);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Cross_hotbars_use_set_and_the_game_slot_names()
    {
        var layout = One(BarKind.Cross, 1, (0, new Slot(SlotType.Action, 141)), (15, new Slot(SlotType.GeneralAction, 4)));
        var macros = MacroText.Build(layout, Describe, clearFirst: false, out _);

        Assert.Equal(["/crosshotbar set \"Fire\" 1 LDL\n/crosshotbar general \"Sprint\" 1 RAD"], macros);
    }

    [Fact]
    public void Clear_first_removes_each_bar_before_filling_it()
    {
        var layout = One(BarKind.Hotbar, 3, (0, new Slot(SlotType.Action, 141)));
        var macros = MacroText.Build(layout, Describe, clearFirst: true, out _);
        Assert.Equal(["/hotbar remove 3 all\n/hotbar action \"Fire\" 3 1"], macros);
    }

    [Fact]
    public void Long_layouts_are_split_into_macros_of_15_lines()
    {
        var bars = Enumerable.Range(1, 2).Select(n => new Bar
        {
            Number = n,
            Slots = Enumerable.Repeat(new Slot(SlotType.Action, 152), 12).ToArray(),
        }).ToList();
        var layout = new Layout { Job = "BLM", Kind = BarKind.Hotbar, Bars = bars };

        var macros = MacroText.Build(layout, Describe, clearFirst: false, out _);

        Assert.Equal([15, 9], macros.Select(m => m.Split('\n').Length));
    }

    [Fact]
    public void Slots_no_command_can_place_are_listed()
    {
        var layout = One(BarKind.Hotbar, 1, (0, new Slot(SlotType.Macro, 3)), (1, new Slot(SlotType.Action, 141)));
        var macros = MacroText.Build(layout, Describe, clearFirst: false, out var skipped);

        Assert.Equal(["/hotbar action \"Fire\" 1 2"], macros);
        Assert.Equal((1, 1), (skipped.Single().Bar, skipped.Single().Slot));
    }

    [Fact]
    public void Quotes_in_names_are_dropped_so_the_command_still_works()
    {
        var layout = One(BarKind.Hotbar, 1, (0, new Slot(SlotType.Emote, 1)));
        Assert.Equal(["/hotbar emote \"Say hi\" 1 1"], MacroText.Build(layout, Describe, false, out _));
    }
}
