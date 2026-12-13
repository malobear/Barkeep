// Barkeep: Reads your game's cross hotbar controller settings (Character Configuration > Hotbar Settings
// > Custom): set selection for weapon drawn and sheathed, expanded hold, W cross hotbar.
// Read-only: Barkeep never changes your settings. How the game stores them: docs/controller-settings.md.

using System.Collections.Generic;
using Barkeep.Layouts;
using Dalamud.Game.Config;
using Dalamud.Plugin.Services;

namespace Barkeep.Game;

/// <summary>
/// Your cross hotbar controller settings, as the game stores them. What each stored value means
/// was checked against the Character Configuration screen in game; see docs/controller-settings.md.
/// </summary>
public sealed record GameControllerSettings(
    uint ActiveSet,
    bool WCrossOn, uint WCrossLt, uint WCrossRt,
    bool ExpandedOn, uint ExpandedLtThenRt, uint ExpandedRtThenLt,
    bool AutoSwitch, int InCombatSets, int OutOfCombatSets)
{
    // "Enable customization for when weapon is sheathed": Hotbar 1 to 8 ticks.
    private static readonly UiConfigOption[] SheathedOptions =
    [
        UiConfigOption.HotbarCrossSetChangeCustomSet1, UiConfigOption.HotbarCrossSetChangeCustomSet2,
        UiConfigOption.HotbarCrossSetChangeCustomSet3, UiConfigOption.HotbarCrossSetChangeCustomSet4,
        UiConfigOption.HotbarCrossSetChangeCustomSet5, UiConfigOption.HotbarCrossSetChangeCustomSet6,
        UiConfigOption.HotbarCrossSetChangeCustomSet7, UiConfigOption.HotbarCrossSetChangeCustomSet8,
    ];

    // "Enable customization for when weapon is drawn": Hotbar 1 to 8 ticks.
    private static readonly UiConfigOption[] DrawnOptions =
    [
        UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet1, UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet2,
        UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet3, UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet4,
        UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet5, UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet6,
        UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet7, UiConfigOption.HotbarCrossSetChangeCustomIsSwordSet8,
    ];

    /// <summary>Reads them from the game, or null if they can't be read (not logged in).</summary>
    public static GameControllerSettings? Read()
    {
        // Every one of these is stored as a whole number, even the on/off ones.
        var config = Plugin.GameConfig;
        if (!Plugin.PlayerState.IsLoaded
            || !config.TryGet(UiConfigOption.HotbarCrossActiveSet, out uint active)
            || !config.TryGet(UiConfigOption.HotbarWXHBEnable, out uint wOn)
            || !config.TryGet(UiConfigOption.HotbarWXHBSetLeft, out uint wLt)
            || !config.TryGet(UiConfigOption.HotbarWXHBSetRight, out uint wRt)
            || !config.TryGet(UiConfigOption.HotbarCrossAdvancedSetting, out uint exOn)
            // Note the swap: the game's "Right" option is LT then RT, and "Left" is RT then LT.
            || !config.TryGet(UiConfigOption.HotbarCrossAdvancedSettingRight, out uint exLtThenRt)
            || !config.TryGet(UiConfigOption.HotbarCrossAdvancedSettingLeft, out uint exRtThenLt)
            || !config.TryGet(UiConfigOption.HotbarCrossSetChangeCustomIsAuto, out uint auto)
            || !config.TryGet(UiConfigOption.HotbarCrossSetChangeCustom, out uint sheathedCustom)
            || !config.TryGet(UiConfigOption.HotbarCrossSetChangeCustomIsSword, out uint drawnCustom))
            return null;

        // The ticked sets only count when auto switching and that list's customization are both on.
        var inCombat = auto != 0 && drawnCustom != 0 ? ReadTicks(config, DrawnOptions) : 0;
        var outOfCombat = auto != 0 && sheathedCustom != 0 ? ReadTicks(config, SheathedOptions) : 0;

        return new GameControllerSettings(active, wOn != 0, wLt, wRt, exOn != 0, exLtThenRt, exRtThenLt,
            auto != 0, inCombat, outOfCombat);
    }

    private static int ReadTicks(IGameConfig config, UiConfigOption[] options)
    {
        var sets = new List<int>();
        for (var i = 0; i < options.Length; i++)
        {
            if (config.TryGet(options[i], out uint ticked) && ticked != 0)
                sets.Add(i + 1);
        }
        return ControllerSets.Mask(sets);
    }

    /// <summary>The set you fight on: the first in-combat set if you've picked some, otherwise the one showing now.</summary>
    public int MainSet
    {
        get
        {
            var inCombat = ControllerSets.Sets(InCombatSets);
            if (inCombat.Count > 0)
                return inCombat[0];
            return ActiveSet < Layout.CrossCount ? (int)ActiveSet + 1 : 1;
        }
    }

    /// <summary>One line for the window.</summary>
    public string Describe()
    {
        var text = $"W cross hotbar {(WCrossOn ? "on" : "off")}, expanded hold {(ExpandedOn ? "on" : "off")}";
        if (!AutoSwitch)
            return $"set {ActiveSet + 1} showing, no auto switching, " + text;
        return $"in combat {SetsOrAny(InCombatSets)}, out of combat {SetsOrAny(OutOfCombatSets)}, " + text;
    }

    private static string SetsOrAny(int mask) => mask == 0 ? "any set" : ControllerSets.SetList(mask);

    /// <summary>
    /// The same settings at xivbars' level of detail: one set each for main, W cross hotbar and
    /// expanded hold (the game has one per side; the LT side's set is used), plus the in and out of
    /// combat sets, which only Barkeep's own files and codes keep.
    /// </summary>
    public ControllerSets ToControllerSets() => new(
        MainSet,
        WCrossOn ? SetOf(WCrossLt) : 0,
        ExpandedOn ? SetOf(ExpandedLtThenRt) : 0,
        InCombatSets,
        OutOfCombatSets);

    /// <summary>What each controller press brings up, named with your buttons: "Double tap RT" and so on.</summary>
    public List<(string Press, string Shows)> Presses(ButtonStyle style)
    {
        var l = CrossSlots.Trigger(true, style);
        var r = CrossSlots.Trigger(false, style);
        var presses = new List<(string, string)>();
        if (AutoSwitch)
        {
            presses.Add(("Weapon drawn", Capital(SetsOrAny(InCombatSets))));
            presses.Add(("Weapon sheathed", Capital(SetsOrAny(OutOfCombatSets))));
        }
        presses.Add(($"Hold {l} or {r}", $"Set {ActiveSet + 1} (showing right now)"));
        if (WCrossOn)
        {
            presses.Add(($"Double tap {l}", DescribeHalf(WCrossLt)));
            presses.Add(($"Double tap {r}", DescribeHalf(WCrossRt)));
        }
        else
        {
            presses.Add(("Double tap", "W cross hotbar is off"));
        }
        if (ExpandedOn)
        {
            presses.Add(($"Hold {l}, then {r}", DescribeHalf(ExpandedLtThenRt)));
            presses.Add(($"Hold {r}, then {l}", DescribeHalf(ExpandedRtThenLt)));
        }
        else
        {
            presses.Add(("Hold one, then the other", "Expanded hold is off"));
        }
        return presses;
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    // A "set and half" choice is (set - 1) * 2, plus 1 for the right half: 4 is set 3 left, 5 is set 3 right.
    private static int SetOf(uint value) => value < 16 ? (int)(value / 2) + 1 : 0;

    private static string DescribeHalf(uint value) =>
        value < 16 ? $"Set {value / 2 + 1}, {(value % 2 == 0 ? "left" : "right")} half" : $"Unknown ({value})";
}
