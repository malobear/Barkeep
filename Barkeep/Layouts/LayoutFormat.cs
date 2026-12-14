// Barkeep: Barkeep's own format: turns a Layout into a library file or a share code, and back.
// Checks sizes and contents on the way in, so a broken or huge code can't cause trouble.
// Plain C#, tested in Barkeep.Tests/LayoutFormatTests.cs.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Barkeep.Layouts;

/// <summary>
/// Barkeep's own layout format. The same JSON is used two ways:
/// <list type="bullet">
/// <item>Library files (<c>*.barkeep.json</c>): readable, indented JSON.</item>
/// <item>Share codes: the JSON zipped and turned into text, starting with <see cref="SharePrefix"/>.</item>
/// </list>
/// </summary>
public static class LayoutFormat
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".barkeep.json";
    public const string SharePrefix = "BARKEEP1:";

    public const int MaxNameLength = 100;
    public const int MaxNoteLength = 2000;
    public const int MaxAuthorLength = 60;
    public const int MaxSourceLength = 300;

    private const int MaxCodeLength = 50_000;
    private const int MaxJsonBytes = 256 * 1024;

    private static readonly JsonSerializerOptions FileOptions = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions CodeOptions = new() { WriteIndented = false };

    // --- Files -------------------------------------------------------------------------------

    public static string ToFileJson(Layout layout) => JsonSerializer.Serialize(ToDto(layout), FileOptions);

    public static Layout FromFileJson(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxJsonBytes)
            throw new LayoutFormatException("That file is far too big to be a Barkeep layout.");
        return FromJson(json);
    }

    // --- Share codes -------------------------------------------------------------------------

    public static string ToShareCode(Layout layout)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(ToDto(layout), CodeOptions);
        using var output = new MemoryStream();
        using (var zip = new DeflateStream(output, CompressionLevel.SmallestSize))
            zip.Write(json);
        return SharePrefix + Convert.ToBase64String(output.ToArray());
    }

    public static bool LooksLikeShareCode(string text) =>
        text.TrimStart().StartsWith(SharePrefix, StringComparison.OrdinalIgnoreCase);

    public static Layout FromShareCode(string code)
    {
        code = code.Trim();
        if (!LooksLikeShareCode(code))
            throw new LayoutFormatException($"That isn't a Barkeep share code (they start with {SharePrefix}).");
        if (code.Length > MaxCodeLength)
            throw new LayoutFormatException("That share code is far too long.");

        byte[] packed;
        try
        {
            // Codes pasted from chat can pick up spaces or line breaks; base64 never has them.
            var body = new string(code[SharePrefix.Length..].Where(c => !char.IsWhiteSpace(c)).ToArray());
            packed = Convert.FromBase64String(body);
        }
        catch (FormatException e)
        {
            throw new LayoutFormatException("That share code is damaged. Try copying it again.", e);
        }

        string json;
        try
        {
            using var input = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var unpacked = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = input.Read(buffer)) > 0)
            {
                // Stop early so a hostile code can't unpack into something huge.
                if (unpacked.Length + read > MaxJsonBytes)
                    throw new LayoutFormatException("That share code unpacks to something far too big.");
                unpacked.Write(buffer, 0, read);
            }
            json = Encoding.UTF8.GetString(unpacked.ToArray());
        }
        catch (InvalidDataException e)
        {
            throw new LayoutFormatException("That share code is damaged. Try copying it again.", e);
        }

        return FromJson(json);
    }

    // --- JSON shape --------------------------------------------------------------------------

    private static Layout FromJson(string json)
    {
        LayoutDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<LayoutDto>(json);
        }
        catch (JsonException e)
        {
            throw new LayoutFormatException("That layout isn't valid JSON.", e);
        }

        if (dto == null)
            throw new LayoutFormatException("That layout is empty.");
        if (dto.Version > CurrentVersion)
            throw new LayoutFormatException("That layout was made by a newer Barkeep. Update the plugin to load it.");
        if (dto.Version < 1)
            throw new LayoutFormatException("That layout has no version number, so it isn't a Barkeep layout.");

        var kind = dto.Kind?.ToLowerInvariant() switch
        {
            "hotbar" => BarKind.Hotbar,
            "cross" => BarKind.Cross,
            _ => throw new LayoutFormatException($"Unknown bar kind \"{dto.Kind}\"."),
        };

        var layout = new Layout
        {
            Name = Clip(dto.Name, MaxNameLength),
            Note = Clip(dto.Note, MaxNoteLength),
            Author = Clip(dto.Author, MaxAuthorLength),
            Source = CleanSource(dto.Source),
            Job = (dto.Job ?? "").Trim().ToUpperInvariant(),
            Kind = kind,
            Saved = dto.Saved ?? default,
            Controller = kind == BarKind.Cross && dto.Controller is { } c
                ? new ControllerSets(c.Main, c.WCross, c.ExpandedHold,
                    ControllerSets.Mask(c.InCombat ?? []), ControllerSets.Mask(c.OutOfCombat ?? []))
                : null,
        };

        foreach (var bar in dto.Bars ?? [])
        {
            var slots = (bar.Slots ?? []).Select(pair =>
            {
                if (pair is not { Length: 2 } || pair[0] > byte.MaxValue || pair[0] < 0 || pair[1] < 0 || pair[1] > uint.MaxValue)
                    throw new LayoutFormatException($"Bar {bar.Number} has a slot Barkeep can't read.");
                return pair[0] == 0 ? Slot.Empty : new Slot((SlotType)pair[0], (uint)pair[1]);
            }).ToArray();
            layout.Bars.Add(new Bar { Number = bar.Number, Slots = slots });
        }

        layout.Validate();
        return layout;
    }

    private static LayoutDto ToDto(Layout layout)
    {
        layout.Validate();
        return new LayoutDto
        {
            Version = CurrentVersion,
            Name = Clip(layout.Name, MaxNameLength),
            Note = Clip(layout.Note, MaxNoteLength),
            Author = NullIfEmpty(Clip(layout.Author, MaxAuthorLength)),
            Source = NullIfEmpty(CleanSource(layout.Source)),
            Job = layout.Job,
            Kind = layout.Kind == BarKind.Cross ? "cross" : "hotbar",
            Saved = layout.Saved == default ? null : layout.Saved,
            Controller = layout.Controller is { } c
                ? new ControllerDto
                {
                    Main = c.Main,
                    WCross = c.WCross,
                    ExpandedHold = c.ExpandedHold,
                    InCombat = c.InCombat == 0 ? null : ControllerSets.Sets(c.InCombat),
                    OutOfCombat = c.OutOfCombat == 0 ? null : ControllerSets.Sets(c.OutOfCombat),
                }
                : null,
            Bars = layout.Bars
                .OrderBy(b => b.Number)
                .Select(b => new BarDto
                {
                    Number = b.Number,
                    Slots = b.Slots.Select(s => new long[] { (byte)s.Type, s.Id }).ToList(),
                })
                .ToList(),
        };
    }

    private static string? NullIfEmpty(string text) => text.Length == 0 ? null : text;

    /// <summary>A source is only kept if it's a plain web link; anything else is dropped.</summary>
    private static string CleanSource(string? source)
    {
        source = (source ?? "").Trim();
        return source.Length <= MaxSourceLength
               && Uri.TryCreate(source, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? source
            : "";
    }

    private static string Clip(string? text, int max)
    {
        text = (text ?? "").Trim();
        return text.Length <= max ? text : text[..max];
    }

    // Short, stable property names: these are what end up in files and share codes.
    private sealed class LayoutDto
    {
        [JsonPropertyName("v")] public int Version { get; set; }
        [JsonPropertyName("name")] public string? Name { get; set; }
        [JsonPropertyName("note")] public string? Note { get; set; }

        [JsonPropertyName("author")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Author { get; set; }

        [JsonPropertyName("source")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Source { get; set; }
        [JsonPropertyName("job")] public string? Job { get; set; }
        [JsonPropertyName("kind")] public string? Kind { get; set; }

        [JsonPropertyName("saved")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public DateTime? Saved { get; set; }

        [JsonPropertyName("controller")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ControllerDto? Controller { get; set; }

        [JsonPropertyName("bars")] public List<BarDto>? Bars { get; set; }
    }

    /// <summary>Added after version 1 came out. Optional, so older files still load.</summary>
    private sealed class ControllerDto
    {
        [JsonPropertyName("main")] public int Main { get; set; } = 1;
        [JsonPropertyName("wCross")] public int WCross { get; set; }
        [JsonPropertyName("expandedHold")] public int ExpandedHold { get; set; }

        /// <summary>Sets the game switches between with your weapon drawn, like [1, 2, 3].</summary>
        [JsonPropertyName("inCombat")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<int>? InCombat { get; set; }

        /// <summary>Sets the game switches between with your weapon sheathed.</summary>
        [JsonPropertyName("outOfCombat")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<int>? OutOfCombat { get; set; }
    }

    private sealed class BarDto
    {
        [JsonPropertyName("bar")] public int Number { get; set; }

        /// <summary>Each slot is [type, id], with the type numbers from <see cref="SlotType"/>.</summary>
        [JsonPropertyName("slots")] public List<long[]>? Slots { get; set; }
    }
}
