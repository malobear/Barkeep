// Barkeep: The one table for cross hotbar slot order (xivbars and the game list directions differently).
// Used by: XivBarsCodec, MacroText and the preview drawing. Tested in Barkeep.Tests/CrossSlotsTests.cs.

namespace Barkeep.Layouts;

/// <summary>
/// The one place that knows how cross hotbar slots are ordered.
/// <para>
/// A cross hotbar set has 16 slots in four groups of 4: left D-pad (LD), left buttons (LA),
/// right D-pad (RD), right buttons (RA). Inside each group the slots are Left, Up, Right, Down.
/// The game's own slot names (LDL, LDU, LDR, LDD...) are numbered in that order on the
/// official Lodestone page for /crosshotbar, so Barkeep's <see cref="Layout"/> uses it.
/// </para>
/// <para>
/// xivbars stores each group as Down, Left, Up, Right instead, so its layouts get turned
/// round on the way in and out.
/// </para>
/// <para>
/// <b>Still to confirm in game (build step 6).</b> If it turns out wrong, fix these tables; nothing else needs to change.
/// </para>
/// </summary>
public static class CrossSlots
{
    private static readonly string[] Groups = ["LD", "LA", "RD", "RA"];

    /// <summary>Direction letters in Barkeep's (game) order within a group.</summary>
    private static readonly char[] GameDirections = ['L', 'U', 'R', 'D'];

    /// <summary>For each xivbars position in a group (Down, Left, Up, Right), the game position.</summary>
    private static readonly int[] XivBarsToGameInGroup = [3, 0, 1, 2];

    /// <summary>For each game position in a group (Left, Up, Right, Down), the xivbars position.</summary>
    private static readonly int[] GameToXivBarsInGroup = [1, 2, 3, 0];

    /// <summary>The game's name for a slot, like "LDL", as used by /crosshotbar.</summary>
    public static string GameSlotName(int gameIndex) => Groups[gameIndex / 4] + GameDirections[gameIndex % 4];

    /// <summary>The direction (L, U, R or D) of a slot within its group, for drawing the diamond.</summary>
    public static char Direction(int gameIndex) => GameDirections[gameIndex % 4];

    public static int FromXivBars(int xivBarsIndex) => xivBarsIndex / 4 * 4 + XivBarsToGameInGroup[xivBarsIndex % 4];

    public static int ToXivBars(int gameIndex) => gameIndex / 4 * 4 + GameToXivBarsInGroup[gameIndex % 4];

    // --- Controller names ------------------------------------------------------------------

    /// <summary>Slots 0 to 7 are the left side (hold L2), 8 to 15 the right side (hold R2).</summary>
    public static bool IsLeftSide(int gameIndex) => gameIndex < 8;

    /// <summary>The first group of 4 on each side is the D-pad, the second the face buttons.</summary>
    public static bool IsDPad(int gameIndex) => gameIndex / 4 % 2 == 0;

    /// <summary>"L2" or "R2" (PlayStation), "LT" or "RT" (Xbox).</summary>
    public static string Trigger(bool left, ButtonStyle style) =>
        style == ButtonStyle.Xbox ? (left ? "LT" : "RT") : (left ? "L2" : "R2");

    /// <summary>The button for a slot, like "D-pad Up", "Triangle" or "Y".</summary>
    public static string ButtonName(int gameIndex, ButtonStyle style)
    {
        var direction = Direction(gameIndex);
        if (IsDPad(gameIndex))
            return "D-pad " + direction switch { 'L' => "Left", 'U' => "Up", 'R' => "Right", _ => "Down" };
        return style == ButtonStyle.Xbox
            ? direction switch { 'L' => "X", 'U' => "Y", 'R' => "B", _ => "A" }
            : direction switch { 'L' => "Square", 'U' => "Triangle", 'R' => "Circle", _ => "Cross" };
    }

    /// <summary>How you press a slot, like "Hold L2, press Triangle".</summary>
    public static string ControllerName(int gameIndex, ButtonStyle style) =>
        $"Hold {Trigger(IsLeftSide(gameIndex), style)}, press {ButtonName(gameIndex, style)}";
}
