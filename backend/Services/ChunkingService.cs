using System.Text;
using System.Text.RegularExpressions;
using DatacenterRag.Api.Configuration;
using Microsoft.Extensions.Options;

namespace DatacenterRag.Api.Services;

/// <summary>
/// Metni RAG için uygun chunk'lara böler. Paragraf ve başlık bütünlüğünü korumaya çalışır.
/// </summary>
public class ChunkingService
{
    private readonly RagOptions _options;

    public ChunkingService(IOptions<RagOptions> options) => _options = options.Value;

    public List<string> ChunkText(string text)
    {
        var chunkSize = Math.Max(100, _options.ChunkSize);
        var overlap = Math.Clamp(_options.ChunkOverlap, 0, chunkSize / 2);

        text = Normalize(text);
        if (string.IsNullOrWhiteSpace(text))
            return [];

        // Önce paragraflara ayır
        var paragraphs = Regex.Split(text, @"\n\s*\n")
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .ToList();

        var chunks = new List<string>();
        var current = new StringBuilder();

        foreach (var paragraph in paragraphs)
        {
            // Tek paragraf çok uzunsa cümle bazlı böl
            if (paragraph.Length > chunkSize)
            {
                if (current.Length > 0)
                {
                    chunks.Add(current.ToString().Trim());
                    current.Clear();
                }

                chunks.AddRange(SplitLongParagraph(paragraph, chunkSize, overlap));
                continue;
            }

            if (current.Length + paragraph.Length + 2 > chunkSize && current.Length > 0)
            {
                chunks.Add(current.ToString().Trim());

                // Overlap: önceki chunk'ın son kısmını al
                var prev = chunks[^1];
                var overlapText = prev.Length > overlap ? prev[^overlap..] : prev;
                current.Clear();
                current.Append(overlapText).Append("\n\n");
            }

            if (current.Length > 0)
                current.Append("\n\n");
            current.Append(paragraph);
        }

        if (current.Length > 0)
            chunks.Add(current.ToString().Trim());

        return chunks.Where(c => c.Length > 20).ToList();
    }

    private static IEnumerable<string> SplitLongParagraph(string text, int chunkSize, int overlap)
    {
        var sentences = Regex.Split(text, @"(?<=[\.!\?])\s+")
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList();

        if (sentences.Count == 0)
        {
            for (var i = 0; i < text.Length; i += Math.Max(1, chunkSize - overlap))
            {
                var len = Math.Min(chunkSize, text.Length - i);
                yield return text.Substring(i, len);
            }

            yield break;
        }

        var current = new StringBuilder();
        foreach (var sentence in sentences)
        {
            if (current.Length + sentence.Length + 1 > chunkSize && current.Length > 0)
            {
                yield return current.ToString().Trim();
                var prev = current.ToString();
                current.Clear();
                if (overlap > 0 && prev.Length > overlap)
                    current.Append(prev[^overlap..]).Append(' ');
            }

            if (current.Length > 0)
                current.Append(' ');
            current.Append(sentence);
        }

        if (current.Length > 0)
            yield return current.ToString().Trim();
    }

    private static string Normalize(string text)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        text = Regex.Replace(text, @"[ \t]+", " ");
        text = Regex.Replace(text, @"\n{3,}", "\n\n");
        return text.Trim();
    }
}
