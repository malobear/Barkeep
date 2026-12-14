using System.Collections.Generic;
using System.Linq;
using Barkeep.Layouts;
using Xunit;

namespace Barkeep.Tests;

public class XivBarsCodecTests
{
    // Slot codes from a public Black Mage cross hotbar layout on xivbars (8 sets x 16 slots).
    // Decoded by hand in docs/xivbars-format.md.
    private const string BlackMageCross =
        "3573,155,149,36989,r7561,36986,7421,16507,158,154,3576,16506,141,152,3577,16505," +
        "7419,m25,157,156,r7559,r7562,25796,r7560,7419,m25,157,156,r7559,r7562,25796,r7560," +
        "3573,155,149,36989,r7561,36987,7421,7422,158,25795,159,16506,0,25794,g3,162";

    private static readonly HashSet<uint> RoleActions = [7559, 7560, 7561, 7562];

    private static Slot Named(Slot[] slots, string gameName) =>
        slots[Enumerable.Range(0, 16).Single(i => CrossSlots.GameSlotName(i) == gameName)];

    private static string Padded(string codes, int total) =>
        string.Join(',', codes.Split(',').Concat(Enumerable.Repeat("0", total - codes.Split(',').Length)));

    // --- Links ---

    [Theory]
    [InlineData("https://www.xivbars.com/job/BLM/80508")]
    [InlineData("https://xivbars.com/job/blm/80508")]
    [InlineData("www.xivbars.com/en/job/BLM/80508")]
    [InlineData("  https://www.xivbars.com/ja/job/BLM/80508/  ")]
    public void Saved_layout_links_give_the_layout_number(string link)
    {
        var parsed = XivBarsCodec.ParseLink(link);
        Assert.Equal("BLM", parsed.Job);
        Assert.Equal(80508, parsed.LayoutId);
        Assert.Null(parsed.Inline);
    }

    [Fact]
    public void New_links_carry_the_whole_layout()
    {
        var parsed = XivBarsCodec.ParseLink("https://www.xivbars.com/job/WHM/new?l=1&s=119,0,g4&hb=1,1");
        Assert.Null(parsed.LayoutId);
        Assert.NotNull(parsed.Inline);
        Assert.Equal(BarKind.Hotbar, parsed.Inline!.Kind);
        Assert.Equal("119,0,g4", parsed.Inline.EncodedSlots);
        Assert.False(parsed.Inline.IsPvp);
    }

    [Fact]
    public void New_links_without_l_are_cross_hotbars_like_on_the_site()
    {
        var parsed = XivBarsCodec.ParseLink("https://www.xivbars.com/job/WHM/new?s1=119");
        Assert.Equal(BarKind.Cross, parsed.Inline!.Kind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://www.eorzeacollection.com/glamour/1234")]
    [InlineData("https://www.xivbars.com/")]
    [InlineData("https://www.xivbars.com/job/BLM")]
    [InlineData("https://www.xivbars.com/job/BLACKMAGE/80508")]
    [InlineData("https://www.xivbars.com/job/BLM/new?l=1")]
    [InlineData("ftp://www.xivbars.com/job/BLM/80508")]
    public void Bad_links_are_refused_with_a_message(string link)
    {
        var e = Assert.Throws<LayoutFormatException>(() => XivBarsCodec.ParseLink(link));
        Assert.False(string.IsNullOrWhiteSpace(e.Message));
    }

    // --- Decoding ---

    [Fact]
    public void Real_layout_decodes_slot_by_slot()
    {
        var source = new XivBarsLayout("BLM", BarKind.Cross, false, Padded(BlackMageCross, 128), "Icy Veins Black Mage");
        var layout = XivBarsCodec.Decode(source, out var skipped);

        Assert.Equal(BarKind.Cross, layout.Kind);
        Assert.Equal("Icy Veins Black Mage", layout.Name);

        // Sets 4 to 8 are all empty, so they're left out and won't be touched.
        Assert.Equal([1, 2, 3], layout.Bars.Select(b => b.Number));

        // Slots land in the game's order (Left, Up, Right, Down in each group), not xivbars' order.
        var set1 = layout.Bars[0].Slots;
        Assert.Equal(new Slot(SlotType.Action, 3573), Named(set1, "LDD"));  // Ley Lines
        Assert.Equal(new Slot(SlotType.Action, 155), Named(set1, "LDL"));   // Aetherial Manipulation
        Assert.Equal(new Slot(SlotType.Action, 7561), Named(set1, "LAD"));  // Swiftcast (role action)
        Assert.Equal(new Slot(SlotType.Action, 16505), Named(set1, "RAR")); // Despair
        Assert.Equal(new Slot(SlotType.Action, 3573), set1[3]);             // LDD is the game's 4th slot

        var set3 = layout.Bars[2].Slots;
        Assert.True(Named(set3, "RAD").IsEmpty);
        Assert.Equal(new Slot(SlotType.GeneralAction, 3), Named(set3, "RAU")); // Limit Break

        // The two macro placeholders on set 2 (LDL and RDL) can't be placed.
        Assert.Equal(2, skipped.Count);
        Assert.All(skipped, s => Assert.Equal("m25", s.Code));
        Assert.Equal([(2, 1), (2, 9)], skipped.Select(s => (s.Bar, s.Slot)).Order());
        Assert.True(Named(layout.Bars[1].Slots, "LDL").IsEmpty);
    }

    [Fact]
    public void Short_slot_lists_are_padded_with_empty_slots()
    {
        var layout = XivBarsCodec.Decode(new XivBarsLayout("WHM", BarKind.Hotbar, false, "119,0,g4"), out var skipped);
        var bar = Assert.Single(layout.Bars);
        Assert.Equal(12, bar.Slots.Length);
        Assert.Equal(new Slot(SlotType.GeneralAction, 4), bar.Slots[2]);
        Assert.Empty(skipped);
    }

    [Fact]
    public void Pvp_layouts_are_refused()
    {
        Assert.Throws<LayoutFormatException>(() =>
            XivBarsCodec.Decode(new XivBarsLayout("BLM", BarKind.Hotbar, true, "29649"), out _));
    }

    [Fact]
    public void Too_many_slots_for_the_bar_kind_is_refused()
    {
        // 128 codes is a cross hotbar layout; normal hotbars only have 120 slots.
        Assert.Throws<LayoutFormatException>(() =>
            XivBarsCodec.Decode(new XivBarsLayout("BLM", BarKind.Hotbar, false, Padded("141", 128)), out _));
    }

    [Theory]
    [InlineData("o4", "Free Company")]
    [InlineData("x12", "Unknown")]
    [InlineData("12a", "Not a slot code")]
    [InlineData("-5", "Not a slot code")]
    public void Odd_codes_are_skipped_not_guessed(string code, string reasonStart)
    {
        var slot = XivBarsCodec.DecodeCode(code, out var reason);
        Assert.True(slot.IsEmpty);
        Assert.StartsWith(reasonStart, reason);
    }

    [Theory]
    [InlineData("b2", SlotType.BuddyAction, 2u)]
    [InlineData("e5", SlotType.PetAction, 5u)]
    [InlineData("c12", SlotType.MainCommand, 12u)]
    public void Prefixed_codes_map_to_their_slot_types(string code, SlotType type, uint id)
    {
        Assert.Equal(new Slot(type, id), XivBarsCodec.DecodeCode(code, out var reason));
        Assert.Null(reason);
    }

    // --- Exporting ---

    [Fact]
    public void Export_round_trips_with_role_actions_marked()
    {
        var original = Padded(BlackMageCross, 128);
        var layout = XivBarsCodec.Decode(new XivBarsLayout("BLM", BarKind.Cross, false, original), out _);

        var url = XivBarsCodec.BuildUrl(layout, RoleActions.Contains, out var notExported);

        Assert.StartsWith("https://www.xivbars.com/job/BLM/new?l=0&s=", url);
        Assert.Empty(notExported);
        // Same as what came in, except the macro placeholders, which Barkeep can't carry.
        Assert.Equal(original.Replace("m25", "0"), url.Split("&s=")[1]);
    }

    [Fact]
    public void Export_empties_slots_xivbars_cant_show_and_says_so()
    {
        var slots = new Slot[12];
        slots[0] = new Slot(SlotType.Action, 119);
        slots[1] = new Slot(SlotType.Item, 4551);
        slots[2] = new Slot(SlotType.Emote, 1);
        var layout = new Layout { Job = "whm", Kind = BarKind.Hotbar, Bars = [new Bar { Number = 2, Slots = slots }] };

        var url = XivBarsCodec.BuildUrl(layout, _ => false, out var notExported);

        var codes = url.Split("&s=")[1].Split(',');
        Assert.Equal(120, codes.Length);
        Assert.Equal("119", codes[12]); // bar 2, slot 1
        Assert.Equal("0", codes[13]);
        Assert.Equal([(2, 2), (2, 3)], notExported.Select(s => (s.Bar, s.Slot)));
        Assert.Contains("/job/WHM/new?l=1", url);
    }

    // --- Site reply ---

    [Fact]
    public void Read_reply_is_understood()
    {
        const string json = """
            {"id":80508,"title":"Icy Veins Black Mage 7.55","jobId":"BLM","isPvp":false,"layout":0,
             "encodedSlots":"3573,155","published":true}
            """;
        var layout = XivBarsCodec.ParseReadResponse(json);
        Assert.Equal(new XivBarsLayout("BLM", BarKind.Cross, false, "3573,155", "Icy Veins Black Mage 7.55",
            Source: "https://www.xivbars.com/job/BLM/80508"), layout);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{\"error\":\"nope\"}")]
    [InlineData("{\"jobId\":\"<b>\",\"encodedSlots\":\"1\"}")]
    [InlineData("<html>")]
    public void Bad_replies_are_refused_with_a_message(string json)
    {
        Assert.Throws<LayoutFormatException>(() => XivBarsCodec.ParseReadResponse(json));
    }

    [Fact]
    public void Read_request_body_matches_the_site()
    {
        Assert.Equal("{\"method\":\"read\",\"layoutId\":80508}", XivBarsCodec.BuildReadRequest(80508));
    }
}
