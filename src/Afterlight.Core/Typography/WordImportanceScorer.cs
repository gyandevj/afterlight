namespace Afterlight.Core.Typography;

public enum TypeTier
{
    T0_Micro = 0,
    T1_Small = 1,
    T2_Medium = 2,
    T3_Large = 3,
    T4_Hero = 4
}

/// <summary>
/// Deterministic Word Importance Score I in [0, 1] and phrase tier assignment (§4.1 & Bible B4).
/// </summary>
public static class WordImportanceScorer
{
    private static readonly HashSet<string> Stopwords = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "the", "and", "or", "but", "in", "on", "at", "to", "for", "of", "with",
        "by", "from", "as", "is", "was", "are", "were", "be", "been", "i", "me", "my",
        "you", "your", "we", "us", "our", "it", "its", "this", "that", "so", "if"
    };

    public static float ScoreWord(
        string text,
        bool isLineEnd,
        bool hasIcon,
        bool isRepeatedHook,
        double durationSeconds,
        float audioEnergyAtWord)
    {
        string trimmed = text.Trim().Trim('.', ',', '!', '?', ';', ':', '"', '\'', '(', ')');
        bool isStop = string.IsNullOrEmpty(trimmed) || Stopwords.Contains(trimmed);
        bool isContent = !isStop;
        bool isSustained = durationSeconds > 0.60;
        bool hasPunct = text.IndexOfAny(['!', '?', '—']) >= 0;

        float score =
            (isContent ? 0.35f : 0f) +
            (isLineEnd ? 0.20f : 0f) +
            (hasIcon ? 0.15f : 0f) +
            (isRepeatedHook ? 0.15f : 0f) +
            (isSustained ? 0.10f : 0f) +
            (0.15f * Math.Clamp(audioEnergyAtWord, 0f, 1f)) +
            (hasPunct ? 0.10f : 0f);

        score = Math.Clamp(score, 0f, 1f);
        return isStop ? MathF.Min(score, 0.15f) : score;
    }

    public static float GetTierHeightFraction(TypeTier tier) => tier switch
    {
        TypeTier.T0_Micro => 0.018f,
        TypeTier.T1_Small => 0.035f,
        TypeTier.T2_Medium => 0.062f,
        TypeTier.T3_Large => 0.105f,
        TypeTier.T4_Hero => 0.185f,
        _ => 0.062f
    };

    public static TypeTier[] AssignPhraseTiers(
        IReadOnlyList<LyricWord> words,
        float audioEnergy = 0.5f,
        bool isDropActive = false,
        int consecutiveLineFinalHeroes = 0)
    {
        int n = words.Count;
        var tiers = new TypeTier[n];
        if (n == 0) return tiers;

        var scores = new float[n];
        int heroIdx = 0;
        float bestScore = -1f;
        for (int i = 0; i < n; i++)
        {
            LyricWord w = words[i];
            scores[i] = ScoreWord(w.Text, i == n - 1, false, false, w.EndSeconds - w.StartSeconds, audioEnergy);
            if (scores[i] > bestScore)
            {
                bestScore = scores[i];
                heroIdx = i;
            }
        }

        // Hero-rotation rule: avoid picking line-final word > 3 consecutive phrases unless clearly dominant
        if (n >= 3 && heroIdx == n - 1 && consecutiveLineFinalHeroes >= 3)
        {
            int altIdx = -1;
            float altBest = -1f;
            for (int i = 0; i < n - 1; i++)
            {
                if (scores[i] > altBest) { altBest = scores[i]; altIdx = i; }
            }
            if (altIdx >= 0 && (bestScore - altBest) <= 0.25f)
            {
                heroIdx = altIdx;
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (i == heroIdx)
            {
                tiers[i] = TypeTier.T4_Hero;
            }
            else if (scores[i] <= 0.16f)
            {
                tiers[i] = TypeTier.T1_Small;
            }
            else if (scores[i] >= 0.55f)
            {
                tiers[i] = TypeTier.T3_Large;
            }
            else
            {
                tiers[i] = TypeTier.T2_Medium;
            }
        }

        // Guarantee >= 3 distinct tiers when phrase has >= 4 words
        if (n >= 4)
        {
            int distinct = tiers.Distinct().Count();
            if (distinct < 3)
            {
                for (int i = 0; i < n && distinct < 3; i++)
                {
                    if (i == heroIdx) continue;
                    if (tiers[i] == TypeTier.T2_Medium && !tiers.Contains(TypeTier.T1_Small))
                    {
                        tiers[i] = TypeTier.T1_Small;
                        distinct = tiers.Distinct().Count();
                    }
                    else if (tiers[i] == TypeTier.T1_Small && !tiers.Contains(TypeTier.T3_Large))
                    {
                        tiers[i] = TypeTier.T3_Large;
                        distinct = tiers.Distinct().Count();
                    }
                }
            }
        }

        return tiers;
    }
}
