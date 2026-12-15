using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using VibeCode.MdEditor.Core.Models;

namespace VibeCode.MdEditor.Core.Services;

public interface IMarkdownOutlineExtractor
{
    IReadOnlyList<OutlineItem> Extract(string markdown);
}

public sealed class MarkdownOutlineExtractor : IMarkdownOutlineExtractor
{
    private readonly Lazy<MarkdownPipeline> _pipeline;

    public MarkdownOutlineExtractor()
    {
        _pipeline = new Lazy<MarkdownPipeline>(
            () => MarkdownPipelineFactory.Create(includeLineNumbers: false),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public IReadOnlyList<OutlineItem> Extract(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return [];
        }

        var document = Markdown.Parse(markdown, _pipeline.Value);
        var items = new List<OutlineItem>();

        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            var title = ExtractPlainText(heading.Inline).Trim();
            if (string.IsNullOrWhiteSpace(title))
            {
                continue;
            }

            items.Add(new OutlineItem(
                Math.Clamp(heading.Level, 1, 6),
                title,
                heading.Line + 1));
        }

        return items;
    }

    private static string ExtractPlainText(ContainerInline? container)
    {
        if (container is null)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        AppendInlineText(container, builder);
        return builder.ToString();
    }

    private static void AppendInlineText(ContainerInline container, StringBuilder builder)
    {
        foreach (var child in container)
        {
            switch (child)
            {
                case LiteralInline literal:
                    builder.Append(literal.Content.AsSpan());
                    break;
                case CodeInline code:
                    builder.Append(code.Content);
                    break;
                case LineBreakInline:
                    builder.Append(' ');
                    break;
                case ContainerInline nested:
                    AppendInlineText(nested, builder);
                    break;
            }
        }
    }
}
