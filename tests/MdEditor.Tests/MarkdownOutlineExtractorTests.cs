using VibeCode.MdEditor.Core.Services;
using Xunit;

namespace VibeCode.MdEditor.Tests;

public sealed class MarkdownOutlineExtractorTests
{
    private readonly MarkdownOutlineExtractor _extractor = new();

    [Fact]
    public void Extract_EmptyDocument_ReturnsEmpty()
    {
        Assert.Empty(_extractor.Extract(string.Empty));
        Assert.Empty(_extractor.Extract("   \n\n  "));
    }

    [Fact]
    public void Extract_HeadingsWithInlineFormatting_ReturnsPlainTextAndLineNumbers()
    {
        var markdown = """
            # 第一章 **重點**

            內文段落。

            ## `Code` 與 [連結](https://example.com)

            ### 第三層標題
            """.Replace("\r\n", "\n");

        var items = _extractor.Extract(markdown);

        Assert.Equal(3, items.Count);
        Assert.Equal((1, "第一章 重點", 1), (items[0].Level, items[0].Title, items[0].LineNumber));
        Assert.Equal((2, "Code 與 連結", 5), (items[1].Level, items[1].Title, items[1].LineNumber));
        Assert.Equal((3, "第三層標題", 7), (items[2].Level, items[2].Title, items[2].LineNumber));
    }

    [Fact]
    public void Extract_IgnoresHeadingsInsideFencedCodeBlocks()
    {
        var markdown = """
            # 真標題

            ```bash
            # 這只是註解，不是標題
            ## 也不是標題
            ```

            ## 第二個真標題
            """.Replace("\r\n", "\n");

        var items = _extractor.Extract(markdown);

        Assert.Equal(2, items.Count);
        Assert.Equal("真標題", items[0].Title);
        Assert.Equal(1, items[0].LineNumber);
        Assert.Equal("第二個真標題", items[1].Title);
        Assert.Equal(8, items[1].LineNumber);
    }
}
