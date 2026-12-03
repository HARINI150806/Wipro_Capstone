using System.Text.RegularExpressions;

namespace BloodBankConnect.McpServer.Services;

public record RagChunk(string SourceDocument, string SectionTitle, string Content);

public record RagCitation(string SourceDocument, string SectionTitle, double Score, string Snippet);

public record RagAnswerResult(string Query, string Answer, IReadOnlyList<RagCitation> Citations);

public interface IRagKnowledgeService
{
    Task<RagAnswerResult> QueryAsync(string query, int topK = 3);
}

/// <summary>
/// Grounded RAG service indexing the project's policy, manual, and FAQ markdown documents.
/// </summary>
public partial class RagKnowledgeService : IRagKnowledgeService
{
    private readonly List<RagChunk> _chunks = new();
    private readonly object _loadLock = new();
    private bool _loaded;
    private readonly string _knowledgeBaseDirectory;

    [GeneratedRegex(@"[^a-z0-9+\-]+", RegexOptions.IgnoreCase)]
    private static partial Regex TokenSplitRegex();

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "is", "are", "a", "an", "and", "or", "for", "to", "of", "in", "on", "with", "what", "how", "when", "who", "which", "can", "do", "does"
    };

    public RagKnowledgeService(IConfiguration configuration, IWebHostEnvironment? env = null)
    {
        var configuredPath = configuration["KnowledgeBase:Path"];
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            _knowledgeBaseDirectory = configuredPath;
        }
        else
        {
            var baseDir = env?.ContentRootPath ?? AppContext.BaseDirectory;
            var candidate1 = Path.Combine(baseDir, "knowledge-base");
            var candidate2 = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "docs", "knowledge-base"));
            _knowledgeBaseDirectory = Directory.Exists(candidate1) ? candidate1 : candidate2;
        }
    }

    public Task<RagAnswerResult> QueryAsync(string query, int topK = 3)
    {
        EnsureLoaded();

        if (string.IsNullOrWhiteSpace(query))
        {
            return Task.FromResult(new RagAnswerResult(
                string.Empty,
                "Please provide a question about donor eligibility, blood storage/FEFO policies, or FAQs.",
                Array.Empty<RagCitation>()));
        }

        var queryTokens = Tokenize(query);
        var scored = _chunks
            .Select(chunk => new
            {
                Chunk = chunk,
                Score = ScoreChunk(queryTokens, chunk)
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .ToList();

        if (scored.Count == 0)
        {
            return Task.FromResult(new RagAnswerResult(
                query,
                "No matching policy or manual section was found in the BloodBank Connect knowledge base.",
                Array.Empty<RagCitation>()));
        }

        var citations = scored
            .Select(x => new RagCitation(
                x.Chunk.SourceDocument,
                x.Chunk.SectionTitle,
                Math.Round(x.Score, 3),
                x.Chunk.Content.Length > 260 ? x.Chunk.Content[..260] + "..." : x.Chunk.Content))
            .ToList();

        var answerLines = scored.Select(x =>
            $"[{x.Chunk.SourceDocument} — {x.Chunk.SectionTitle}]\n{x.Chunk.Content}");

        return Task.FromResult(new RagAnswerResult(
            query,
            string.Join("\n\n", answerLines),
            citations));
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (_loadLock)
        {
            if (_loaded) return;

            if (Directory.Exists(_knowledgeBaseDirectory))
            {
                foreach (var file in Directory.GetFiles(_knowledgeBaseDirectory, "*.md").OrderBy(f => f))
                {
                    var fileName = Path.GetFileName(file);
                    var markdown = File.ReadAllText(file);
                    _chunks.AddRange(ParseSections(fileName, markdown));
                }
            }

            _loaded = true;
        }
    }

    private static IEnumerable<RagChunk> ParseSections(string fileName, string markdown)
    {
        var lines = markdown.Split(["\r\n", "\n"], StringSplitOptions.None);
        var currentTitle = "Overview";
        var buffer = new List<string>();

        foreach (var line in lines)
        {
            if (line.StartsWith("## "))
            {
                if (buffer.Count > 0)
                {
                    var text = string.Join("\n", buffer).Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        yield return new RagChunk(fileName, currentTitle, text);
                    }
                    buffer.Clear();
                }
                currentTitle = line[3..].Trim();
            }
            else if (!line.StartsWith("# "))
            {
                buffer.Add(line);
            }
        }

        if (buffer.Count > 0)
        {
            var text = string.Join("\n", buffer).Trim();
            if (!string.IsNullOrWhiteSpace(text))
            {
                yield return new RagChunk(fileName, currentTitle, text);
            }
        }
    }

    private static HashSet<string> Tokenize(string text) =>
        TokenSplitRegex().Split(text.ToLowerInvariant())
            .Where(t => t.Length > 1 && !StopWords.Contains(t))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static double ScoreChunk(HashSet<string> queryTokens, RagChunk chunk)
    {
        if (queryTokens.Count == 0) return 0;

        var docTokens = TokenSplitRegex().Split($"{chunk.SectionTitle} {chunk.Content}".ToLowerInvariant())
            .Where(t => t.Length > 1)
            .ToList();

        if (docTokens.Count == 0) return 0;

        var titleLower = chunk.SectionTitle.ToLowerInvariant();
        double score = 0;

        foreach (var qt in queryTokens)
        {
            var termHits = docTokens.Count(dt => dt == qt || dt.Contains(qt));
            if (termHits > 0)
            {
                score += 1.0 + Math.Log(1 + termHits);
                if (titleLower.Contains(qt))
                {
                    score += 1.5;
                }
            }
        }

        return score / Math.Sqrt(queryTokens.Count);
    }
}
