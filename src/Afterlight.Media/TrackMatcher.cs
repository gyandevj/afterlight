using System.Text.RegularExpressions;

namespace Afterlight.Media;

[Flags]
public enum EditionQualifiers
{
    None = 0,
    Live = 1 << 0,
    Remastered = 1 << 1,
    Explicit = 1 << 2,
    Clean = 1 << 3,
    Acoustic = 1 << 4,
    SpedUp = 1 << 5,
    Slowed = 1 << 6,
    RadioEdit = 1 << 7,
    Instrumental = 1 << 8,
    Remix = 1 << 9,
    Demo = 1 << 10
}

public sealed record TrackQuery(
    string Title,
    string Artist,
    string Album = "",
    double DurationSeconds = 0.0,
    EditionQualifiers ExtraQualifiers = EditionQualifiers.None)
{
    public string BuildIdentityKey()
    {
        string normTitle = TrackMatcher.NormalizeCoreText(Title);
        string normArtist = TrackMatcher.NormalizeCoreText(Artist);
        string normAlbum = TrackMatcher.NormalizeCoreText(Album);
        EditionQualifiers quals = TrackMatcher.ExtractQualifiers($"{Title} {Album}") | ExtraQualifiers;
        int roundedDur = DurationSeconds > 0 ? (int)Math.Round(DurationSeconds) : 0;
        return $"{normArtist}|{normTitle}|{normAlbum}|q:{(int)quals}|d:{roundedDur}";
    }
}

public sealed record LyricCandidate(
    string CandidateId,
    string TrackName,
    string ArtistName,
    string AlbumName,
    double DurationSeconds,
    bool IsInstrumental,
    string? SyncedLyrics,
    string? PlainLyrics);

public sealed record ScoredLyricCandidate(
    LyricCandidate Candidate,
    double Score,
    EditionQualifiers DetectedQualifiers,
    double DurationDeltaSeconds);

public sealed record TrackMatchSelection(
    ScoredLyricCandidate? BestMatch,
    bool IsAmbiguous,
    IReadOnlyList<ScoredLyricCandidate> AmbiguousAlternatives);

/// <summary>
/// Edition-aware track matcher distinguishing live, remastered, explicit, clean, acoustic,
/// sped-up, slowed, radio-edit, remix, and instrumental recordings even when base titles are close.
/// Surfaces plausible ambiguous editions so the user can choose once and persist their choice.
/// </summary>
public static partial class TrackMatcher
{
    public const double MinimumAcceptableScore = 55.0;
    public const double AmbiguityScoreMargin = 4.5;

    [GeneratedRegex(@"[\(\[\-–—].*$", RegexOptions.CultureInvariant)]
    private static partial Regex TrailingQualifierSuffixRegex();

    [GeneratedRegex(@"[^\p{L}\p{Nd}]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonAlphaNumericRegex();

    public static TrackMatchSelection SelectCandidates(
        TrackQuery query,
        IReadOnlyList<LyricCandidate> candidates,
        string? rememberedCandidateId = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (candidates is null || candidates.Count == 0)
        {
            return new TrackMatchSelection(null, IsAmbiguous: false, []);
        }

        if (!string.IsNullOrWhiteSpace(rememberedCandidateId))
        {
            LyricCandidate? chosen = candidates.FirstOrDefault(
                c => string.Equals(c.CandidateId, rememberedCandidateId, StringComparison.OrdinalIgnoreCase));
            if (chosen is not null)
            {
                var chosenScored = ScoreCandidate(query, chosen);
                return new TrackMatchSelection(chosenScored, IsAmbiguous: false, []);
            }
        }

        var scored = new List<ScoredLyricCandidate>(candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            ScoredLyricCandidate item = ScoreCandidate(query, candidates[i]);
            if (item.Score >= MinimumAcceptableScore)
            {
                scored.Add(item);
            }
        }

        if (scored.Count == 0)
        {
            return new TrackMatchSelection(null, IsAmbiguous: false, []);
        }

        scored.Sort(static (a, b) =>
        {
            int scoreCmp = b.Score.CompareTo(a.Score);
            if (scoreCmp != 0) return scoreCmp;

            // Tie-breaker: prefer synced lyrics over plain lyrics, then smaller duration delta.
            bool aHasSynced = !string.IsNullOrWhiteSpace(a.Candidate.SyncedLyrics);
            bool bHasSynced = !string.IsNullOrWhiteSpace(b.Candidate.SyncedLyrics);
            int syncCmp = bHasSynced.CompareTo(aHasSynced);
            if (syncCmp != 0) return syncCmp;

            return a.DurationDeltaSeconds.CompareTo(b.DurationDeltaSeconds);
        });

        ScoredLyricCandidate top = scored[0];
        var ambiguous = new List<ScoredLyricCandidate> { top };

        for (int i = 1; i < scored.Count; i++)
        {
            ScoredLyricCandidate other = scored[i];
            if ((top.Score - other.Score) <= AmbiguityScoreMargin &&
                IsDistinctEditionOrAlbum(top, other))
            {
                ambiguous.Add(other);
            }
        }

        bool isAmbiguous = ambiguous.Count > 1;
        return new TrackMatchSelection(top, isAmbiguous, isAmbiguous ? ambiguous : []);
    }

    public static ScoredLyricCandidate ScoreCandidate(TrackQuery query, LyricCandidate candidate)
    {
        EditionQualifiers queryQuals = ExtractQualifiers($"{query.Title} {query.Album}") | query.ExtraQualifiers;
        EditionQualifiers candQuals = ExtractQualifiers($"{candidate.TrackName} {candidate.AlbumName}");
        if (candidate.IsInstrumental)
        {
            candQuals |= EditionQualifiers.Instrumental;
        }

        string qBaseTitle = ExtractBaseTitle(query.Title);
        string cBaseTitle = ExtractBaseTitle(candidate.TrackName);
        string qArtist = NormalizeCoreText(query.Artist);
        string cArtist = NormalizeCoreText(candidate.ArtistName);
        string qAlbum = NormalizeCoreText(query.Album);
        string cAlbum = NormalizeCoreText(candidate.AlbumName);

        double score = 0.0;

        // 1. Base Title match (up to 45 pts)
        if (string.Equals(qBaseTitle, cBaseTitle, StringComparison.Ordinal))
        {
            score += 45.0;
        }
        else if (!string.IsNullOrEmpty(qBaseTitle) && !string.IsNullOrEmpty(cBaseTitle) &&
                 (cBaseTitle.Contains(qBaseTitle, StringComparison.Ordinal) || qBaseTitle.Contains(cBaseTitle, StringComparison.Ordinal)))
        {
            score += 28.0;
        }
        else
        {
            return new ScoredLyricCandidate(candidate, 0.0, candQuals, double.PositiveInfinity);
        }

        // 2. Artist match (up to 35 pts)
        if (!string.IsNullOrEmpty(qArtist))
        {
            if (string.Equals(qArtist, cArtist, StringComparison.Ordinal))
            {
                score += 35.0;
            }
            else if (cArtist.Contains(qArtist, StringComparison.Ordinal) || qArtist.Contains(cArtist, StringComparison.Ordinal))
            {
                score += 25.0;
            }
            else
            {
                // Wrong artist!
                return new ScoredLyricCandidate(candidate, 0.0, candQuals, double.PositiveInfinity);
            }
        }
        else
        {
            score += 18.0;
        }

        // 3. Album match (up to 12 pts)
        if (!string.IsNullOrEmpty(qAlbum) && !string.IsNullOrEmpty(cAlbum))
        {
            if (string.Equals(qAlbum, cAlbum, StringComparison.Ordinal))
            {
                score += 12.0;
            }
            else if (cAlbum.Contains(qAlbum, StringComparison.Ordinal) || qAlbum.Contains(cAlbum, StringComparison.Ordinal))
            {
                score += 6.0;
            }
        }

        // 4. Duration proximity (up to 20 pts, steep penalty for incompatible timing!)
        double durationDelta = 0.0;
        if (query.DurationSeconds > 1.0 && candidate.DurationSeconds > 1.0)
        {
            durationDelta = Math.Abs(query.DurationSeconds - candidate.DurationSeconds);
            if (durationDelta <= 1.5)
            {
                score += 20.0;
            }
            else if (durationDelta <= 3.0)
            {
                score += 14.0;
            }
            else if (durationDelta <= 6.0)
            {
                score += 4.0;
            }
            else if (durationDelta <= 12.0)
            {
                score -= 18.0;
            }
            else
            {
                score -= 48.0;
            }
        }

        // 5. Edition qualifier alignment vs mismatch penalties!
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.Live, matchBonus: 14.0, mismatchPenalty: -45.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.Acoustic, matchBonus: 14.0, mismatchPenalty: -42.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.SpedUp, matchBonus: 16.0, mismatchPenalty: -50.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.Slowed, matchBonus: 16.0, mismatchPenalty: -50.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.Remix, matchBonus: 14.0, mismatchPenalty: -45.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.Instrumental, matchBonus: 16.0, mismatchPenalty: -48.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.RadioEdit, matchBonus: 10.0, mismatchPenalty: -20.0);
        score += ScoreQualifierAlignment(queryQuals, candQuals, EditionQualifiers.Remastered, matchBonus: 8.0, mismatchPenalty: -3.5);

        // Explicit vs Clean: direct contradiction (query Explicit vs candidate Clean, or vice versa) is heavily penalized;
        // when query omits Explicit/Clean and both Clean & Explicit candidates exist, keep within AmbiguityScoreMargin!
        if ((queryQuals.HasFlag(EditionQualifiers.Explicit) && candQuals.HasFlag(EditionQualifiers.Clean)) ||
            (queryQuals.HasFlag(EditionQualifiers.Clean) && candQuals.HasFlag(EditionQualifiers.Explicit)))
        {
            score -= 32.0;
        }
        else if (queryQuals.HasFlag(EditionQualifiers.Explicit) && candQuals.HasFlag(EditionQualifiers.Explicit))
        {
            score += 8.0;
        }
        else if (queryQuals.HasFlag(EditionQualifiers.Clean) && candQuals.HasFlag(EditionQualifiers.Clean))
        {
            score += 8.0;
        }

        // Slight bonus for synced lyrics availability when editions otherwise match.
        if (!string.IsNullOrWhiteSpace(candidate.SyncedLyrics))
        {
            score += 3.0;
        }

        return new ScoredLyricCandidate(candidate, Math.Round(score, 2), candQuals, Math.Round(durationDelta, 2));
    }

    public static EditionQualifiers ExtractQualifiers(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return EditionQualifiers.None;
        }

        string lower = rawText.ToLowerInvariant();
        EditionQualifiers q = EditionQualifiers.None;

        if (ContainsWordOrPhrase(lower, "live") || lower.Contains("live at ", StringComparison.Ordinal) || lower.Contains("live from ", StringComparison.Ordinal))
            q |= EditionQualifiers.Live;

        if (lower.Contains("remaster", StringComparison.Ordinal))
            q |= EditionQualifiers.Remastered;

        if (ContainsWordOrPhrase(lower, "explicit"))
            q |= EditionQualifiers.Explicit;

        if (ContainsWordOrPhrase(lower, "clean") || lower.Contains("clean edit", StringComparison.Ordinal) || lower.Contains("clean version", StringComparison.Ordinal))
            q |= EditionQualifiers.Clean;

        if (ContainsWordOrPhrase(lower, "acoustic") || ContainsWordOrPhrase(lower, "unplugged"))
            q |= EditionQualifiers.Acoustic;

        if (lower.Contains("sped up", StringComparison.Ordinal) || lower.Contains("sped-up", StringComparison.Ordinal) || ContainsWordOrPhrase(lower, "nightcore"))
            q |= EditionQualifiers.SpedUp;

        if (lower.Contains("slowed", StringComparison.Ordinal) || lower.Contains("chopped and screwed", StringComparison.Ordinal))
            q |= EditionQualifiers.Slowed;

        if (lower.Contains("radio edit", StringComparison.Ordinal) || lower.Contains("single edit", StringComparison.Ordinal))
            q |= EditionQualifiers.RadioEdit;

        if (ContainsWordOrPhrase(lower, "instrumental") || ContainsWordOrPhrase(lower, "karaoke"))
            q |= EditionQualifiers.Instrumental;

        if (ContainsWordOrPhrase(lower, "remix") || lower.Contains("vip mix", StringComparison.Ordinal))
            q |= EditionQualifiers.Remix;

        if (ContainsWordOrPhrase(lower, "demo"))
            q |= EditionQualifiers.Demo;

        return q;
    }

    public static string ExtractBaseTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        string stripped = TrailingQualifierSuffixRegex().Replace(title.Trim(), string.Empty).Trim();
        return NormalizeCoreText(string.IsNullOrEmpty(stripped) ? title : stripped);
    }

    public static string NormalizeCoreText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        string cleaned = NonAlphaNumericRegex().Replace(value.ToLowerInvariant(), " ").Trim();
        return string.Join(' ', cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static double ScoreQualifierAlignment(
        EditionQualifiers query,
        EditionQualifiers candidate,
        EditionQualifiers flag,
        double matchBonus,
        double mismatchPenalty)
    {
        bool qHas = query.HasFlag(flag);
        bool cHas = candidate.HasFlag(flag);
        if (qHas && cHas) return matchBonus;
        if (qHas != cHas) return mismatchPenalty;
        return 0.0;
    }

    private static bool IsDistinctEditionOrAlbum(ScoredLyricCandidate a, ScoredLyricCandidate b)
    {
        if (a.DetectedQualifiers != b.DetectedQualifiers)
        {
            return true;
        }

        string albumA = NormalizeCoreText(a.Candidate.AlbumName);
        string albumB = NormalizeCoreText(b.Candidate.AlbumName);
        if (!string.Equals(albumA, albumB, StringComparison.Ordinal))
        {
            return true;
        }

        return Math.Abs(a.Candidate.DurationSeconds - b.Candidate.DurationSeconds) >= 1.5;
    }

    private static bool ContainsWordOrPhrase(string lowerHaystack, string lowerWord)
    {
        int idx = 0;
        while ((idx = lowerHaystack.IndexOf(lowerWord, idx, StringComparison.Ordinal)) >= 0)
        {
            bool leftBoundary = idx == 0 || !char.IsLetterOrDigit(lowerHaystack[idx - 1]);
            int end = idx + lowerWord.Length;
            bool rightBoundary = end >= lowerHaystack.Length || !char.IsLetterOrDigit(lowerHaystack[end]);
            if (leftBoundary && rightBoundary)
            {
                return true;
            }

            idx = end;
        }

        return false;
    }
}
