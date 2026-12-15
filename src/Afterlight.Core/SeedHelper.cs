namespace Afterlight.Core;

/// <summary>
/// Deterministic song-level and phrase-level seed hashing (§4.8).
/// </summary>
public static class SeedHelper
{
    public static uint ComputeSongSeed(string? trackId, uint baseSeed = DemoFixture.DefaultDeterministicSeed)
    {
        ulong h = DeterministicRng.HashSeed(baseSeed, trackId ?? string.Empty, lineIndex: -1, salt: 0x51A7);
        return (uint)(h ^ (h >> 32));
    }

    public static ulong ComputePhraseSeed(uint songSeed, int phraseIndex, string? phraseText) =>
        DeterministicRng.HashSeed(songSeed, phraseText ?? string.Empty, phraseIndex, salt: 0x9E37);
}
