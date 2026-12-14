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

/// <summary>Which names to use for the controller's face buttons.</summary>
public enum ButtonStyle
{
    /// <summary>Triangle, Circle, Cross, Square, and L2 / R2.</summary>
    PlayStation = 0,
    /// <summary>Y, B, A, X, and LT / RT.</summary>
    Xbox = 1,
}

/// <summary>
/// Which cross hotbar set each controller feature uses (in game: Character Configuration,
/// Hotbar Settings, Custom). Set numbers are 1 to 8; 0 means the feature is off.
/// <see cref="Main"/>, <see cref="WCross"/> and <see cref="ExpandedHold"/> are what xivbars keeps.
/// <see cref="InCombat"/> and <see cref="OutOfCombat"/> are the game's "Set Selection": the sets it
/// switches between when your weapon is drawn or sheathed, one bit per set (bit 0 = set 1).
/// 0 means not set. xivbars doesn't have these, so only Barkeep files and codes keep them.
/// </summary>
public sealed record ControllerSets(int Main = 1, int WCross = 0, int ExpandedHold = 0, int InCombat = 0, int OutOfCombat = 0)
{
    /// <summary>Turns a list of set numbers into the one-bit-per-set form, ignoring anything out of range.</summary>
    public static int Mask(IEnumerable<int> sets)
    {
        var mask = 0;
        foreach (var set in sets)
        {
            if (set >= 1 && set <= Layout.CrossCount)
                mask |= 1 << (set - 1);
        }
        return mask;
    }

    /// <summary>The set numbers in a one-bit-per-set mask, lowest first.</summary>
    public static List<int> Sets(int mask)
    {
        var sets = new List<int>();
        for (var set = 1; set <= Layout.CrossCount; set++)
        {
            if ((mask & (1 << (set - 1))) != 0)
                sets.Add(set);
        }
        return sets;
    }

    public void Validate()
    {
        if (InCombat < 0 || InCombat >= 1 << Layout.CrossCount || OutOfCombat < 0 || OutOfCombat >= 1 << Layout.CrossCount)
            throw new LayoutFormatException("The in combat or out of combat sets are out of range.");
        if (Main < 1 || Main > Layout.CrossCount)
            throw new LayoutFormatException($"The main cross hotbar set is {Main}, but there are only sets 1 to {Layout.CrossCount}.");
        if (WCross < 0 || WCross > Layout.CrossCount)
            throw new LayoutFormatException($"The W cross hotbar set is {WCross}, but there are only sets 1 to {Layout.CrossCount}.");
        if (ExpandedHold < 0 || ExpandedHold > Layout.CrossCount)
            throw new LayoutFormatException($"The expanded hold set is {ExpandedHold}, but there are only sets 1 to {Layout.CrossCount}.");
    }

    /// <summary>What a set is used for, like "Main" or "Expanded hold". Empty if nothing.</summary>
    public List<string> RolesOf(int set)
    {
        var roles = new List<string>();
        if (set == Main)
            roles.Add("Main");
        if (Sets(InCombat).Contains(set))
            roles.Add("In combat");
        if (Sets(OutOfCombat).Contains(set))
            roles.Add("Out of combat");
        if (set == WCross)
            roles.Add("W cross hotbar");
        if (set == ExpandedHold)
            roles.Add("Expanded hold");
        return roles;
    }

    /// <summary>One line for the window, like "Main set 1, W cross hotbar off, expanded hold set 2".</summary>
    public string Describe()
    {
        var text = $"Main set {Main}, W cross hotbar {(WCross == 0 ? "off" : $"set {WCross}")}, " +
                   $"expanded hold {(ExpandedHold == 0 ? "off" : $"set {ExpandedHold}")}";
        if (InCombat != 0)
            text += $", in combat {SetList(InCombat)}";
        if (OutOfCombat != 0)
            text += $", out of combat {SetList(OutOfCombat)}";
        return text;
    }

    /// <summary>"set 5" or "sets 1, 2, 3".</summary>
    public static string SetList(int mask)
    {
        var sets = Sets(mask);
        return (sets.Count == 1 ? "set " : "sets ") + string.Join(", ", sets);
    }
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

    /// <summary>A description, like what the layout is for or where it came from.</summary>
    public string Note { get; set; } = string.Empty;

    /// <summary>
    /// Who made the layout, as they chose to be named (the "Name to put on layouts you share"
    /// setting, or the xivbars user who saved it). Empty if not known. Never filled in from your character.
    /// </summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>Where the layout came from, like a saved xivbars layout's link. Empty if it was made here.</summary>
    public string Source { get; set; } = string.Empty;

    /// <summary>Job abbreviation in English, like "BLM". Turned into a game job when applying.</summary>
    public string Job { get; set; } = string.Empty;

    public BarKind Kind { get; set; } = BarKind.Hotbar;
    public DateTime Saved { get; set; }

    /// <summary>Only bars that are part of the layout. A missing bar means "leave it alone".</summary>
    public List<Bar> Bars { get; set; } = [];

    /// <summary>
    /// For cross hotbar layouts: which set your controller uses for what, if the layout says.
    /// Barkeep shows these and keeps them when saving and sharing, but never changes your game settings.
    /// </summary>
    public ControllerSets? Controller { get; set; }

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

        if (Controller != null)
        {
            if (Kind != BarKind.Cross)
                throw new LayoutFormatException("Only cross hotbar layouts have controller settings.");
            Controller.Validate();
        }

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
