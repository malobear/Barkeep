// Barkeep: Reads and writes xivbars.com's formats: their links and their list of slot codes.
// Doesn't go online itself (that's Online/XivBarsClient.cs). Format notes: docs/xivbars-format.md.
// Plain C#, tested in Barkeep.Tests/XivBarsCodecTests.cs.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Barkeep.Layouts;

/// <summary>A slot that couldn't be carried over, and why. Bar and slot count from 1.</summary>
public sealed record SkippedSlot(int Bar, int Slot, string Code, string Reason);

/// <summary>A layout as xivbars describes it, before it's turned into Barkeep's own model.</summary>
public sealed record XivBarsLayout(string Job, BarKind Kind, bool IsPvp, string EncodedSlots, string Title = "",
    ControllerSets? Controller = null, string Description = "", string Author = "", string Source = "");

/// <summary>
/// What a pasted xivbars link points at: a saved layout that still has to be fetched
/// (<see cref="LayoutId"/>), or a "new" link that carries the whole layout (<see cref="Inline"/>).
/// </summary>
public sealed record XivBarsLink(string Job, int? LayoutId, XivBarsLayout? Inline);

/// <summary>
/// Reads and writes xivbars.com layouts. See docs/xivbars-format.md for the format.
/// </summary>
public static class XivBarsCodec
{
    public const string BaseUrl = "https://www.xivbars.com";

    /// <summary>The site's JSON endpoint for reading a saved layout (POST {"method":"read","layoutId":N}).</summary>
    public const string ReadApiUrl = BaseUrl + "/api/layout";

    private const int MaxInputLength = 20_000;
    private static readonly string[] Languages = ["en", "ja", "de", "fr"];
    private static readonly Regex JobPattern = new("^[A-Z]{3}$");
    private static readonly Regex CodePattern = new("^([a-z]?)([0-9]{1,9})$");

    // --- Links -------------------------------------------------------------------------------

    /// <summary>
    /// Reads a pasted xivbars link. Accepts links with or without "https://", with or without
    /// "www.", and with a language in front ("/en/job/...").
    /// </summary>
    public static XivBarsLink ParseLink(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            throw new LayoutFormatException("Paste a xivbars link first.");
        if (text.Length > MaxInputLength)
            throw new LayoutFormatException("That link is far too long to be a xivbars layout.");
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "https://" + text;

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new LayoutFormatException("That isn't a web link.");

        var host = uri.Host.ToLowerInvariant();
        if (host != "xivbars.com" && host != "www.xivbars.com")
            throw new LayoutFormatException("That isn't a xivbars.com link.");

        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count > 0 && Languages.Contains(parts[0].ToLowerInvariant()))
            parts.RemoveAt(0);

        if (parts.Count != 3 || !parts[0].Equals("job", StringComparison.OrdinalIgnoreCase))
            throw new LayoutFormatException("That xivbars link doesn't point at a layout. Open the layout and copy its link.");

        var job = parts[1].ToUpperInvariant();
        if (!JobPattern.IsMatch(job))
            throw new LayoutFormatException($"\"{parts[1]}\" isn't a job xivbars knows.");

        if (int.TryParse(parts[2], out var id) && id > 0)
            return new XivBarsLink(job, id, null);

        if (!parts[2].Equals("new", StringComparison.OrdinalIgnoreCase))
            throw new LayoutFormatException("That xivbars link doesn't point at a layout. Open the layout and copy its link.");

        var query = ParseQuery(uri.Query);
        var encoded = query.GetValueOrDefault("s1") ?? query.GetValueOrDefault("s") ?? query.GetValueOrDefault("encodedSlots");
        if (string.IsNullOrEmpty(encoded))
            throw new LayoutFormatException("That xivbars link has no actions in it. Save the layout on xivbars and paste that link instead.");

        // Same defaults as the site: no "l" means cross hotbar, and only "1" means PvP.
        var kind = query.GetValueOrDefault("l") == "1" ? BarKind.Hotbar : BarKind.Cross;
        var pvp = query.GetValueOrDefault("isPvp") == "1";
        var controller = kind == BarKind.Cross
            ? ReadController(key => int.TryParse(query.GetValueOrDefault(key), out var n) ? n : null)
            : null;
        return new XivBarsLink(job, null, new XivBarsLayout(job, kind, pvp, encoded, "", controller));
    }

    /// <summary>The body to POST to <see cref="ReadApiUrl"/> to fetch a saved layout.</summary>
    public static string BuildReadRequest(int layoutId) =>
        JsonSerializer.Serialize(new { method = "read", layoutId });

    /// <summary>Reads the site's reply to <see cref="BuildReadRequest"/>.</summary>
    public static XivBarsLayout ParseReadResponse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("encodedSlots", out var slots) || slots.ValueKind != JsonValueKind.String)
                throw new LayoutFormatException("xivbars didn't send a layout back. It may have been deleted or made private.");

            var job = root.TryGetProperty("jobId", out var j) && j.ValueKind == JsonValueKind.String ? j.GetString()! : "";
            if (!JobPattern.IsMatch(job))
                throw new LayoutFormatException($"xivbars sent an unknown job \"{job}\".");

            var kind = root.TryGetProperty("layout", out var l) && l.ValueKind == JsonValueKind.Number && l.GetInt32() == 1
                ? BarKind.Hotbar
                : BarKind.Cross;
            var pvp = root.TryGetProperty("isPvp", out var p) && p.ValueKind == JsonValueKind.True;
            var title = Text(root, "title");
            var description = Text(root, "description");
            var author = root.TryGetProperty("user", out var user) && user.ValueKind == JsonValueKind.Object ? Text(user, "name") : "";
            var source = root.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var n) && n > 0
                ? $"{BaseUrl}/job/{job}/{n}"
                : "";
            var controller = kind == BarKind.Cross
                ? ReadController(key => root.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null)
                : null;

            return new XivBarsLayout(job, kind, pvp, slots.GetString()!, title, controller, description, author, source);
        }
        catch (JsonException e)
        {
            throw new LayoutFormatException("xivbars sent something Barkeep couldn't read.", e);
        }
    }

    private static string Text(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    /// <summary>True for links to xivbars.com, the only links Barkeep offers to open from a layout's source.</summary>
    public static bool IsXivBarsLink(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.ToLowerInvariant() is "xivbars.com" or "www.xivbars.com";

    /// <summary>
    /// xivbars keeps the controller settings as "xhb" (main set), "wxhb" (W cross hotbar) and
    /// "exhb" (expanded hold), 0 meaning off. Missing or out-of-range values fall back to the
    /// site's defaults (main set 1, the others off).
    /// </summary>
    private static ControllerSets? ReadController(Func<string, int?> read)
    {
        var main = read("xhb");
        var w = read("wxhb");
        var ex = read("exhb");
        if (main == null && w == null && ex == null)
            return null;
        static bool InRange(int? n, int min) => n >= min && n <= Layout.CrossCount;
        return new ControllerSets(
            InRange(main, 1) ? main!.Value : 1,
            InRange(w, 0) ? w!.Value : 0,
            InRange(ex, 0) ? ex!.Value : 0);
    }

    // --- Slots -------------------------------------------------------------------------------

    /// <summary>
    /// Turns a xivbars layout into a Barkeep layout. Bars with nothing on them are left out,
    /// so applying the layout leaves those bars alone. Anything Barkeep can't place is listed in the result.
    /// </summary>
    public static Layout Decode(XivBarsLayout source, out List<SkippedSlot> skipped)
    {
        if (source.IsPvp)
            throw new LayoutFormatException("That's a PvP layout. Barkeep doesn't touch PvP hotbars.");
        if (source.EncodedSlots.Length > MaxInputLength)
            throw new LayoutFormatException("That layout is far too long.");

        var barCount = Layout.BarCount(source.Kind);
        var slotCount = Layout.SlotCount(source.Kind);
        var codes = source.EncodedSlots.Split(',');
        if (codes.Length > barCount * slotCount)
            throw new LayoutFormatException(
                $"That layout has {codes.Length} slots, but {(source.Kind == BarKind.Cross ? "cross hotbars" : "hotbars")} only have {barCount * slotCount}.");

        skipped = [];
        var layout = new Layout
        {
            Name = Clip(source.Title, LayoutFormat.MaxNameLength),
            Note = Clip(source.Description, LayoutFormat.MaxNoteLength),
            Author = Clip(source.Author, LayoutFormat.MaxAuthorLength),
            Source = source.Source,
            Job = source.Job,
            Kind = source.Kind,
            Controller = source.Kind == BarKind.Cross ? source.Controller : null,
        };

        for (var b = 0; b < barCount; b++)
        {
            var slots = new Slot[slotCount];
            for (var x = 0; x < slotCount; x++)
            {
                var index = b * slotCount + x;
                var code = index < codes.Length ? codes[index].Trim() : "0";
                // xivbars orders cross hotbar slots differently from the game; see CrossSlots.
                var s = source.Kind == BarKind.Cross ? CrossSlots.FromXivBars(x) : x;
                slots[s] = DecodeCode(code, out var reason);
                if (reason != null)
                    skipped.Add(new SkippedSlot(b + 1, s + 1, code, reason));
            }

            if (slots.Any(slot => !slot.IsEmpty))
                layout.Bars.Add(new Bar { Number = b + 1, Slots = slots });
        }

        layout.Validate();
        return layout;
    }

    /// <summary>One xivbars slot code to a slot. Sets <paramref name="skipReason"/> if it can't be placed.</summary>
    public static Slot DecodeCode(string code, out string? skipReason)
    {
        skipReason = null;
        var match = CodePattern.Match(code);
        if (!match.Success)
        {
            skipReason = "Not a slot code Barkeep knows.";
            return Slot.Empty;
        }

        var id = uint.Parse(match.Groups[2].Value);
        var prefix = match.Groups[1].Value;
        if (id == 0)
            return Slot.Empty;

        switch (prefix)
        {
            case "":
            case "r":
                return new Slot(SlotType.Action, id);
            case "g":
                return new Slot(SlotType.GeneralAction, id);
            case "c":
                return new Slot(SlotType.MainCommand, id);
            case "b":
                return new Slot(SlotType.BuddyAction, id);
            case "e":
                return new Slot(SlotType.PetAction, id);
            case "m":
                skipReason = "xivbars only marks that a macro goes here, not which one.";
                return Slot.Empty;
            case "o":
                skipReason = "Free Company actions can't be put on hotbars this way.";
                return Slot.Empty;
            default:
                skipReason = $"Unknown xivbars slot type \"{prefix}\".";
                return Slot.Empty;
        }
    }

    /// <summary>
    /// Builds a xivbars link that opens this layout on the site. xivbars only shows actions,
    /// so items, emotes, macros and the like become empty slots and are listed in <paramref name="notExported"/>.
    /// </summary>
    /// <param name="isRoleAction">Says whether an Action ID is a role action. xivbars needs those marked.</param>
    public static string BuildUrl(Layout layout, Func<uint, bool> isRoleAction, out List<SkippedSlot> notExported)
    {
        layout.Validate();
        var job = layout.Job.ToUpperInvariant();
        if (!JobPattern.IsMatch(job))
            throw new LayoutFormatException($"\"{layout.Job}\" isn't a job xivbars knows.");

        notExported = [];
        var barCount = Layout.BarCount(layout.Kind);
        var slotCount = Layout.SlotCount(layout.Kind);
        var codes = new List<string>(barCount * slotCount);

        for (var b = 1; b <= barCount; b++)
        {
            var bar = layout.Bars.FirstOrDefault(x => x.Number == b);
            for (var x = 0; x < slotCount; x++)
            {
                // Write in xivbars' order, which differs from the game's for cross hotbars.
                var s = layout.Kind == BarKind.Cross ? CrossSlots.FromXivBars(x) : x;
                var slot = bar?.Slots[s] ?? Slot.Empty;
                var code = EncodeSlot(slot, isRoleAction);
                if (code == null)
                {
                    notExported.Add(new SkippedSlot(b, s + 1, $"{slot.Type} {slot.Id}", $"xivbars has no {DescribeType(slot.Type)} slots."));
                    code = "0";
                }
                codes.Add(code);
            }
        }

        var sb = new StringBuilder(BaseUrl);
        sb.Append("/job/").Append(job).Append("/new?l=").Append(layout.Kind == BarKind.Hotbar ? '1' : '0');
        sb.Append("&s=").Append(string.Join(',', codes));
        if (layout.Kind == BarKind.Cross && layout.Controller is { } c)
            sb.Append("&xhb=").Append(c.Main).Append("&wxhb=").Append(c.WCross).Append("&exhb=").Append(c.ExpandedHold);
        return sb.ToString();
    }

    private static string? EncodeSlot(Slot slot, Func<uint, bool> isRoleAction) => slot.Type switch
    {
        SlotType.Empty => "0",
        SlotType.Action => isRoleAction(slot.Id) ? $"r{slot.Id}" : slot.Id.ToString(),
        SlotType.GeneralAction => $"g{slot.Id}",
        SlotType.MainCommand => $"c{slot.Id}",
        SlotType.BuddyAction => $"b{slot.Id}",
        SlotType.PetAction => $"e{slot.Id}",
        _ => null,
    };

    private static string DescribeType(SlotType type) => type switch
    {
        SlotType.Item => "item",
        SlotType.Emote => "emote",
        SlotType.Macro => "macro",
        SlotType.GearSet => "gear set",
        SlotType.Mount => "mount",
        SlotType.Companion => "minion",
        SlotType.CraftAction => "crafting action",
        _ => $"type {(byte)type}",
    };

    private static string Clip(string text, int max)
    {
        text = text.Trim();
        return text.Length <= max ? text : text[..max];
    }

    private static Dictionary<string, string> ParseQuery(string query)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            var key = Uri.UnescapeDataString(eq < 0 ? pair : pair[..eq]);
            var value = eq < 0 ? "" : Uri.UnescapeDataString(pair[(eq + 1)..].Replace('+', ' '));
            result.TryAdd(key, value);
        }
        return result;
    }
}
