// Barkeep: Reads the bars you have right now into a Layout. Read-only: changes nothing in the game.
// Used for: the preview, backups, Show, share codes and macros.

using System;
using System.Collections.Generic;
using System.Linq;
using Barkeep.Layouts;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace Barkeep.Game;

/// <summary>
/// Reads the hotbars you can see right now into a <see cref="Layout"/>. Read-only: nothing here changes the game.
/// </summary>
public static unsafe class HotbarReader
{
    /// <summary>The game's hotbar numbers: 0 to 9 are hotbars 1 to 10, then 10 to 17 are cross hotbar sets 1 to 8.</summary>
    public static uint GameHotbarId(BarKind kind, int barNumber) =>
        kind == BarKind.Cross ? (uint)(Layout.HotbarCount + barNumber - 1) : (uint)(barNumber - 1);

    /// <summary>
    /// Reads every bar of one kind for the current job. Bars with nothing on them are left out,
    /// unless they're listed in <paramref name="keepBars"/> (backups need to remember empty bars too).
    /// Returns null (with a reason) when the bars can't be read, like while PvP hotbars are showing.
    /// </summary>
    public static Layout? ReadCurrent(BarKind kind, string job, out string? whyNot, IReadOnlyCollection<int>? keepBars = null)
    {
        whyNot = null;
        var module = RaptureHotbarModule.Instance();
        if (module == null || !module->ModuleReady)
        {
            whyNot = "The game's hotbars aren't loaded yet.";
            return null;
        }

        if (module->PvPHotbarsActive)
        {
            whyNot = "Your PvP hotbars are showing. Barkeep leaves PvP bars alone.";
            return null;
        }

        var layout = new Layout
        {
            Job = job,
            Kind = kind,
            Saved = DateTime.UtcNow,
            // Cross hotbars carry your controller settings along, so they go into xivbars links and share codes too.
            Controller = kind == BarKind.Cross ? GameControllerSettings.Read()?.ToControllerSets() : null,
        };
        var slotCount = Layout.SlotCount(kind);

        for (var number = 1; number <= Layout.BarCount(kind); number++)
        {
            ref var hotbar = ref module->Hotbars[(int)GameHotbarId(kind, number)];
            var slots = new Slot[slotCount];
            var any = false;

            for (var s = 0; s < slotCount; s++)
            {
                ref var gameSlot = ref hotbar.Slots[s];
                slots[s] = gameSlot.CommandType == RaptureHotbarModule.HotbarSlotType.Empty
                    ? Slot.Empty
                    : new Slot((SlotType)gameSlot.CommandType, gameSlot.CommandId);
                any |= !slots[s].IsEmpty;
            }

            if (any || (keepBars?.Contains(number) ?? false))
                layout.Bars.Add(new Bar { Number = number, Slots = slots });
        }

        return layout;
    }

    /// <summary>True if this bar is set to "shared", meaning it's the same on every job.</summary>
    public static bool IsShared(BarKind kind, int barNumber)
    {
        var module = RaptureHotbarModule.Instance();
        return module != null && module->IsHotbarShared(GameHotbarId(kind, barNumber));
    }
}
