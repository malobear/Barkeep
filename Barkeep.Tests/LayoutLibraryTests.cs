using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Barkeep.Layouts;
using Barkeep.Library;
using Xunit;

namespace Barkeep.Tests;

public sealed class LayoutLibraryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "barkeep-tests-" + Guid.NewGuid().ToString("N"));
    private readonly List<string> recycled = [];
    private readonly LayoutLibrary library;

    public LayoutLibraryTests()
    {
        library = new LayoutLibrary(() => root, path =>
        {
            recycled.Add(path);
            File.Delete(path);
        });
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    private static Layout Make(string name, string job = "BLM")
    {
        var slots = new Slot[12];
        slots[0] = new Slot(SlotType.Action, 141);
        return new Layout { Name = name, Job = job, Kind = BarKind.Hotbar, Bars = [new Bar { Number = 1, Slots = slots }] };
    }

    [Fact]
    public void Saved_layouts_show_up_with_their_group()
    {
        library.Save(Make("Raid"), "");
        library.Save(Make("Savage", "WHM"), "Raid stuff");

        Assert.Equal(2, library.Entries.Count);
        Assert.True(File.Exists(Path.Combine(root, "Raid.barkeep.json")));
        Assert.True(File.Exists(Path.Combine(root, "Raid stuff", "Savage.barkeep.json")));
        var savage = library.Entries.Single(e => e.DisplayName == "Savage");
        Assert.Equal("Raid stuff", savage.Group);
        Assert.Equal("WHM", savage.Layout!.Job);
    }

    [Fact]
    public void Saving_never_overwrites_unless_asked()
    {
        library.Save(Make("Raid"), "");
        Assert.True(library.Exists("Raid", ""));
        Assert.Throws<IOException>(() => library.Save(Make("Raid", "WHM"), ""));
        Assert.Equal("BLM", library.Entries.Single().Layout!.Job);

        library.Save(Make("Raid", "WHM"), "", overwrite: true);
        Assert.Equal("WHM", library.Entries.Single().Layout!.Job);
    }

    [Fact]
    public void Broken_files_are_listed_with_a_reason_and_left_alone()
    {
        Directory.CreateDirectory(root);
        var broken = Path.Combine(root, "Broken.barkeep.json");
        File.WriteAllText(broken, "{ not json");
        File.WriteAllText(Path.Combine(root, "notes.txt"), "not a layout");
        library.Refresh();

        var entry = Assert.Single(library.Entries);
        Assert.Null(entry.Layout);
        Assert.False(string.IsNullOrEmpty(entry.Error));
        Assert.Equal("{ not json", File.ReadAllText(broken));
        Assert.Throws<IOException>(() => library.Rename(entry, "Fixed"));
    }

    [Fact]
    public void Rename_changes_the_name_inside_and_the_file_name()
    {
        library.Save(Make("Old name"), "Group");
        library.Rename(library.Entries.Single(), "New name");

        var entry = library.Entries.Single();
        Assert.Equal("New name", entry.Layout!.Name);
        Assert.EndsWith(Path.Combine("Group", "New name.barkeep.json"), entry.Path);
        Assert.False(File.Exists(Path.Combine(root, "Group", "Old name.barkeep.json")));
    }

    [Fact]
    public void Rename_wont_replace_another_layout()
    {
        library.Save(Make("One"), "");
        library.Save(Make("Two"), "");
        var one = library.Entries.Single(e => e.DisplayName == "One");
        Assert.Throws<IOException>(() => library.Rename(one, "Two"));
        Assert.Equal(2, library.Entries.Count);
    }

    [Fact]
    public void Rename_can_just_change_capitals()
    {
        library.Save(Make("raid"), "");
        library.Rename(library.Entries.Single(), "Raid");
        Assert.Equal("Raid", library.Entries.Single().Layout!.Name);
    }

    [Fact]
    public void Duplicates_get_a_free_name()
    {
        library.Save(Make("Raid"), "");
        library.Duplicate(library.Entries.Single());
        library.Duplicate(library.Entries.Single(e => e.DisplayName == "Raid"));

        Assert.Equal(["Raid", "Raid (copy)", "Raid (copy) 2"], library.Entries.Select(e => e.DisplayName));
    }

    [Fact]
    public void Delete_goes_through_the_recycle_step()
    {
        library.Save(Make("Raid"), "");
        var entry = library.Entries.Single();
        library.Delete(entry);
        Assert.Equal([entry.Path], recycled);
        Assert.Empty(library.Entries);
    }

    [Theory]
    [InlineData("Black Mage: raid / savage?", "Black Mage_ raid _ savage_")]
    [InlineData("CON", "_CON")]
    [InlineData("con.txt", "_con.txt")]
    [InlineData("   ", "Untitled")]
    [InlineData("...", "Untitled")]
    [InlineData("trailing dots...", "trailing dots")]
    [InlineData("..\\..\\escape", ".._.._escape")]
    public void Names_become_safe_file_names(string name, string expected)
    {
        Assert.Equal(expected, LayoutLibrary.SafeFileName(name));
    }

    [Fact]
    public void Odd_names_and_groups_stay_inside_the_library()
    {
        var path = library.PathFor("..\\..\\escape", "..\\..\\out");
        Assert.StartsWith(Path.GetFullPath(root), Path.GetFullPath(path));
    }

    [Fact]
    public void MoveAll_moves_layouts_and_never_overwrites()
    {
        var other = root + "-new";
        try
        {
            library.Save(Make("Raid"), "");
            library.Save(Make("Savage"), "Group");
            library.Save(Make("Clash"), "");
            Directory.CreateDirectory(other);
            File.WriteAllText(Path.Combine(other, "Clash.barkeep.json"), "keep me");

            var (moved, left) = LayoutLibrary.MoveAll(root, other);

            Assert.Equal(2, moved);
            Assert.Equal(1, left);
            Assert.True(File.Exists(Path.Combine(other, "Raid.barkeep.json")));
            Assert.True(File.Exists(Path.Combine(other, "Group", "Savage.barkeep.json")));
            Assert.Equal("keep me", File.ReadAllText(Path.Combine(other, "Clash.barkeep.json")));
            Assert.True(File.Exists(Path.Combine(root, "Clash.barkeep.json")));
        }
        finally
        {
            if (Directory.Exists(other))
                Directory.Delete(other, recursive: true);
        }
    }
}
