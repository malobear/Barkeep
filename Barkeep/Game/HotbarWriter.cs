// Barkeep: THE ONE PLACE BARKEEP CHANGES YOUR BARS. Runs only when you press Apply or Undo.
// Checks it's allowed, backs up first, skips anything you couldn't have, then writes each slot
// with the game's own SetAndSaveSlot. Uses: HotbarReader, Backups, GameData, Ownership.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Barkeep.Layouts;
using Barkeep.Library;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace Barkeep.Game;

/// <summary>What happened when a layout was applied.</summary>
public sealed record ApplyResult(int Written, List<SkippedSlot> Skipped, Layout? Backup, string? BackupPath);

/// <summary>
/// Puts a layout onto your bars. This is the only part of Barkeep that changes the game.
/// It does the same thing as dragging each action onto the bar yourself, for the job you're on now.
/// </summary>
public static unsafe class HotbarWriter
{
    /// <summary>Says why a layout can't be applied right now, or null if it can.</summary>
    public static string? WhyCantApply(Layout layout)
    {
        var job = GameData.CurrentJob();
        if (job.Length == 0)
            return "Log in to a character first.";
        if (!string.Equals(layout.Job, job, StringComparison.OrdinalIgnoreCase))
            return $"This layout is for {layout.Job}. Switch to {layout.Job} to apply it.";

        if (Plugin.ClientState.IsPvP)
            return "You're in a PvP area. Barkeep leaves your bars alone in PvP.";
        if (Plugin.Condition[ConditionFlag.InCombat])
            return "You're in combat. Bars can be changed once the fight is over.";

        var module = RaptureHotbarModule.Instance();
        if (module == null || !module->ModuleReady)
            return "The game's hotbars aren't loaded yet.";
        if (module->PvPHotbarsActive)
            return "Your PvP hotbars are showing. Barkeep leaves PvP bars alone.";
        return null;
    }

    /// <summary>
    /// Applies the chosen bars of a layout. Takes a backup of those bars first and stops if the
    /// backup can't be saved. Must run on the game's framework thread.
    /// </summary>
    /// <param name="bars">Which of the layout's bars to write (bar numbers from 1).</param>
    /// <param name="clearEmpty">Also empty slots that are empty in the layout. Off means leave those slots as they are.</param>
    /// <param name="backups">Where to save the backup, or null to skip it (used by Undo).</param>
    /// <param name="readFromGame">
    /// True when the layout was read straight off your bars earlier (Undo). Then every slot is
    /// put back as it was, even kinds Barkeep doesn't place from codes or links.
    /// </param>
    /// <param name="leaveAlone">
    /// Slots the layout couldn't fill when it was read (like xivbars macro placeholders). These are
    /// never touched, even with <paramref name="clearEmpty"/> on, so they don't wipe what you have there.
    /// </param>
    public static ApplyResult Apply(Layout layout, IReadOnlyCollection<int> bars, bool clearEmpty, Backups? backups,
        bool readFromGame = false, IReadOnlyCollection<SkippedSlot>? leaveAlone = null)
    {
        layout.Validate();
        var reason = WhyCantApply(layout);
        if (reason != null)
            throw new InvalidOperationException(reason);

        var targets = layout.Bars.Where(b => bars.Contains(b.Number)).ToList();
        if (targets.Count == 0)
            throw new InvalidOperationException("Pick at least one bar to apply.");

        Layout? backup = null;
        string? backupPath = null;
        if (backups != null)
        {
            backup = HotbarReader.ReadCurrent(layout.Kind, layout.Job, out var whyNot, targets.Select(b => b.Number).ToList())
                     ?? throw new InvalidOperationException(whyNot ?? "Couldn't read your bars to back them up.");
            backup.Bars.RemoveAll(b => !bars.Contains(b.Number));
            backup.Name = $"Before applying {(layout.Name.Length > 0 ? layout.Name : "a layout")}";
            try
            {
                backupPath = backups.Save(backup);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException($"Couldn't save a backup, so nothing was changed. {e.Message}", e);
            }
        }

        var module = RaptureHotbarModule.Instance();
        var skipped = new List<SkippedSlot>();
        var written = 0;

        foreach (var bar in targets)
        {
            var hotbarId = HotbarReader.GameHotbarId(layout.Kind, bar.Number);
            for (var s = 0; s < bar.Slots.Length; s++)
            {
                var slot = bar.Slots[s];
                if (slot.IsEmpty && !clearEmpty)
                    continue;
                if (leaveAlone != null && leaveAlone.Any(x => x.Bar == bar.Number && x.Slot == s + 1))
                    continue;

                var why = readFromGame ? null : GameData.WhyCantPlace(slot);
                if (why != null)
                {
                    skipped.Add(new SkippedSlot(bar.Number, s + 1, GameData.SlotName(slot), why));
                    continue;
                }

                module->SetAndSaveSlot(hotbarId, (uint)s, (RaptureHotbarModule.HotbarSlotType)slot.Type, slot.Id,
                    ignoreSharedHotbars: false, allowSaveToPvP: false);
                written++;
            }
        }

        Plugin.Log.Information($"Applied {written} slot(s) to {layout.Job} {layout.Kind} bars {string.Join(",", targets.Select(b => b.Number))}.");
        return new ApplyResult(written, skipped, backup, backupPath);
    }
}
