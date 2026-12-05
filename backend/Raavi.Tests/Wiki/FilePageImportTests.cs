using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Raavi.Tests.Infrastructure;
using static Raavi.Tests.Wiki.WikiTestKit;

namespace Raavi.Tests.Wiki;

[Collection(SqlTestGroup.Name)]
public sealed class FilePageImportTests(SqlServerFixture fx)
{
  private readonly WikiTestKit _kit = new(fx);

  [Fact]
  public async Task Member_with_create_imports_docx_as_draft_body()
  {
    var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
    var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

    var bytes = BuildDocx("Policy brief", "Paragraph one.\nLine two.");
    using var content = new MultipartFormDataContent();
    var file = new ByteArrayContent(bytes);
    file.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
    content.Add(file, "file", "policy.docx");

    using var imported = await admin.SendAsync(HttpMethod.Post, $"api/v1/spaces/{key}/file-import", content, withXsrf: true);
    var body = await ReadAsync(imported);
    Assert.Equal("Policy brief", body.GetProperty("title").GetString());
    Assert.Equal("raavi.doc", body.GetProperty("body").GetProperty("schema").GetString());
    Assert.Contains("Paragraph one", body.GetProperty("body").GetRawText(), StringComparison.Ordinal);
  }

  [Fact]
  public async Task Pdf_import_extracts_text()
  {
    var (_, admin, _) = await _kit.Identity.TenantWithAdminAsync();
    var key = (await CreateSpaceAsync(admin)).GetProperty("key").GetString()!;

    var bytes = MinimalPdf("Hello PDF");
    using var content = new MultipartFormDataContent();
    var file = new ByteArrayContent(bytes);
    file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
    content.Add(file, "file", "note.pdf");

    using var imported = await admin.SendAsync(HttpMethod.Post, $"api/v1/spaces/{key}/file-import", content, withXsrf: true);
    var body = await ReadAsync(imported);
    Assert.Equal("note", body.GetProperty("title").GetString());
    Assert.Contains("Hello PDF", body.GetProperty("body").GetRawText(), StringComparison.Ordinal);
  }

  private static byte[] BuildDocx(string title, string paragraphText)
  {
    using var ms = new MemoryStream();
    using (var doc = WordprocessingDocument.Create(ms, DocumentFormat.OpenXml.WordprocessingDocumentType.Document))
    {
      doc.PackageProperties.Title = title;
      var main = doc.AddMainDocumentPart();
      var docBody = new Body();
      foreach (var line in paragraphText.Split('\n'))
      {
        docBody.Append(new Paragraph(new Run(new Text(line))));
      }

      main.Document = new Document(docBody);
    }

    return ms.ToArray();
  }

  /// <summary>Minimal valid PDF 1.1 with one text operator (no external deps).</summary>
  private static byte[] MinimalPdf(string text)
  {
    var escaped = text.Replace("(", "\\(", StringComparison.Ordinal).Replace(")", "\\)", StringComparison.Ordinal);
    var content = $"BT /F1 12 Tf 72 720 Td ({escaped}) Tj ET";
    var parts = new List<byte[]>();
    var sb = new StringBuilder();
    sb.AppendLine("%PDF-1.1");
    var offsets = new List<long> { 0 };
    void AddObj(int id, string body)
    {
      offsets.Add(sb.Length);
      sb.AppendLine(CultureInfo.InvariantCulture, $"{id} 0 obj");
      sb.AppendLine(body);
      sb.AppendLine("endobj");
    }

    AddObj(1, "<< /Type /Catalog /Pages 2 0 R >>");
    AddObj(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
    AddObj(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>");
    AddObj(4, string.Create(CultureInfo.InvariantCulture, $"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream"));
    AddObj(5, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>");
    var xref = sb.Length;
    sb.AppendLine("xref");
    sb.AppendLine(CultureInfo.InvariantCulture, $"0 {offsets.Count}");
    sb.AppendLine("0000000000 65535 f ");
    for (var i = 1; i < offsets.Count; i++)
    {
      sb.AppendLine(CultureInfo.InvariantCulture, $"{offsets[i]:D10} 00000 n ");
    }

    sb.AppendLine("trailer");
    sb.AppendLine(CultureInfo.InvariantCulture, $"<< /Size {offsets.Count} /Root 1 0 R >>");
    sb.AppendLine("startxref");
    sb.AppendLine(CultureInfo.InvariantCulture, $"{xref}");
    sb.AppendLine("%%EOF");
    return Encoding.ASCII.GetBytes(sb.ToString());
  }
}