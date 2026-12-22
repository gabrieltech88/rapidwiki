using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Renderers.Html.Inlines;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using RapidWiki.Application.Interfaces;

namespace RapidWiki.Infrastructure.Services.ProcedurePdf;

internal sealed partial class ProcedurePdfContent(IImageStorageService storage, IImagemProcedimento imagens, Uri baseUri, CancellationToken cancellationToken)
{
    private const int MaxImageBytes = 5 * 1024 * 1024;
    private const int MaxTotalImageBytes = 25 * 1024 * 1024;
    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseTaskLists()
        .UseAutoLinks()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .DisableHtml()
        .Build();

    private readonly Dictionary<string, byte[]?> _images = new(StringComparer.Ordinal);

    internal byte[]? GetImageBytes(string key) => _images.GetValueOrDefault(key);

    private int _imageBytes;

    public async Task<string> RenderAsync(string content)
    {
        if (TryParseTiptap(content) is { } document)
        {
            using (document)
            {
                var output = new StringBuilder();
                await RenderNodeAsync(document.RootElement, output);
                return output.ToString();
            }
        }

        var markdown = Markdown.Parse(content, MarkdownPipeline);
        foreach (var image in markdown.Descendants<LinkInline>().Where(link => link.IsImage))
            await LoadImageAsync(GetMarkdownUrl(image));

        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        var renderer = new HtmlRenderer(writer);
        MarkdownPipeline.Setup(renderer);
        renderer.ObjectRenderers.Replace<LinkInlineRenderer>(new MarkdownLinkRenderer(this));
        renderer.ObjectRenderers.Replace<AutolinkInlineRenderer>(new MarkdownAutolinkRenderer(this));
        renderer.Render(markdown);
        return writer.ToString();
    }

    private static JsonDocument? TryParseTiptap(string content)
    {
        if (!content.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal))
            return null;

        try
        {
            var document = JsonDocument.Parse(content, new JsonDocumentOptions { MaxDepth = 128 });
            if (GetString(document.RootElement, "type") == "doc")
                return document;

            document.Dispose();
        }
        catch (JsonException)
        {
            // Legacy Markdown may start with a brace.
        }
        return null;
    }

    private async Task RenderNodeAsync(JsonElement node, StringBuilder output)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var attrs = GetProperty(node, "attrs");
        var type = GetString(node, "type");
        switch (type)
        {
            case "doc":
                await RenderChildrenAsync(node, output);
                return;
            case "text":
                AppendText(node, output);
                return;
            case "hardBreak":
                output.Append("<br>");
                return;
            case "horizontalRule":
                output.Append("<hr>");
                return;
            case "imageUpload":
                return;
            case "image":
                var source = await LoadImageAsync(GetString(attrs, "src"));
                AppendImage(output, source, GetString(attrs, "alt"), attrs);
                return;
            case "table":
                await RenderTableAsync(node, output);
                return;
            case "codeBlock":
                output.Append("<pre><code>");
                await RenderChildrenAsync(node, output);
                output.Append("</code></pre>");
                return;
        }

        var tag = type switch
        {
            "paragraph" => "p",
            "heading" => $"h{ReadInteger(attrs, "level", 1, 6) ?? 2}",
            "blockquote" => "blockquote",
            "bulletList" or "taskList" => "ul",
            "orderedList" => "ol",
            "listItem" or "taskItem" => "li",
            "tableRow" => "tr",
            "tableHeader" => "th",
            "tableCell" => "td",
            _ => null,
        };

        if (tag is null)
        {
            await RenderChildrenAsync(node, output);
            return;
        }

        output.Append('<').Append(tag);
        if (IsAlignment(GetString(attrs, "textAlign")) is { } alignment)
            output.Append(" style=\"text-align:").Append(alignment).Append('"');
        if (tag == "ol")
            AppendIntegerAttribute(output, "start", ReadInteger(attrs, "start", 1, int.MaxValue));
        if (tag is "th" or "td")
        {
            AppendIntegerAttribute(output, "colspan", ReadInteger(attrs, "colspan", 2, 1000));
            AppendIntegerAttribute(output, "rowspan", ReadInteger(attrs, "rowspan", 2, 65534));
        }
        if (type == "taskList")
            output.Append(" class=\"tasks\"");
        if (type == "taskItem")
            output.Append(" class=\"task\"");

        output.Append('>');
        if (type == "taskItem")
        {
            output.Append("<span class=\"task-box\" aria-hidden=\"true\">")
                .Append(GetProperty(attrs, "checked").ValueKind == JsonValueKind.True ? "&#x2611;" : "&#x2610;")
                .Append("</span>");
        }

        await RenderChildrenAsync(node, output);
        output.Append("</").Append(tag).Append('>');
    }

    private async Task RenderChildrenAsync(JsonElement node, StringBuilder output)
    {
        foreach (var child in Children(node))
            await RenderNodeAsync(child, output);
    }

    private async Task RenderTableAsync(JsonElement table, StringBuilder output)
    {
        output.Append("<table>");
        // A spanning header stays in the body if it crosses the header group boundary.
        var rows = Children(table).ToArray();
        var headerRows = rows.TakeWhile(row =>
            Children(row).All(cell => GetString(cell, "type") == "tableHeader")).Count();
        for (var i = 0; i < headerRows; i++)
        {
            if (Children(rows[i]).Any(cell =>
                i + (ReadInteger(GetProperty(cell, "attrs"), "rowspan", 2, 65534) ?? 1) > headerRows))
            {
                headerRows = 0;
                break;
            }
        }

        if (headerRows > 0)
        {
            output.Append("<thead>");
            foreach (var row in rows.Take(headerRows))
                await RenderNodeAsync(row, output);
            output.Append("</thead>");
        }
        output.Append("<tbody>");
        foreach (var row in rows.Skip(headerRows))
            await RenderNodeAsync(row, output);
        output.Append("</tbody></table>");
    }

    private void AppendText(JsonElement node, StringBuilder output)
    {
        var endTags = new Stack<string>();
        var marks = GetProperty(node, "marks");
        if (marks.ValueKind == JsonValueKind.Array)
        {
            foreach (var mark in marks.EnumerateArray())
            {
                var attrs = GetProperty(mark, "attrs");
                var type = GetString(mark, "type");
                var tag = type switch
                {
                    "bold" => "strong",
                    "italic" => "em",
                    "underline" => "u",
                    "strike" => "s",
                    "code" => "code",
                    "subscript" => "sub",
                    "superscript" => "sup",
                    "highlight" => "mark",
                    "textStyle" => "span",
                    "link" => "a",
                    _ => null,
                };
                var url = type == "link" ? SafeLink(GetString(attrs, "href")) : null;
                if (tag is null || (type == "link" && url is null))
                    continue;

                output.Append('<').Append(tag);
                if (url is not null)
                    output.Append(" href=\"").Append(Encode(url)).Append('"');
                if (type is "highlight" or "textStyle")
                {
                    var color = SafeColor(GetString(attrs, "color"));
                    var background = SafeColor(GetString(attrs, "backgroundColor"));
                    output.Append(" style=\"");
                    if (type == "highlight" && color is not null)
                        output.Append("background-color:").Append(color).Append(';');
                    if (type == "textStyle" && color is not null)
                        output.Append("color:").Append(color).Append(';');
                    if (background is not null)
                        output.Append("background-color:").Append(background).Append(';');
                    output.Append('"');
                }
                output.Append('>');
                endTags.Push(tag);
            }
        }

        output.Append(Encode(GetString(node, "text")));
        while (endTags.TryPop(out var tag))
            output.Append("</").Append(tag).Append('>');
    }

    private static void AppendImage(StringBuilder output, string? source, string? alt, JsonElement attrs = default)
    {
        if (source is null)
        {
            output.Append("<span class=\"missing-image\">[Imagem indisponível")
                .Append(string.IsNullOrWhiteSpace(alt) ? "" : $": {Encode(alt)}")
                .Append("]</span>");
            return;
        }

        output.Append("<img src=\"").Append(source).Append("\" alt=\"").Append(string.IsNullOrWhiteSpace(alt) ? "Imagem indisponível" : Encode(alt)).Append('"');
        if (IsAlignment(GetString(attrs, "align")) is { } alignment)
            output.Append(" data-align=\"").Append(alignment).Append('"');
        AppendIntegerAttribute(output, "width", ReadInteger(attrs, "width", 1, 32767));
        AppendIntegerAttribute(output, "height", ReadInteger(attrs, "height", 1, 32767));
        output.Append('>');
    }

    private async Task<string?> LoadImageAsync(string? source)
    {
        var name = GetImageName(source);
        if (name is null)
            return null;
        if (_images.TryGetValue(name, out var cached))
            return cached is null ? null : name;

        byte[]? resource = null;
        try
        {
            if (_imageBytes < MaxTotalImageBytes &&
                await imagens.PodeLerAsync(name, cancellationToken) &&
                await storage.OpenReadAsync(name, cancellationToken) is { } image)
            {
                await using var stream = image.Stream;
                if (stream.Length is > 0 and <= MaxImageBytes &&
                    stream.Length <= MaxTotalImageBytes - _imageBytes)
                {
                    var bytes = new byte[stream.Length];
                    await stream.ReadExactlyAsync(bytes, cancellationToken);
                    if (HasImageSignature(bytes, image.ContentType))
                    {
                        _imageBytes += bytes.Length;
                        resource = bytes;
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An image can disappear or become unreadable between lookup and rendering.
        }

        _images[name] = resource;
        return resource is null ? null : name;
    }

    private static bool HasImageSignature(ReadOnlySpan<byte> bytes, string mediaType) => mediaType switch
    {
        "image/png" => bytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
        "image/jpeg" => bytes.StartsWith(new byte[] { 255, 216, 255 }),
        "image/gif" => bytes.StartsWith("GIF87a"u8) || bytes.StartsWith("GIF89a"u8),
        "image/webp" => bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..].StartsWith("WEBP"u8),
        _ => false,
    };

    private static string? GetImageName(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return null;

        if (Uri.TryCreate(source, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            source = uri.AbsolutePath;

        var match = InternalImage().Match(source);
        return match.Success ? match.Groups["name"].Value : null;
    }

    private string? SafeLink(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(baseUri, value, out var uri))
            return null;

        return uri.Scheme is "http" or "https" or "mailto" ? uri.AbsoluteUri : null;
    }

    private static string? SafeColor(string? value) =>
        value is not null && CssColor().IsMatch(value) ? value : null;

    private static string? IsAlignment(string? value) =>
        value is "left" or "right" or "center" or "justify" ? value : null;

    private static string GetMarkdownUrl(LinkInline link) => link.GetDynamicUrl?.Invoke() ?? link.Url ?? "";

    internal static string Encode(string? value) => WebUtility.HtmlEncode(value ?? "");

    private static IEnumerable<JsonElement> Children(JsonElement node)
    {
        var content = GetProperty(node, "content");
        return content.ValueKind == JsonValueKind.Array ? content.EnumerateArray() : [];
    }

    private static JsonElement GetProperty(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value : default;

    private static string? GetString(JsonElement element, string name)
    {
        var value = GetProperty(element, name);
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static int? ReadInteger(JsonElement element, string name, int min, int max)
    {
        var value = GetProperty(element, name);
        var number = 0;
        var valid = value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetInt32(out number),
            JsonValueKind.String => int.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out number),
            _ => false,
        };
        return valid && number >= min && number <= max ? number : null;
    }

    private static void AppendIntegerAttribute(StringBuilder output, string name, int? number)
    {
        if (number is { } value)
            output.Append(' ').Append(name).Append("=\"").Append(value.ToString(CultureInfo.InvariantCulture)).Append('"');
    }

    [GeneratedRegex(@"\A(?:(?:/?app/v1/)?/?arquivo/image/)?(?<name>[0-9a-f]{32}\.(?:jpe?g|png|gif|webp))\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InternalImage();

    [GeneratedRegex(@"\A(?:\#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})|[a-z]{1,24}|rgba?\([0-9.,% /]{3,48}\)|hsla?\([0-9.,% /-]{3,48}\)|var\(--tt-(?:color-highlight-[a-z]+|bg-color)\))\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CssColor();

    private sealed class MarkdownLinkRenderer(ProcedurePdfContent content) : HtmlObjectRenderer<LinkInline>
    {
        protected override void Write(HtmlRenderer renderer, LinkInline link)
        {
            if (!renderer.EnableHtmlForInline)
            {
                renderer.WriteChildren(link);
                return;
            }

            var url = GetMarkdownUrl(link);
            if (link.IsImage)
            {
                var name = GetImageName(url);
                var source = name is not null && content._images.GetValueOrDefault(name) is not null
                    ? name
                    : null;
                if (source is not null)
                    renderer.Write("<img src=\"").Write(source).Write("\" alt=\"");
                else
                    renderer.Write("<span class=\"missing-image\">[Imagem indisponível: ");

                var enabled = renderer.EnableHtmlForInline;
                renderer.EnableHtmlForInline = false;
                renderer.WriteChildren(link);
                renderer.EnableHtmlForInline = enabled;
                renderer.Write(source is null ? "]</span>" : "\">");
                return;
            }

            var safeUrl = content.SafeLink(url);
            if (safeUrl is not null)
                renderer.Write("<a href=\"").WriteEscape(safeUrl).Write("\">");
            renderer.WriteChildren(link);
            if (safeUrl is not null)
                renderer.Write("</a>");
        }
    }

    private sealed class MarkdownAutolinkRenderer(ProcedurePdfContent content) : HtmlObjectRenderer<AutolinkInline>
    {
        protected override void Write(HtmlRenderer renderer, AutolinkInline link)
        {
            var safeUrl = renderer.EnableHtmlForInline ? content.SafeLink(link.IsEmail ? $"mailto:{link.Url}" : link.Url) : null;
            if (safeUrl is not null)
                renderer.Write("<a href=\"").WriteEscape(safeUrl).Write("\">");
            renderer.WriteEscape(link.Url);
            if (safeUrl is not null)
                renderer.Write("</a>");
        }
    }
}
