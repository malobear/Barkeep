using System.Linq;
using Barkeep.Layouts;
using Xunit;

namespace Barkeep.Tests;

public class CrossSlotsTests
{
    [Fact]
    public void Game_slot_names_follow_the_lodestone_numbering()
    {
        // The Lodestone page numbers them LDL = LD1, LDU = LD2, LDR = LD3, LDD = LD4, and so on.
        Assert.Equal(
            ["LDL", "LDU", "LDR", "LDD", "LAL", "LAU", "LAR", "LAD", "RDL", "RDU", "RDR", "RDD", "RAL", "RAU", "RAR", "RAD"],
            Enumerable.Range(0, 16).Select(CrossSlots.GameSlotName));
    }

    [Fact]
    public void Xivbars_order_maps_to_the_same_named_slot()
    {
        // xivbars' slot names, in xivbars' own order (from its source code).
        string[] xivbars =
            ["LDD", "LDL", "LDU", "LDR", "LAD", "LAL", "LAU", "LAR", "RDD", "RDL", "RDU", "RDR", "RAD", "RAL", "RAU", "RAR"];

        for (var x = 0; x < 16; x++)
            Assert.Equal(xivbars[x], CrossSlots.GameSlotName(CrossSlots.FromXivBars(x)));
    }

    [Fact]
    public void Converting_there_and_back_is_lossless()
    {
        for (var i = 0; i < 16; i++)
        {
            Assert.Equal(i, CrossSlots.ToXivBars(CrossSlots.FromXivBars(i)));
            Assert.Equal(i, CrossSlots.FromXivBars(CrossSlots.ToXivBars(i)));
        }
    }
}
