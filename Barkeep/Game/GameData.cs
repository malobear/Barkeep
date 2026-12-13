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
        SlotType.GearSet => $"Gear set {slot.Id + 1}",
        SlotType.Macro => $"Macro {slot.Id}",
        _ => $"{slot.Type} {slot.Id}",
    };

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
