using System.Runtime.CompilerServices;

namespace Afterlight.Core;

/// <summary>
/// Fast, portable, deterministic SplitMix64 + FNV-1a PRNG utilities so identical
/// (seed, trackId, lineIndex) inputs always yield bit-identical geometry across runs and seeks.
/// </summary>
public struct DeterministicRng
{
    private ulong _state;

    public DeterministicRng(ulong seed)
    {
        _state = seed == 0 ? 0x9E3779B97F4A7C15UL : seed;
    }

    public DeterministicRng(uint baseSeed, string? trackId, int lineIndex = 0, int salt = 0)
    {
        _state = HashSeed(baseSeed, trackId, lineIndex, salt);
    }

    public static ulong HashSeed(uint baseSeed, string? trackId, int lineIndex = 0, int salt = 0)
    {
        ulong hash = 14695981039346656037UL;
        hash = MixUInt64(hash, baseSeed);
        if (!string.IsNullOrEmpty(trackId))
        {
            foreach (char c in trackId)
            {
                hash ^= c;
                hash *= 1099511628211UL;
            }
        }

        hash = MixUInt64(hash, unchecked((ulong)lineIndex));
        hash = MixUInt64(hash, unchecked((ulong)salt));
        return MixSplitMix64(hash);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong MixUInt64(ulong hash, ulong value)
    {
        for (int i = 0; i < 8; i++)
        {
            hash ^= (value >> (i * 8)) & 0xFFUL;
            hash *= 1099511628211UL;
        }
        return hash;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ulong MixSplitMix64(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return z == 0 ? 0x9E3779B97F4A7C15UL : z;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong NextUInt64()
    {
        _state += 0x9E3779B97F4A7C15UL;
        return MixSplitMix64(_state);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint NextUInt32() => (uint)(NextUInt64() >> 32);

    /// <summary>Returns a deterministic float in [0, 1).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float NextFloat() => (NextUInt32() >> 8) * (1.0f / 16777216.0f);

    /// <summary>Returns a deterministic float in [min, max].</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float NextFloat(float min, float max) => min + (max - min) * NextFloat();

    /// <summary>Returns a deterministic double in [0, 1).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double NextDouble() => (NextUInt64() >> 11) * (1.0 / 9007199254740992.0);

    /// <summary>Returns an int in [minInclusive, maxExclusive).</summary>
    public int NextInt(int minInclusive, int maxExclusive)
    {
        if (maxExclusive <= minInclusive)
        {
            return minInclusive;
        }

        uint range = (uint)(maxExclusive - minInclusive);
        return minInclusive + (int)(NextUInt32() % range);
    }

    public bool NextBool(float probability = 0.5f) => NextFloat() < probability;
}
