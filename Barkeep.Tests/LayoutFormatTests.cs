using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Barkeep.Layouts;
using Xunit;

namespace Barkeep.Tests;

public class LayoutFormatTests
{
    private static Layout Sample()
    {
        var bar1 = new Slot[12];
        bar1[0] = new Slot(SlotType.Action, 141);
        bar1[1] = new Slot(SlotType.Macro, 3);
        bar1[2] = new Slot(SlotType.Item, 4551);
        bar1[11] = new Slot((SlotType)35, 7); // a type Barkeep doesn't name is kept as-is

        var bar4 = new Slot[12];
        bar4[5] = new Slot(SlotType.GearSet, 2);

        return new Layout
        {
            Name = "Black Mage raid",
            Note = "Fire on 1, ice on 2.",
            Job = "BLM",
            Kind = BarKind.Hotbar,
            Saved = new DateTime(2026, 12, 12, 20, 0, 0, DateTimeKind.Utc),
            Bars = [new Bar { Number = 4, Slots = bar4 }, new Bar { Number = 1, Slots = bar1 }],
        };
    }

    private static void AssertSameLayout(Layout expected, Layout actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.Note, actual.Note);
        Assert.Equal(expected.Job, actual.Job);
        Assert.Equal(expected.Kind, actual.Kind);
        Assert.Equal(expected.Bars.Count, actual.Bars.Count);
        foreach (var bar in expected.Bars)
            Assert.Equal(bar.Slots, actual.Bars.Find(b => b.Number == bar.Number)!.Slots);
    }

    [Fact]
    public void Share_codes_round_trip()
    {
        var code = LayoutFormat.ToShareCode(Sample());
        Assert.StartsWith(LayoutFormat.SharePrefix, code);
        AssertSameLayout(Sample(), LayoutFormat.FromShareCode(code));
    }

    [Fact]
    public void Share_codes_survive_being_pasted_from_chat()
    {
        var code = LayoutFormat.ToShareCode(Sample());
        var mangled = "  " + code[..20] + "\n" + code[20..40] + " " + code[40..] + "\r\n";
        AssertSameLayout(Sample(), LayoutFormat.FromShareCode(mangled));
    }

    [Fact]
    public void Files_round_trip_and_are_readable()
    {
        var json = LayoutFormat.ToFileJson(Sample());
        Assert.Contains("\"name\": \"Black Mage raid\"", json);
        Assert.Contains("\"kind\": \"hotbar\"", json);
        var back = LayoutFormat.FromFileJson(json);
        AssertSameLayout(Sample(), back);
        Assert.Equal(Sample().Saved, back.Saved.ToUniversalTime());
    }

    [Theory]
    [InlineData("hello")]
    [InlineData("BARKEEP1:not base64!!")]
    [InlineData("BARKEEP1:AAAA")]
    public void Damaged_codes_are_refused_with_a_message(string code)
    {
        Assert.Throws<LayoutFormatException>(() => LayoutFormat.FromShareCode(code));
    }

    [Fact]
    public void Newer_versions_ask_for_an_update()
    {
        var e = Assert.Throws<LayoutFormatException>(() =>
            LayoutFormat.FromFileJson("{\"v\":2,\"job\":\"BLM\",\"kind\":\"hotbar\",\"bars\":[]}"));
        Assert.Contains("newer Barkeep", e.Message);
    }

    [Theory]
    [InlineData("{\"v\":1,\"job\":\"BLM\",\"kind\":\"hotbar\",\"bars\":[{\"bar\":11,\"slots\":[]}]}")] // no bar 11
    [InlineData("{\"v\":1,\"job\":\"BLM\",\"kind\":\"hotbar\",\"bars\":[{\"bar\":1,\"slots\":[[1,141]]}]}")] // too few slots
    [InlineData("{\"v\":1,\"job\":\"BLM\",\"kind\":\"sideways\",\"bars\":[]}")]
    [InlineData("{\"job\":\"BLM\",\"kind\":\"hotbar\",\"bars\":[]}")] // no version
    [InlineData("[1,2,3]")]
    public void Bad_files_are_refused_with_a_message(string json)
    {
        Assert.Throws<LayoutFormatException>(() => LayoutFormat.FromFileJson(json));
    }

    [Fact]
    public void Slots_with_out_of_range_numbers_are_refused()
    {
        var slots = string.Join(',', Enumerable.Repeat("[0,0]", 11));
        var json = "{\"v\":1,\"job\":\"BLM\",\"kind\":\"hotbar\",\"bars\":[{\"bar\":1,\"slots\":[[300,1]," + slots + "]}]}";
        Assert.Throws<LayoutFormatException>(() => LayoutFormat.FromFileJson(json));
    }

    [Fact]
    public void Codes_that_unpack_into_something_huge_are_refused()
    {
        // Lots of spaces zip down to almost nothing but unpack to megabytes.
        var json = "{\"v\":1" + new string(' ', 4 * 1024 * 1024) + "}";
        using var output = new MemoryStream();
        using (var zip = new DeflateStream(output, CompressionLevel.SmallestSize))
            zip.Write(Encoding.UTF8.GetBytes(json));
        var code = LayoutFormat.SharePrefix + Convert.ToBase64String(output.ToArray());

        var e = Assert.Throws<LayoutFormatException>(() => LayoutFormat.FromShareCode(code));
        Assert.Contains("too big", e.Message);
    }

    [Fact]
    public void Long_names_are_clipped()
    {
        var layout = Sample();
        layout.Name = new string('a', 500);
        var back = LayoutFormat.FromShareCode(LayoutFormat.ToShareCode(layout));
        Assert.Equal(LayoutFormat.MaxNameLength, back.Name.Length);
    }
}
