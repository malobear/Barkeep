using System.Linq;
using Barkeep.Layouts;
using Xunit;

namespace Barkeep.Tests;

/// <summary>Controller support: button names, which set is used for what, and keeping that in files and links.</summary>
public class ControllerTests
{
    private static Layout CrossLayout(ControllerSets? controller) => new()
    {
        Job = "BLM",
        Kind = BarKind.Cross,
        Controller = controller,
        Bars = [new Bar { Number = 1, Slots = new Slot[Layout.CrossSlots] }],
    };

    [Theory]
    [InlineData(0, ButtonStyle.PlayStation, "Hold L2, press D-pad Left")]
    [InlineData(3, ButtonStyle.PlayStation, "Hold L2, press D-pad Down")]
    [InlineData(5, ButtonStyle.PlayStation, "Hold L2, press Triangle")]
    [InlineData(7, ButtonStyle.PlayStation, "Hold L2, press Cross")]
    [InlineData(9, ButtonStyle.PlayStation, "Hold R2, press D-pad Up")]
    [InlineData(14, ButtonStyle.PlayStation, "Hold R2, press Circle")]
    [InlineData(12, ButtonStyle.Xbox, "Hold RT, press X")]
    [InlineData(15, ButtonStyle.Xbox, "Hold RT, press A")]
    public void Cross_slots_have_controller_names(int slot, ButtonStyle style, string expected) =>
        Assert.Equal(expected, CrossSlots.ControllerName(slot, style));

    [Fact]
    public void Controller_names_agree_with_the_game_slot_names()
    {
        // LAU is the top face button on the left side: Triangle, or Y.
        var lau = Enumerable.Range(0, 16).Single(i => CrossSlots.GameSlotName(i) == "LAU");
        Assert.Equal("Triangle", CrossSlots.ButtonName(lau, ButtonStyle.PlayStation));
        Assert.Equal("Y", CrossSlots.ButtonName(lau, ButtonStyle.Xbox));
    }

    [Fact]
    public void Sets_know_what_they_are_used_for()
    {
        var sets = new ControllerSets(Main: 1, WCross: 3, ExpandedHold: 2);
        Assert.Equal(["Main"], sets.RolesOf(1));
        Assert.Equal(["Expanded hold"], sets.RolesOf(2));
        Assert.Equal(["W cross hotbar"], sets.RolesOf(3));
        Assert.Empty(sets.RolesOf(4));
        Assert.Equal("Main set 1, W cross hotbar set 3, expanded hold set 2", sets.Describe());
        Assert.Equal("Main set 1, W cross hotbar off, expanded hold off", new ControllerSets().Describe());
    }

    [Fact]
    public void Out_of_range_sets_are_refused()
    {
        Assert.Throws<LayoutFormatException>(() => CrossLayout(new ControllerSets(Main: 0)).Validate());
        Assert.Throws<LayoutFormatException>(() => CrossLayout(new ControllerSets(WCross: 9)).Validate());
        var hotbar = new Layout { Job = "BLM", Kind = BarKind.Hotbar, Controller = new ControllerSets() };
        Assert.Throws<LayoutFormatException>(() => hotbar.Validate());
    }

    [Fact]
    public void Files_and_share_codes_keep_controller_sets()
    {
        var layout = CrossLayout(new ControllerSets(2, 0, 5));
        Assert.Equal(layout.Controller, LayoutFormat.FromFileJson(LayoutFormat.ToFileJson(layout)).Controller);
        Assert.Equal(layout.Controller, LayoutFormat.FromShareCode(LayoutFormat.ToShareCode(layout)).Controller);
    }

    [Fact]
    public void In_and_out_of_combat_sets_are_one_bit_per_set()
    {
        var mask = ControllerSets.Mask([1, 2, 3]);
        Assert.Equal(0b111, mask);
        Assert.Equal([1, 2, 3], ControllerSets.Sets(mask));
        Assert.Equal([5, 6], ControllerSets.Sets(ControllerSets.Mask([6, 5, 0, 9])));
        Assert.Equal("set 5", ControllerSets.SetList(ControllerSets.Mask([5])));
        Assert.Equal("sets 1, 2, 3", ControllerSets.SetList(mask));
    }

    [Fact]
    public void Sets_say_whether_they_are_for_combat()
    {
        // Malobear's setup: sets 1-3 with weapon drawn, 5-6 sheathed, W cross on 3, expanded hold on 2.
        var sets = new ControllerSets(1, 3, 2, ControllerSets.Mask([1, 2, 3]), ControllerSets.Mask([5, 6]));
        Assert.Equal(["Main", "In combat"], sets.RolesOf(1));
        Assert.Equal(["In combat", "Expanded hold"], sets.RolesOf(2));
        Assert.Equal(["Out of combat"], sets.RolesOf(5));
        Assert.Equal("Main set 1, W cross hotbar set 3, expanded hold set 2, in combat sets 1, 2, 3, out of combat sets 5, 6",
            sets.Describe());
    }

    [Fact]
    public void Files_keep_combat_sets_as_readable_lists()
    {
        var layout = CrossLayout(new ControllerSets(1, 3, 2, ControllerSets.Mask([1, 2, 3]), ControllerSets.Mask([5, 6])));
        var json = LayoutFormat.ToFileJson(layout);
        Assert.Contains("\"inCombat\": [", json);
        Assert.Equal(layout.Controller, LayoutFormat.FromFileJson(json).Controller);
        Assert.Equal(layout.Controller, LayoutFormat.FromShareCode(LayoutFormat.ToShareCode(layout)).Controller);
    }

    [Fact]
    public void Combat_sets_dont_go_to_xivbars()
    {
        var layout = CrossLayout(new ControllerSets(1, 3, 2, ControllerSets.Mask([1, 2, 3]), ControllerSets.Mask([5, 6])));
        Assert.EndsWith("&xhb=1&wxhb=3&exhb=2", XivBarsCodec.BuildUrl(layout, _ => false, out _));
    }

    [Fact]
    public void Files_without_controller_sets_still_load()
    {
        var json = LayoutFormat.ToFileJson(CrossLayout(null));
        Assert.DoesNotContain("controller", json);
        Assert.Null(LayoutFormat.FromFileJson(json).Controller);
    }

    [Fact]
    public void Xivbars_links_carry_controller_sets_both_ways()
    {
        var link = XivBarsCodec.ParseLink("https://www.xivbars.com/job/BLM/new?s=0&xhb=1&wxhb=0&exhb=2");
        var layout = XivBarsCodec.Decode(link.Inline!, out _);
        Assert.Equal(new ControllerSets(1, 0, 2), layout.Controller);

        layout.Bars.Add(new Bar { Number = 1, Slots = new Slot[Layout.CrossSlots] });
        var url = XivBarsCodec.BuildUrl(layout, _ => false, out _);
        Assert.EndsWith("&xhb=1&wxhb=0&exhb=2", url);
    }

    [Fact]
    public void Xivbars_links_without_controller_sets_have_none()
    {
        var link = XivBarsCodec.ParseLink("https://www.xivbars.com/job/BLM/new?s=0");
        Assert.Null(link.Inline!.Controller);
    }

    [Fact]
    public void Bad_controller_values_fall_back_to_the_site_defaults()
    {
        var link = XivBarsCodec.ParseLink("https://www.xivbars.com/job/BLM/new?s=0&xhb=12&wxhb=x&exhb=3");
        Assert.Equal(new ControllerSets(1, 0, 3), link.Inline!.Controller);
    }

    [Fact]
    public void Saved_xivbars_layouts_carry_controller_sets()
    {
        const string json = """{"jobId":"BLM","layout":0,"isPvp":false,"title":"t","encodedSlots":"0","xhb":1,"wxhb":0,"exhb":2}""";
        Assert.Equal(new ControllerSets(1, 0, 2), XivBarsCodec.ParseReadResponse(json).Controller);
    }

    [Fact]
    public void Normal_hotbar_layouts_never_get_controller_sets()
    {
        var link = XivBarsCodec.ParseLink("https://www.xivbars.com/job/BLM/new?l=1&s=0&xhb=2");
        Assert.Null(link.Inline!.Controller);
    }
}
