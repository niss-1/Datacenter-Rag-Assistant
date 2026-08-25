using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;

namespace DatacenterRag.Api.Services;

/// <summary>
/// PDF / DOCX / TXT dosyalarından düz metin çıkarır.
/// </summary>
public class DocumentTextExtractor
{
    public string Extract(string filePath, string fileType)
    {
        return fileType.ToLowerInvariant() switch
        {
            ".pdf" => ExtractPdf(filePath),
            ".docx" => ExtractDocx(filePath),
            ".txt" => File.ReadAllText(filePath, Encoding.UTF8),
            _ => throw new NotSupportedException($"Desteklenmeyen dosya türü: {fileType}")
        };
    }

    private static string ExtractPdf(string path)
    {
        var sb = new StringBuilder();
        using var document = PdfDocument.Open(path);
        foreach (var page in document.GetPages())
        {
            sb.AppendLine(page.Text);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string ExtractDocx(string path)
    {
        var sb = new StringBuilder();
        using var doc = WordprocessingDocument.Open(path, false);
        var body = doc.MainDocumentPart?.Document?.Body;
        if (body is null)
            return string.Empty;

        foreach (var paragraph in body.Elements<Paragraph>())
        {
            var text = paragraph.InnerText;
            if (!string.IsNullOrWhiteSpace(text))
            {
                sb.AppendLine(text);
                sb.AppendLine();
            }
        }

        return sb.ToString();
    }
}
