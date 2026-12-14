using Barkeep.Layouts;
using Xunit;

namespace Barkeep.Tests;

/// <summary>A layout's name, note, author and source: kept in files and codes, and filled in from xivbars.</summary>
public class LayoutInfoTests
{
    private static Layout Sample() => new()
    {
        Name = "Raid bars",
        Note = "For savage. Potions on 3.",
        Author = "Malo",
        Source = "https://www.xivbars.com/job/BLM/80508",
        Job = "BLM",
        Kind = BarKind.Hotbar,
        Bars = [new Bar { Number = 1, Slots = new Slot[Layout.HotbarSlots] }],
    };

    [Fact]
    public void Files_and_share_codes_keep_author_note_and_source()
    {
        foreach (var copy in new[]
                 {
                     LayoutFormat.FromFileJson(LayoutFormat.ToFileJson(Sample())),
                     LayoutFormat.FromShareCode(LayoutFormat.ToShareCode(Sample())),
                 })
        {
            Assert.Equal("Raid bars", copy.Name);
            Assert.Equal("For savage. Potions on 3.", copy.Note);
            Assert.Equal("Malo", copy.Author);
            Assert.Equal("https://www.xivbars.com/job/BLM/80508", copy.Source);
        }
    }

    [Fact]
    public void Empty_author_and_source_are_left_out_of_files()
    {
        var layout = Sample();
        layout.Author = "";
        layout.Source = "";
        var json = LayoutFormat.ToFileJson(layout);
        Assert.DoesNotContain("author", json);
        Assert.DoesNotContain("source", json);
        Assert.Equal("", LayoutFormat.FromFileJson(json).Author);
    }

    [Fact]
    public void Long_authors_are_cut_short()
    {
        var layout = Sample();
        layout.Author = new string('a', 500);
        Assert.Equal(LayoutFormat.MaxAuthorLength, LayoutFormat.FromShareCode(LayoutFormat.ToShareCode(layout)).Author.Length);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/system32")]
    [InlineData("not a link")]
    public void Sources_that_arent_web_links_are_dropped(string source)
    {
        var layout = Sample();
        layout.Source = source;
        Assert.Equal("", LayoutFormat.FromFileJson(LayoutFormat.ToFileJson(layout)).Source);
    }

    [Theory]
    [InlineData("https://www.xivbars.com/job/BLM/80508", true)]
    [InlineData("https://xivbars.com/job/BLM/80508", true)]
    [InlineData("http://www.xivbars.com/job/BLM/80508", false)]
    [InlineData("https://xivbars.com.example.com/job/BLM/1", false)]
    [InlineData("https://example.com/?u=xivbars.com", false)]
    public void Only_xivbars_links_are_offered_to_open(string url, bool expected) =>
        Assert.Equal(expected, XivBarsCodec.IsXivBarsLink(url));

    [Fact]
    public void Saved_xivbars_layouts_bring_their_description_author_and_link()
    {
        const string json = """
            {"id":80508,"title":" Icy Veins Black Mage ","description":"From the Icy Veins guide.",
             "jobId":"BLM","isPvp":false,"layout":1,"encodedSlots":"141","user":{"name":"someone","id":1}}
            """;
        var layout = XivBarsCodec.Decode(XivBarsCodec.ParseReadResponse(json), out _);

        Assert.Equal("Icy Veins Black Mage", layout.Name);
        Assert.Equal("From the Icy Veins guide.", layout.Note);
        Assert.Equal("someone", layout.Author);
        Assert.Equal("https://www.xivbars.com/job/BLM/80508", layout.Source);
    }

    [Fact]
    public void Xivbars_share_links_have_no_name_or_author()
    {
        var link = XivBarsCodec.ParseLink("https://www.xivbars.com/job/BLM/new?l=1&s=141");
        var layout = XivBarsCodec.Decode(link.Inline!, out _);
        Assert.Equal("", layout.Name);
        Assert.Equal("", layout.Author);
        Assert.Equal("", layout.Source);
    }
}
