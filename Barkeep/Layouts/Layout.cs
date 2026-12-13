// Barkeep: What a layout is: a job, normal or cross hotbars, and bars of slots.
// A slot is two numbers, the same ones the game uses: what kind of thing, and which one.
// Plain C#, no game code. Everything else in Barkeep passes these around.

using System;
using System.Collections.Generic;

namespace Barkeep.Layouts;

// This folder is plain C# with no Dalamud or game code, so the tests can build it on its own.

/// <summary>Normal hotbars or cross hotbars.</summary>
public enum BarKind
{
    Hotbar = 1,
    Cross = 0,
}

/// <summary>
/// What a slot holds. The numbers match the game's own slot types
/// (FFXIVClientStructs <c>RaptureHotbarModule.HotbarSlotType</c>), so saved files
/// keep working even if that enum is renamed. Only the types Barkeep handles by name are listed;
/// any other number is still stored and written back as-is.
/// </summary>
public enum SlotType : byte
{
    Empty = 0,
    Action = 1,
    Item = 2,
    Emote = 6,
    Macro = 7,
    Marker = 8,
    CraftAction = 9,
    GeneralAction = 10,
    BuddyAction = 11,
    MainCommand = 12,
    Companion = 13,
    GearSet = 15,
    PetAction = 16,
    Mount = 17,
    FieldMarker = 18,
}

/// <summary>One hotbar slot.</summary>
public readonly record struct Slot(SlotType Type, uint Id)
{
    public static readonly Slot Empty = new(SlotType.Empty, 0);

    public bool IsEmpty => Type == SlotType.Empty;
}

/// <summary>One hotbar (or cross hotbar set). <see cref="Number"/> counts from 1, like in game.</summary>
public sealed class Bar
{
    public int Number { get; set; }
    public Slot[] Slots { get; set; } = [];
}

/// <summary>A whole layout: every bar for one job and one bar kind.</summary>
public sealed class Layout
{
    public const int HotbarCount = 10;
    public const int HotbarSlots = 12;
    public const int CrossCount = 8;
    public const int CrossSlots = 16;

    public string Name { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;

    /// <summary>Job abbreviation in English, like "BLM". Turned into a game job when applying.</summary>
    public string Job { get; set; } = string.Empty;

    public BarKind Kind { get; set; } = BarKind.Hotbar;
    public DateTime Saved { get; set; }

    /// <summary>Only bars that are part of the layout. A missing bar means "leave it alone".</summary>
    public List<Bar> Bars { get; set; } = [];

    public static int BarCount(BarKind kind) => kind == BarKind.Cross ? CrossCount : HotbarCount;
    public static int SlotCount(BarKind kind) => kind == BarKind.Cross ? CrossSlots : HotbarSlots;

    /// <summary>
    /// Throws if bar numbers or slot counts are out of range. Every way a layout
    /// comes in (link, share code, file) runs this, because the game doesn't check them itself.
    /// </summary>
    public void Validate()
    {
        if (!Enum.IsDefined(Kind))
            throw new LayoutFormatException($"Unknown bar kind {(int)Kind}.");

        var seen = new HashSet<int>();
        foreach (var bar in Bars)
        {
            if (bar.Number < 1 || bar.Number > BarCount(Kind))
                throw new LayoutFormatException($"Bar {bar.Number} doesn't exist (1 to {BarCount(Kind)}).");
            if (!seen.Add(bar.Number))
                throw new LayoutFormatException($"Bar {bar.Number} appears twice.");
            if (bar.Slots.Length != SlotCount(Kind))
                throw new LayoutFormatException($"Bar {bar.Number} has {bar.Slots.Length} slots, expected {SlotCount(Kind)}.");
        }
    }
}

/// <summary>A layout link, code or file that can't be read.</summary>
public sealed class LayoutFormatException(string message, Exception? inner = null) : Exception(message, inner);
