// Barkeep: Checks you could have a slot on your bars yourself: your job's actions, your mounts,
// minions and emotes. Read-only. Used by HotbarWriter (to skip) and BarView (to mark yellow).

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
/// Checks that a slot is something you could have on your bars yourself: an action of your current
/// job, a mount or minion you own, an emote you've unlocked.
/// Your own job's actions are allowed before you've learned them (the game keeps those on your
/// bars too, greyed out, when you sync down), so a layout can be set up once and filled in as
/// you level. Items you've run out of go on too, at 0, as in the game.
/// </summary>
public static class Ownership
{
    private const uint BlueMageJobId = 36;
    private const uint HighQualityOffset = 1_000_000;
    private const uint CollectableOffset = 500_000;

    // The preview asks about every slot every frame, so answers are kept for a couple of seconds.
    private static readonly Dictionary<(Slot, uint Job), (string? Block, string? Note)> Cache = [];
    private static long cacheClearedAt;
    private const long CacheMilliseconds = 2000;

    private static Dictionary<uint, AozAction>? blueSpells;

    /// <summary>Null if it can go on your bars, or the reason it can't.</summary>
    public static string? WhyYouDontHave(Slot slot) => Lookup(slot).Block;

    /// <summary>
    /// For your own job's actions that will go on but you can't use yet: "Needs level 90" and the like.
    /// Null otherwise.
    /// </summary>
    public static string? StillToLearn(Slot slot) => Lookup(slot).Note;

    private static (string? Block, string? Note) Lookup(Slot slot)
    {
        var player = Plugin.PlayerState;
        if (!player.IsLoaded || !player.ClassJob.IsValid)
            return ("Not logged in.", null);

        var now = Environment.TickCount64;
        if (now - cacheClearedAt > CacheMilliseconds)
        {
            Cache.Clear();
            cacheClearedAt = now;
        }

        var key = (slot, player.ClassJob.RowId);
        if (!Cache.TryGetValue(key, out var answer))
        {
            answer = slot.Type switch
            {
                SlotType.Action => Plugin.DataManager.GetExcelSheet<Action>().TryGetRow(slot.Id, out var action)
                    ? CheckAction(action, player.ClassJob.Value) : ("Unknown action.", null),
                SlotType.CraftAction => CheckCraftAction(slot.Id, player.ClassJob.Value),
                // Items stay on your bars at 0 when you run out, so ones you don't have go on too
                // (raid food and potions you'll buy later).
                SlotType.Item => (null, HasItem(slot.Id) ? null : "You don't have any right now. It goes on and works once you do."),
                _ => (Check(slot), null),
            };
            Cache[key] = answer;
        }
        return answer;
    }

    private static string? Check(Slot slot)
    {
        var unlocks = Plugin.UnlockState;
        var data = Plugin.DataManager;
        switch (slot.Type)
        {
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

            default:
                // Menu commands are open to everyone. Pet actions only work with the pet out.
                // Macros and gear sets are your own numbered slots.
                return null;
        }
    }

    private static (string? Block, string? Note) CheckAction(Action action, ClassJob job)
    {
        if (action.IsPvP)
            return ("That's a PvP action.", null);
        if (!IsForJob(action, job))
            return ("That's not one of your current job's actions.", null);
        if (action.ClassJobLevel > Plugin.PlayerState.Level)
            return (null, $"Needs level {action.ClassJobLevel}. It goes on now and works once you get there.");

        var learned = Plugin.UnlockState.IsActionUnlocked(action);
        if (action.ClassJob.RowId == BlueMageJobId)
        {
            blueSpells ??= Plugin.DataManager.GetExcelSheet<AozAction>()
                .Where(a => a.Action.RowId != 0)
                .GroupBy(a => a.Action.RowId)
                .ToDictionary(g => g.Key, g => g.First());
            if (blueSpells.TryGetValue(action.RowId, out var spell))
                learned = Plugin.UnlockState.IsAozActionUnlocked(spell);
        }
        return (null, learned ? null : "You haven't learned this yet. It goes on now and works once you do.");
    }

    private static (string? Block, string? Note) CheckCraftAction(uint id, ClassJob job)
    {
        if (!Plugin.DataManager.GetExcelSheet<CraftAction>().TryGetRow(id, out var craft))
            return ("Unknown action.", null);
        if (craft.ClassJob.RowId != job.RowId)
            return ("That's another crafter's action.", null);
        if (craft.ClassJobLevel > Plugin.PlayerState.Level)
            return (null, $"Needs level {craft.ClassJobLevel}. It goes on now and works once you get there.");
        return (null, Plugin.UnlockState.IsCraftActionUnlocked(craft) ? null : "You haven't learned this yet. It goes on now and works once you do.");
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
