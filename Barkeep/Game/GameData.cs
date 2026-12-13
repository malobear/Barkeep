// Barkeep: Looks things up in the game's data tables: names, icons, job abbreviations, and whether
// a slot points at something real. Read-only. Used by the preview, the writer and macros.

using Barkeep.Layouts;
using Dalamud.Game;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace Barkeep.Game;

/// <summary>Names and facts from the game's own data sheets, in the client's language.</summary>
public static class GameData
{
    private const uint HighQualityOffset = 1_000_000;
    private const uint CollectableOffset = 500_000;

    /// <summary>
    /// The current job's English abbreviation, like "BLM". Layouts always use English
    /// so they match xivbars and work across game languages. Empty if not logged in.
    /// </summary>
    public static string CurrentJob()
    {
        var player = Plugin.PlayerState;
        if (!player.IsLoaded || !player.ClassJob.IsValid)
            return string.Empty;
        return JobAbbreviation(player.ClassJob.RowId);
    }

    public static string JobAbbreviation(uint classJobId) =>
        Plugin.DataManager.GetExcelSheet<ClassJob>(ClientLanguage.English).TryGetRow(classJobId, out var job)
            ? job.Abbreviation.ToString()
            : string.Empty;

    /// <summary>xivbars needs role actions (Swiftcast, Addle...) marked differently from job actions.</summary>
    public static bool IsRoleAction(uint actionId) =>
        Plugin.DataManager.GetExcelSheet<Action>().TryGetRow(actionId, out var action) && action.IsRoleAction;

    // Macro and gear set slots have no data sheet to check against, so keep them in a sane range.
    private const uint MaxMacroId = 512;
    private const uint MaxGearSetId = 100;

    /// <summary>
    /// Says whether Barkeep will put this slot on a bar. Only known slot types are written,
    /// and only with IDs that exist in the game's data, so a bad share code can't feed the game junk.
    /// Returns null if it's fine, or the reason it isn't.
    /// </summary>
    public static string? WhyNotPlaceable(Slot slot) => slot.Type switch
    {
        SlotType.Empty => null,
        SlotType.Action => Exists<Action>(slot.Id),
        SlotType.GeneralAction => Exists<GeneralAction>(slot.Id),
        SlotType.MainCommand => Exists<MainCommand>(slot.Id),
        SlotType.BuddyAction => Exists<BuddyAction>(slot.Id),
        SlotType.PetAction => Exists<PetAction>(slot.Id),
        SlotType.Emote => Exists<Emote>(slot.Id),
        SlotType.Mount => Exists<Mount>(slot.Id),
        SlotType.Companion => Exists<Companion>(slot.Id),
        SlotType.CraftAction => Exists<CraftAction>(slot.Id),
        SlotType.Item => Exists<Item>(slot.Id % CollectableOffset),
        SlotType.Macro => slot.Id < MaxMacroId ? null : "That macro number is out of range.",
        SlotType.GearSet => slot.Id < MaxGearSetId ? null : "That gear set number is out of range.",
        _ => $"Barkeep doesn't place {slot.Type} slots yet.",
    };

    /// <summary>
    /// Everything Barkeep checks before writing a slot from a code, link or file: that it's a real
    /// thing (<see cref="WhyNotPlaceable"/>) and that you have it (<see cref="Ownership"/>).
    /// </summary>
    public static string? WhyCantPlace(Slot slot) =>
        slot.IsEmpty ? null : WhyNotPlaceable(slot) ?? Ownership.WhyYouDontHave(slot);

    private static string? Exists<T>(uint id) where T : struct, IExcelRow<T> =>
        Plugin.DataManager.GetExcelSheet<T>().HasRow(id) ? null : $"The game has no {typeof(T).Name} with ID {id}.";

    private const uint BlueMageJobId = 36;

    /// <summary>
    /// The /hotbar subcommand and name that place this slot, or null if no text command can
    /// (macros, gear sets and menu commands have none). Names are in your game language,
    /// which is what the commands expect.
    /// </summary>
    public static MacroCommand? MacroCommandFor(Slot slot)
    {
        var sub = slot.Type switch
        {
            SlotType.Action => IsBlueMageSpell(slot.Id) ? "blueaction" : "action",
            SlotType.CraftAction => "action",
            SlotType.GeneralAction => "general",
            SlotType.BuddyAction => "companion",
            SlotType.PetAction => "pet",
            SlotType.Item => "item",
            SlotType.Emote => "emote",
            SlotType.Companion => "minion",
            SlotType.Mount => "mount",
            _ => null,
        };
        if (sub == null)
            return null;

        // Items are named without the (HQ) marker Barkeep adds for display.
        var name = slot.Type == SlotType.Item
            ? Name<Item>(slot.Id % CollectableOffset, i => i.Name.ToString())
            : SlotName(slot);
        return name.StartsWith("Unknown (") || name.StartsWith("Unnamed (") ? null : new MacroCommand(sub, name);
    }

    private static bool IsBlueMageSpell(uint actionId) =>
        Plugin.DataManager.GetExcelSheet<Action>().TryGetRow(actionId, out var action) && action.ClassJob.RowId == BlueMageJobId;

    /// <summary>A readable name for whatever is in a slot, for previews and lists.</summary>
    public static string SlotName(Slot slot) => slot.Type switch
    {
        SlotType.Empty => "(empty)",
        SlotType.Action => Name<Action>(slot.Id, a => a.Name.ToString()),
        SlotType.GeneralAction => Name<GeneralAction>(slot.Id, a => a.Name.ToString()),
        SlotType.MainCommand => Name<MainCommand>(slot.Id, a => a.Name.ToString()),
        SlotType.BuddyAction => Name<BuddyAction>(slot.Id, a => a.Name.ToString()),
        SlotType.PetAction => Name<PetAction>(slot.Id, a => a.Name.ToString()),
        SlotType.Emote => Name<Emote>(slot.Id, e => e.Name.ToString()),
        SlotType.Item => ItemName(slot.Id),
        SlotType.Mount => Name<Mount>(slot.Id, m => m.Singular.ToString()),
        SlotType.Companion => Name<Companion>(slot.Id, c => c.Singular.ToString()),
        SlotType.CraftAction => Name<CraftAction>(slot.Id, c => c.Name.ToString()),
        SlotType.GearSet => $"Gear set {slot.Id + 1}",
        SlotType.Macro => $"Macro {slot.Id}",
        _ => $"{slot.Type} {slot.Id}",
    };

    /// <summary>
    /// The game icon for a slot, or 0 if there isn't one to look up (empty slots, macros and
    /// gear sets, whose icons depend on your own setup).
    /// </summary>
    public static uint IconFor(Slot slot) => slot.Type switch
    {
        SlotType.Action => Icon<Action>(slot.Id, a => a.Icon),
        SlotType.GeneralAction => Icon<GeneralAction>(slot.Id, a => (uint)a.Icon),
        SlotType.MainCommand => Icon<MainCommand>(slot.Id, a => (uint)a.Icon),
        SlotType.BuddyAction => Icon<BuddyAction>(slot.Id, a => (uint)a.Icon),
        SlotType.PetAction => Icon<PetAction>(slot.Id, a => (uint)a.Icon),
        SlotType.Emote => Icon<Emote>(slot.Id, e => e.Icon),
        SlotType.Item => Icon<Item>(slot.Id % CollectableOffset, i => i.Icon),
        SlotType.Mount => Icon<Mount>(slot.Id, m => m.Icon),
        SlotType.Companion => Icon<Companion>(slot.Id, c => c.Icon),
        SlotType.CraftAction => Icon<CraftAction>(slot.Id, c => c.Icon),
        _ => 0,
    };

    private static uint Icon<T>(uint id, System.Func<T, uint> icon) where T : struct, IExcelRow<T> =>
        Plugin.DataManager.GetExcelSheet<T>().TryGetRow(id, out var row) ? icon(row) : 0;

    private static string ItemName(uint id)
    {
        var suffix = "";
        if (id >= HighQualityOffset)
        {
            id -= HighQualityOffset;
            suffix = " (HQ)";
        }
        else if (id >= CollectableOffset)
        {
            id -= CollectableOffset;
            suffix = " (collectable)";
        }
        return Name<Item>(id, i => i.Name.ToString()) + suffix;
    }

    private static string Name<T>(uint id, System.Func<T, string> name) where T : struct, IExcelRow<T>
    {
        if (!Plugin.DataManager.GetExcelSheet<T>().TryGetRow(id, out var row))
            return $"Unknown ({id})";
        var text = name(row);
        return string.IsNullOrWhiteSpace(text) ? $"Unnamed ({id})" : text;
    }
}
