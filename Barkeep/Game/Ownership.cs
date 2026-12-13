using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Barkeep.Layouts;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using Action = Lumina.Excel.Sheets.Action;

namespace Barkeep.Game;

/// <summary>
/// Checks that you actually have what a slot points at: an action your current job has learned,
/// a mount or minion you own, an emote you've unlocked, an item you're carrying. Barkeep only
/// puts things on your bars that you could have dragged there yourself.
/// </summary>
public static class Ownership
{
    private const uint BlueMageJobId = 36;
    private const uint HighQualityOffset = 1_000_000;
    private const uint CollectableOffset = 500_000;

    // The preview asks about every slot every frame, so answers are kept for a couple of seconds.
    private static readonly Dictionary<(Slot, uint Job), string?> Cache = [];
    private static long cacheClearedAt;
    private const long CacheMilliseconds = 2000;

    private static Dictionary<uint, AozAction>? blueSpells;

    /// <summary>Null if you have it, or the reason you don't.</summary>
    public static string? WhyYouDontHave(Slot slot)
    {
        var player = Plugin.PlayerState;
        if (!player.IsLoaded || !player.ClassJob.IsValid)
            return "Not logged in.";

        var now = Environment.TickCount64;
        if (now - cacheClearedAt > CacheMilliseconds)
        {
            Cache.Clear();
            cacheClearedAt = now;
        }

        var key = (slot, player.ClassJob.RowId);
        if (!Cache.TryGetValue(key, out var why))
        {
            why = Check(slot, player.ClassJob.Value);
            Cache[key] = why;
        }
        return why;
    }

    private static string? Check(Slot slot, ClassJob job)
    {
        var unlocks = Plugin.UnlockState;
        var data = Plugin.DataManager;
        switch (slot.Type)
        {
            case SlotType.Action:
                return data.GetExcelSheet<Action>().TryGetRow(slot.Id, out var action) ? CheckAction(action, job) : "Unknown action.";

            case SlotType.CraftAction:
                if (!data.GetExcelSheet<CraftAction>().TryGetRow(slot.Id, out var craft))
                    return "Unknown action.";
                if (craft.ClassJob.RowId != job.RowId)
                    return "That's another crafter's action.";
                if (craft.ClassJobLevel > Plugin.PlayerState.Level)
                    return $"Needs level {craft.ClassJobLevel}.";
                return unlocks.IsCraftActionUnlocked(craft) ? null : "You haven't learned this yet.";

            case SlotType.GeneralAction:
                return data.GetExcelSheet<GeneralAction>().TryGetRow(slot.Id, out var general) && unlocks.IsGeneralActionUnlocked(general)
                    ? null : "You haven't unlocked this yet.";

            case SlotType.BuddyAction:
                return data.GetExcelSheet<BuddyAction>().TryGetRow(slot.Id, out var buddy) && unlocks.IsBuddyActionUnlocked(buddy)
                    ? null : "Your chocobo hasn't learned this yet.";

            case SlotType.Emote:
                return data.GetExcelSheet<Emote>().TryGetRow(slot.Id, out var emote) && unlocks.IsEmoteUnlocked(emote)
                    ? null : "You haven't unlocked this emote.";

            case SlotType.Mount:
                return data.GetExcelSheet<Mount>().TryGetRow(slot.Id, out var mount) && unlocks.IsMountUnlocked(mount)
                    ? null : "You don't have this mount.";

            case SlotType.Companion:
                return data.GetExcelSheet<Companion>().TryGetRow(slot.Id, out var minion) && unlocks.IsCompanionUnlocked(minion)
                    ? null : "You don't have this minion.";

            case SlotType.Item:
                return HasItem(slot.Id) ? null : "You don't have this item with you.";

            default:
                // Menu commands are open to everyone. Pet actions only work with the pet out.
                // Macros and gear sets are your own numbered slots.
                return null;
        }
    }

    private static string? CheckAction(Action action, ClassJob job)
    {
        if (action.IsPvP)
            return "That's a PvP action.";
        if (!IsForJob(action, job))
            return "That's not one of your current job's actions.";
        if (action.ClassJobLevel > Plugin.PlayerState.Level)
            return $"Needs level {action.ClassJobLevel}.";

        if (action.ClassJob.RowId == BlueMageJobId)
        {
            blueSpells ??= Plugin.DataManager.GetExcelSheet<AozAction>()
                .Where(a => a.Action.RowId != 0)
                .GroupBy(a => a.Action.RowId)
                .ToDictionary(g => g.Key, g => g.First());
            if (blueSpells.TryGetValue(action.RowId, out var spell))
                return Plugin.UnlockState.IsAozActionUnlocked(spell) ? null : "You haven't learned this spell yet.";
        }

        return Plugin.UnlockState.IsActionUnlocked(action) ? null : "You haven't learned this yet.";
    }

    // ClassJobCategory has one true/false column per job, named by its English abbreviation (BLM, WHM...).
    private static readonly Dictionary<string, PropertyInfo?> CategoryColumns = [];

    private static bool IsForJob(Action action, ClassJob job)
    {
        if (action.ClassJob.RowId == job.RowId || (action.ClassJob.RowId != 0 && action.ClassJob.RowId == job.ClassJobParent.RowId))
            return true;
        if (!action.ClassJobCategory.IsValid)
            return false;

        var abbreviation = GameData.JobAbbreviation(job.RowId);
        if (!CategoryColumns.TryGetValue(abbreviation, out var column))
        {
            column = typeof(ClassJobCategory).GetProperty(abbreviation, BindingFlags.Public | BindingFlags.Instance);
            if (column?.PropertyType != typeof(bool))
                column = null;
            CategoryColumns[abbreviation] = column;
        }
        return column?.GetValue(action.ClassJobCategory.Value) is true;
    }

    private static unsafe bool HasItem(uint id)
    {
        var inventory = InventoryManager.Instance();
        if (inventory == null)
            return false;

        var hq = id >= HighQualityOffset;
        var collectable = !hq && id >= CollectableOffset;
        var baseId = hq ? id - HighQualityOffset : collectable ? id - CollectableOffset : id;
        return inventory->GetInventoryItemCount(baseId, hq, checkEquipped: true, checkArmory: true,
            minCollectability: (short)(collectable ? 1 : 0)) > 0;
    }
}
