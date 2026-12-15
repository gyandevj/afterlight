using Afterlight.Core;
using Afterlight.Rendering.Scenes.Shared;

namespace Afterlight.Rendering.Scenes.Classic;

public enum CodestyleTemplateKind
{
    AsyncPipeline = 0,
    ShaderPass = 1,
    StructConstellation = 2,
    EventStream = 3,
    LinqChain = 4,
    PythonDecorator = 5,
    RustMatch = 6,
    SqlQuery = 7,
    JsonYamlConfig = 8,
    LispExpr = 9
}

public enum CodestyleSyntaxRole
{
    Keyword,
    FunctionOrType,
    StringLiteral,
    Identifier,
    Punctuation,
    Comment,
    NumberOrConst
}

public readonly record struct CodestyleToken(
    string Text,
    CodestyleSyntaxRole Role,
    int WordIndex,
    int AfterWordIndex,
    bool IsSungWord,
    SemanticIconKind Icon = SemanticIconKind.None,
    string? LiteralEmoji = null);

public sealed record CodestyleLinePlan(
    int LineNumber,
    int IndentLevel,
    int FirstWordIndex,
    int LastWordIndex,
    bool IsDecorative,
    bool IsClosingBrace,
    SemanticIconKind GutterIcon,
    string? GutterLiteralEmoji,
    IReadOnlyList<CodestyleToken> Tokens);

public sealed record CodestyleSnippetPlan(
    int PhraseIndex,
    CodestyleTemplateKind Template,
    string TemplateTag,
    IReadOnlyList<CodestyleLinePlan> Lines,
    IReadOnlyList<string> GhostAboveLines,
    IReadOnlyList<string> GhostBelowLines);

/// <summary>
/// Deterministic 10-template syntax planner for S5 Codestyle and S6 Codestyle Visual (Bible S5/S6, §3.5).
/// Guarantees >= 8 distinct templates across Demo v2, never repeats the same template back-to-back,
/// keeps prefix tokens non-blocking (AfterWordIndex = -1) so drop/phrase onsets never render blank,
/// enforces tight 2-3 word chunking for safe margins, always closes open blocks, and resolves diverse icons.
/// </summary>
public static class CodestyleTemplatePlanner
{
    public const int TemplateCount = 10;

    private static readonly SemanticIconKind[] DiverseFallbackIcons =
    [
        SemanticIconKind.SparkStar,
        SemanticIconKind.Moon,
        SemanticIconKind.MusicNote,
        SemanticIconKind.OceanWave,
        SemanticIconKind.Lightning,
        SemanticIconKind.City,
        SemanticIconKind.Gem,
        SemanticIconKind.Rocket,
        SemanticIconKind.CompassNorth,
        SemanticIconKind.FlameSpark
    ];

    public static CodestyleTemplateKind SelectTemplate(uint songSeed, int phraseIndex)
    {
        if (phraseIndex < 0) phraseIndex = 0;

        int cycle = phraseIndex / TemplateCount;
        int slot = phraseIndex % TemplateCount;

        int prevLast = -1;
        if (cycle > 0)
        {
            Span<int> prevDeck = stackalloc int[TemplateCount];
            BuildShuffledDeck(songSeed, cycle - 1, -1, prevDeck);
            prevLast = prevDeck[TemplateCount - 1];
        }

        Span<int> deck = stackalloc int[TemplateCount];
        BuildShuffledDeck(songSeed, cycle, prevLast, deck);
        return (CodestyleTemplateKind)deck[slot];
    }

    private static void BuildShuffledDeck(uint songSeed, int cycle, int forbidFirst, Span<int> deck)
    {
        for (int i = 0; i < TemplateCount; i++)
        {
            deck[i] = i;
        }

        ulong seed = SeedHelper.ComputePhraseSeed(songSeed, cycle * 97 + 13, "codestyle-deck");
        var rng = new DeterministicRng(seed);
        for (int i = TemplateCount - 1; i > 0; i--)
        {
            int j = rng.NextInt(0, i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }

        if (forbidFirst >= 0 && deck[0] == forbidFirst)
        {
            int swapIdx = 1 + rng.NextInt(0, TemplateCount - 1);
            (deck[0], deck[swapIdx]) = (deck[swapIdx], deck[0]);
        }
    }

    public static CodestyleTemplateKind[] SelectDocumentTemplates(LyricDocument document, uint songSeed)
    {
        int count = document.Lines.Count;
        var result = new CodestyleTemplateKind[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = SelectTemplate(songSeed, document.Lines[i].Index);
        }
        return result;
    }

    public static CodestyleSnippetPlan BuildSnippetForLine(
        LyricDocument document,
        int lineIndex,
        uint songSeed,
        SongSection section)
    {
        LyricLine line = document.Lines[lineIndex];
        var cues = new List<ClassicWordCue>(line.Words.Count);
        for (int i = 0; i < line.Words.Count; i++)
        {
            LyricWord w = line.Words[i];
            IconDictionary.TryMatch(w.Text, out SemanticIconKind ic);
            cues.Add(new ClassicWordCue(w.Text, w.StartSeconds, w.EndSeconds, i, line.Index, ic));
        }

        var phrase = new ClassicPhraseView(line.Index, line.Text, line.StartSeconds, line.EndSeconds, line.EndSeconds + 0.5, cues, 0, 1f);
        return BuildSnippet(document, in phrase, songSeed, section);
    }

    internal static CodestyleSnippetPlan BuildSnippet(
        LyricDocument document,
        in ClassicPhraseView phrase,
        uint songSeed,
        SongSection section)
    {
        CodestyleTemplateKind template = SelectTemplate(songSeed, phrase.LineIndex);
        int baseLineNumber = 10 + phrase.LineIndex * 5;
        IReadOnlyList<ClassicWordCue> words = phrase.Words;
        bool isSingleWord = words.Count == 1;
        bool isBreakdown = section == SongSection.Bridge;
        bool isOutro = section == SongSection.Outro || phrase.LineIndex == document.Lines.Count - 1;

        List<CodestyleLinePlan> lines = new(8);

        if (isSingleWord || isBreakdown)
        {
            BuildCalmBreakdownSnippet(template, baseLineNumber, words, isOutro, phrase.LineIndex, lines);
        }
        else if (isOutro)
        {
            BuildOutroClosingSnippet(baseLineNumber, words, phrase.LineIndex, lines);
        }
        else
        {
            // Keep chunks concise (<= 17 chars, <= 3 words) so JetBrains Mono stays 5.5-6.6% height with zero clipping!
            List<(int Start, int End)> chunks = ChunkWords(words, maxCharsPerChunk: 17, maxWordsPerChunk: 3);
            switch (template)
            {
                case CodestyleTemplateKind.AsyncPipeline:
                    BuildAsyncPipeline(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.ShaderPass:
                    BuildShaderPass(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.StructConstellation:
                    BuildStructConstellation(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.EventStream:
                    BuildEventStream(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.LinqChain:
                    BuildLinqChain(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.PythonDecorator:
                    BuildPythonDecorator(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.RustMatch:
                    BuildRustMatch(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.SqlQuery:
                    BuildSqlQuery(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                case CodestyleTemplateKind.JsonYamlConfig:
                    BuildYamlConfig(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
                default:
                    BuildLispExpr(baseLineNumber, words, chunks, phrase.LineIndex, lines);
                    break;
            }
        }

        // Breakdown (K9) stays calm and near-empty with zero noisy P0 clutter (Bible S5/S6)
        string[] ghostAbove = isBreakdown ? [] : BuildGhostContext(document, phrase.LineIndex, songSeed, isAbove: true);
        string[] ghostBelow = isBreakdown ? [] : BuildGhostContext(document, phrase.LineIndex, songSeed, isAbove: false);

        return new CodestyleSnippetPlan(
            PhraseIndex: phrase.LineIndex,
            Template: template,
            TemplateTag: isOutro ? "outro.cs" : GetTemplateTag(template),
            Lines: lines,
            GhostAboveLines: ghostAbove,
            GhostBelowLines: ghostBelow);
    }

    private static string GetTemplateTag(CodestyleTemplateKind t) => t switch
    {
        CodestyleTemplateKind.AsyncPipeline => "pipeline.cs",
        CodestyleTemplateKind.ShaderPass => "aura.hlsl",
        CodestyleTemplateKind.StructConstellation => "constellation.cs",
        CodestyleTemplateKind.EventStream => "stream.ts",
        CodestyleTemplateKind.LinqChain => "query.linq",
        CodestyleTemplateKind.PythonDecorator => "signal.py",
        CodestyleTemplateKind.RustMatch => "phase.rs",
        CodestyleTemplateKind.SqlQuery => "lyrics.sql",
        CodestyleTemplateKind.JsonYamlConfig => "stage.yaml",
        _ => "pulse.lisp"
    };

    private static void BuildCalmBreakdownSnippet(
        CodestyleTemplateKind template,
        int baseLine,
        IReadOnlyList<ClassicWordCue> words,
        bool isOutro,
        int phraseIdx,
        List<CodestyleLinePlan> lines)
    {
        string commentPrefix = template switch
        {
            CodestyleTemplateKind.PythonDecorator or CodestyleTemplateKind.JsonYamlConfig => "# stillness",
            CodestyleTemplateKind.SqlQuery => "-- stillness",
            CodestyleTemplateKind.LispExpr => ";; stillness",
            _ => "// stillness"
        };

        lines.Add(MakeHeaderLine(baseLine, 0, [Comment(commentPrefix)]));
        (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, 0, words.Count - 1, phraseIdx, 0);
        var toks = new List<CodestyleToken>(8)
        {
            Kw("emit"), PrefixPunct("(\""),
        };
        AppendSungChunk(toks, words, 0, words.Count - 1, CodestyleSyntaxRole.StringLiteral, phraseIdx);
        toks.Add(TrailPunct("\");", words.Count - 1));
        lines.Add(new CodestyleLinePlan(baseLine + 1, 0, 0, words.Count - 1, false, false, gi, ge, toks));

        if (isOutro)
        {
            lines.Add(MakeClosingLine(baseLine + 2, 0, [PrefixPunct("}")]));
        }
    }

    private static void BuildOutroClosingSnippet(
        int baseLine,
        IReadOnlyList<ClassicWordCue> words,
        int phraseIdx,
        List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("finally"), PrefixPunct(" {"), Sp(), Comment("// fade out")
        ]));

        List<(int Start, int End)> chunks = ChunkWords(words, maxCharsPerChunk: 20, maxWordsPerChunk: 4);
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Fn("fade"), PrefixPunct("(\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\");", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }

        // Explicit closing '}' required by Bible S5/S6 on K12 outro!
        lines.Add(MakeClosingLine(baseLine + 1 + chunks.Count, 0, [PrefixPunct("}")]));
    }

    private static void BuildAsyncPipeline(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("async"), Sp(), Fn("Emit"), PrefixPunct("("), Id("cue"), PrefixPunct(") {")
        ]));
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Kw(c == 0 ? "await" : "yield"), Sp(),
                Fn(c == 0 ? "push" : "next"),
                PrefixPunct("(\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\");", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
        lines.Add(MakeClosingLine(baseLine + 1 + chunks.Count, 0, [PrefixPunct("}")]));
    }

    private static void BuildShaderPass(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("float4"), Sp(), Fn("MainPS"), PrefixPunct("("), Id("uv"), PrefixPunct(") {")
        ]));
        string[] vars = ["glow", "bloom", "halo", "tint"];
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Kw("vec3"), Sp(), Id(vars[c % vars.Length]), PrefixPunct(" = "), Fn("mix"), PrefixPunct("(\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\");", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
        lines.Add(MakeClosingLine(baseLine + 1 + chunks.Count, 0, [
            Kw("return"), Sp(), Fn("tone"), PrefixPunct("(glow); }")
        ]));
    }

    private static void BuildStructConstellation(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("struct"), Sp(), Fn("Constellation"), PrefixPunct(" {")
        ]));
        string[] fields = ["Star", "Orbit", "Flare", "Echo"];
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Fn(fields[c % fields.Length]), PrefixPunct(" => \"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\";", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
        lines.Add(MakeClosingLine(baseLine + 1 + chunks.Count, 0, [PrefixPunct("}")]));
    }

    private static void BuildEventStream(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Id("stream"), PrefixPunct("."), Fn("on"), PrefixPunct("("), Num("'beat'"), PrefixPunct(", ev => {")
        ]));
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Id("ev"), PrefixPunct("."), Fn(c == chunks.Count - 1 ? "send" : "emit"), PrefixPunct("(\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\");", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
        lines.Add(MakeClosingLine(baseLine + 1 + chunks.Count, 0, [PrefixPunct("});")]));
    }

    private static void BuildLinqChain(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("from"), Sp(), Id("cue"), Sp(), Kw("in"), Sp(), Fn("stage")
        ]));
        string[] clauses = ["where", "let", "select", "into"];
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            string kw = c == chunks.Count - 1 ? "select" : clauses[Math.Min(c, clauses.Length - 1)];
            var toks = new List<CodestyleToken>(12)
            {
                Kw(kw), Sp(), PrefixPunct("\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct(c == chunks.Count - 1 ? "\";" : "\"", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
    }

    private static void BuildPythonDecorator(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Fn("@resonant"), PrefixPunct("("), Num("120"), PrefixPunct(")"), Sp(), Kw("def"), Sp(), Fn("sing"), PrefixPunct("():")
        ]));
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Kw(c == chunks.Count - 1 ? "return" : "yield"), Sp(), PrefixPunct("\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\"", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
    }

    private static void BuildRustMatch(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("match"), Sp(), Fn("phase"), PrefixPunct("() {")
        ]));
        string[] arms = ["Rise", "Peak", "Glow", "_"];
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Fn(arms[c % arms.Length]), PrefixPunct(" => \"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\",", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
        lines.Add(MakeClosingLine(baseLine + 1 + chunks.Count, 0, [PrefixPunct("}")]));
    }

    private static void BuildSqlQuery(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Kw("SELECT"), Sp(), Id("lyric"), Sp(), Kw("FROM"), Sp(), Fn("stage")
        ]));
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Kw(c == 0 ? "WHERE" : "AND"), Sp(), Id("cue"), PrefixPunct(" = \"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct(c == chunks.Count - 1 ? "\";" : "\"", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
    }

    private static void BuildYamlConfig(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            Fn("afterlight"), PrefixPunct(":"), Sp(), Comment("# synced")
        ]));
        string[] keys = ["cue", "echo", "flare", "tail"];
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                Kw(keys[c % keys.Length]), PrefixPunct(": \"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct("\"", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
    }

    private static void BuildLispExpr(int baseLine, IReadOnlyList<ClassicWordCue> words, List<(int Start, int End)> chunks, int phraseIdx, List<CodestyleLinePlan> lines)
    {
        lines.Add(MakeHeaderLine(baseLine, 0, [
            PrefixPunct("("), Kw("let"), Sp(), PrefixPunct("(("), Id("pulse"), Sp(), Fn("glow"), PrefixPunct("))")
        ]));
        for (int c = 0; c < chunks.Count; c++)
        {
            (int s, int e) = chunks[c];
            var toks = new List<CodestyleToken>(12)
            {
                PrefixPunct("("), Fn(c == 0 ? "emit" : "weave"), Sp(), PrefixPunct("\"")
            };
            AppendSungChunk(toks, words, s, e, CodestyleSyntaxRole.StringLiteral, phraseIdx);
            toks.Add(TrailPunct(c == chunks.Count - 1 ? "\"))" : "\")", e));
            (SemanticIconKind gi, string? ge) = FindDiverseChunkIcon(words, s, e, phraseIdx, c);
            lines.Add(new CodestyleLinePlan(baseLine + 1 + c, 1, s, e, false, false, gi, ge, toks));
        }
    }

    private static List<(int Start, int End)> ChunkWords(IReadOnlyList<ClassicWordCue> words, int maxCharsPerChunk, int maxWordsPerChunk)
    {
        var chunks = new List<(int Start, int End)>(5);
        int start = 0;
        while (start < words.Count)
        {
            int end = start;
            int charLen = words[start].Text.Length;
            while (end + 1 < words.Count && (end - start + 1) < maxWordsPerChunk)
            {
                int nextLen = charLen + 1 + words[end + 1].Text.Length;
                if (nextLen > maxCharsPerChunk && end > start)
                {
                    break;
                }
                charLen = nextLen;
                end++;
            }
            chunks.Add((start, end));
            start = end + 1;
        }
        return chunks;
    }

    private static void AppendSungChunk(
        List<CodestyleToken> toks,
        IReadOnlyList<ClassicWordCue> words,
        int startIdx,
        int endIdx,
        CodestyleSyntaxRole role,
        int phraseIdx)
    {
        for (int i = startIdx; i <= endIdx; i++)
        {
            if (i > startIdx)
            {
                // Space between words in chunk appears only once word i starts
                toks.Add(new CodestyleToken(" ", CodestyleSyntaxRole.StringLiteral, i, -1, IsSungWord: false));
            }
            (SemanticIconKind ic, string? em) = ResolveIcon(words[i], phraseIdx);
            toks.Add(Sung(words[i], i, role, ic, em));
        }
    }

    private static (SemanticIconKind Kind, string? LiteralEmoji) ResolveIcon(ClassicWordCue word, int phraseIdx)
    {
        if (IconDictionary.TryExtractUnicodeEmoji(word.Text, out string em, out SemanticIconKind mapped))
        {
            return (mapped, em);
        }

        SemanticIconKind k = word.Icon;
        if (k == SemanticIconKind.None)
        {
            IconDictionary.TryMatch(word.Text, out k);
        }

        // Prevent repeated hook word ("Afterlight") from stamping the exact same yellow star across 6/12 frames
        if (k is SemanticIconKind.SparkStar or SemanticIconKind.Sun or SemanticIconKind.LanternLight &&
            word.Text.Equals("Afterlight", StringComparison.OrdinalIgnoreCase))
        {
            SemanticIconKind[] hookCycle =
            [
                SemanticIconKind.Lightning,
                SemanticIconKind.FlameSpark,
                SemanticIconKind.Crystal,
                SemanticIconKind.Rocket,
                SemanticIconKind.MusicNote,
                SemanticIconKind.SparkStar
            ];
            return (hookCycle[Math.Abs(phraseIdx) % hookCycle.Length], null);
        }

        return (k, null);
    }

    private static (SemanticIconKind Kind, string? LiteralEmoji) FindDiverseChunkIcon(
        IReadOnlyList<ClassicWordCue> words,
        int startIdx,
        int endIdx,
        int phraseIdx,
        int chunkIdx)
    {
        // Prefer vivid concrete nouns/verbs over generic stars/sparkles when multiple words exist on a row
        SemanticIconKind fallback = SemanticIconKind.None;
        for (int i = startIdx; i <= endIdx; i++)
        {
            (SemanticIconKind ic, string? em) = ResolveIcon(words[i], phraseIdx);
            if (em is not null) return (ic, em);
            if (ic != SemanticIconKind.None)
            {
                if (ic is not (SemanticIconKind.SparkStar or SemanticIconKind.Sun))
                {
                    return (ic, null);
                }
                fallback = ic;
            }
        }

        if (fallback != SemanticIconKind.None) return (fallback, null);

        // Deterministic diverse semantic glyph for rows whose words had no explicit lexicon hit
        return (DiverseFallbackIcons[Math.Abs(phraseIdx * 3 + chunkIdx) % DiverseFallbackIcons.Length], null);
    }

    private static string[] BuildGhostContext(LyricDocument doc, int currentLineIdx, uint songSeed, bool isAbove)
    {
        var list = new List<string>(3);
        int dir = isAbove ? -1 : 1;
        for (int step = 1; step <= 3; step++)
        {
            int idx = currentLineIdx + dir * step;
            if (idx >= 0 && idx < doc.Lines.Count)
            {
                string txt = TruncateWholeWords(doc.Lines[idx].Text.Trim(), maxChars: 20);
                CodestyleTemplateKind t = SelectTemplate(songSeed, idx);
                string formatted = t switch
                {
                    CodestyleTemplateKind.ShaderPass => $"vec3 c = mix(\"{txt}\");",
                    CodestyleTemplateKind.PythonDecorator => $"yield \"{txt}\"",
                    CodestyleTemplateKind.SqlQuery => $"-- SELECT \"{txt}\"",
                    CodestyleTemplateKind.LispExpr => $";; (emit \"{txt}\")",
                    CodestyleTemplateKind.RustMatch => $"Peak => \"{txt}\",",
                    _ => $"// {txt}"
                };
                list.Add(formatted);
            }
            else
            {
                list.Add(isAbove
                    ? (step == 1 ? "// afterlight :: live" : "const bpm = 120;")
                    : (step == 1 ? "// next cue..." : "return flush();"));
            }
        }
        return [.. list];
    }

    private static string TruncateWholeWords(string text, int maxChars)
    {
        if (text.Length <= maxChars) return text;
        int cut = text.LastIndexOf(' ', maxChars);
        if (cut < 6) cut = maxChars;
        return text[..cut].TrimEnd() + "...";
    }

    private static CodestyleLinePlan MakeHeaderLine(int lineNo, int indent, IReadOnlyList<CodestyleToken> tokens) =>
        new(lineNo, indent, -1, -1, IsDecorative: true, IsClosingBrace: false, SemanticIconKind.None, null, tokens);

    private static CodestyleLinePlan MakeClosingLine(int lineNo, int indent, IReadOnlyList<CodestyleToken> tokens) =>
        new(lineNo, indent, -1, -1, IsDecorative: true, IsClosingBrace: true, SemanticIconKind.None, null, tokens);

    // Prefix tokens ALWAYS use WordIndex = -1, AfterWordIndex = -1 so they NEVER block active lyric typing!
    private static CodestyleToken Kw(string s) => new(s, CodestyleSyntaxRole.Keyword, -1, -1, false);
    private static CodestyleToken Fn(string s) => new(s, CodestyleSyntaxRole.FunctionOrType, -1, -1, false);
    private static CodestyleToken Id(string s) => new(s, CodestyleSyntaxRole.Identifier, -1, -1, false);
    private static CodestyleToken Num(string s) => new(s, CodestyleSyntaxRole.NumberOrConst, -1, -1, false);
    private static CodestyleToken PrefixPunct(string s) => new(s, CodestyleSyntaxRole.Punctuation, -1, -1, false);
    private static CodestyleToken TrailPunct(string s, int afterWordIdx) => new(s, CodestyleSyntaxRole.Punctuation, afterWordIdx, afterWordIdx, false);
    private static CodestyleToken Comment(string s) => new(s, CodestyleSyntaxRole.Comment, -1, -1, false);
    private static CodestyleToken Sp() => new(" ", CodestyleSyntaxRole.Punctuation, -1, -1, false);
    private static CodestyleToken Sung(ClassicWordCue w, int idx, CodestyleSyntaxRole role, SemanticIconKind ic, string? em) =>
        new(w.Text, role, idx, -1, IsSungWord: true, Icon: ic, LiteralEmoji: em);
}
