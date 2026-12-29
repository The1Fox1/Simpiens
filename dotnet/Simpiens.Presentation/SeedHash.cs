using System;
using System.Globalization;

namespace Simpiens.Presentation
{
    /// <summary>
    /// Parses a player-entered seed string into a deterministic <c>ulong</c> seed (Epic SHELL, SHL-2, D4).
    /// Accepts unsigned decimal numbers directly; any other non-empty text hashes deterministically via 64-bit FNV-1a.
    /// </summary>
    public static class SeedHash
    {
        private const ulong FnvOffset = 14695981039346656037UL;
        private const ulong FnvPrime = 1099511628211UL;

        public static ulong Parse(string text, ulong fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            string trimmed = text.Trim();
            if (ulong.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out ulong numeric))
                return numeric;

            ulong hash = FnvOffset;
            for (int i = 0; i < trimmed.Length; i++)
            {
                hash ^= trimmed[i];
                hash *= FnvPrime;
            }
            return hash == 0UL ? 1UL : hash;
        }

        /// <summary>A fresh 8-digit positive seed for the New Game Random button.</summary>
        public static ulong NextRandom() => (ulong)Random.Shared.Next(10_000_000, 100_000_000);
    }
}
