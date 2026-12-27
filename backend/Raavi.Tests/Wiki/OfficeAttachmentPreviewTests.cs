using Raavi.Wiki.Editor;

namespace Raavi.Tests.Wiki;

public sealed class OfficeAttachmentPreviewTests
{
    [Fact]
    public void Docx_renders_paragraphs_as_html()
    {
        var bytes = OfficeTestFiles.Docx("Quarterly plan", "First line.\nSecond line.");
        var html = OfficeAttachmentPreview.RenderHtml(bytes, "plan.docx");
        Assert.True(html.IsSuccess);
        Assert.Contains("Quarterly plan", html.Value, StringComparison.Ordinal);
        Assert.Contains("First line", html.Value, StringComparison.Ordinal);
        Assert.Contains("<p>", html.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Xlsx_renders_table_cells()
    {
        var bytes = OfficeTestFiles.Xlsx(("A1", "Alpha"), ("B2", "Beta"));
        var html = OfficeAttachmentPreview.RenderHtml(bytes, "sheet.xlsx");
        Assert.True(html.IsSuccess);
        Assert.Contains("Alpha", html.Value, StringComparison.Ordinal);
        Assert.Contains("Beta", html.Value, StringComparison.Ordinal);
        Assert.Contains("<table>", html.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Xlsx_renders_all_sheets()
    {
        var bytes = OfficeTestFiles.XlsxSheets(
            ("Alpha", [("A1", "One")]),
            ("Beta", [("A1", "Two")]));
        var html = OfficeAttachmentPreview.RenderHtml(bytes, "book.xlsx");
        Assert.True(html.IsSuccess);
        Assert.Contains("Alpha", html.Value, StringComparison.Ordinal);
        Assert.Contains("Beta", html.Value, StringComparison.Ordinal);
        Assert.Contains("One", html.Value, StringComparison.Ordinal);
        Assert.Contains("Two", html.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Docx_embedded_png_renders_data_uri_image()
    {
        var bytes = OfficeTestFiles.DocxWithPng("Memo", "See below:", OfficeTestFiles.TinyPng);
        var html = OfficeAttachmentPreview.RenderHtml(bytes, "memo.docx");
        Assert.True(html.IsSuccess);
        Assert.Contains("See below:", html.Value, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,", html.Value, StringComparison.Ordinal);
        Assert.Contains("embed-img", html.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Xlsx_sheet_drawing_renders_embedded_image()
    {
        var bytes = OfficeTestFiles.XlsxWithSheetImage("Charts", ("A1", "Revenue"), OfficeTestFiles.TinyPng);
        var html = OfficeAttachmentPreview.RenderHtml(bytes, "charts.xlsx");
        Assert.True(html.IsSuccess);
        Assert.Contains("Revenue", html.Value, StringComparison.Ordinal);
        Assert.Contains("sheet-images", html.Value, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,", html.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Pptx_slide_renders_multiple_embedded_images_and_text()
    {
        var bytes = OfficeTestFiles.PptxWithSlidePictures(OfficeTestFiles.TinyPng, OfficeTestFiles.TinyPng, "Hello slide");
        var html = OfficeAttachmentPreview.RenderHtml(bytes, "deck.pptx");
        Assert.True(html.IsSuccess);
        Assert.Contains("Hello slide", html.Value, StringComparison.Ordinal);
        Assert.Contains("slide-images", html.Value, StringComparison.Ordinal);
        Assert.Equal(2, html.Value.Split("data:image/png;base64,", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void Legacy_doc_is_rejected()
    {
        var html = OfficeAttachmentPreview.RenderHtml("hello"u8.ToArray(), "old.doc");
        Assert.False(html.IsSuccess);
        Assert.Equal("office.preview_unsupported", html.Error!.Code);
    }
}