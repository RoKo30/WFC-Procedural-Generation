using System;
using System.Collections.Generic;

namespace ProceduralGen.Wfc.Core
{
    public enum BiasAxis
    {
        None,
        Horizontal,
        Vertical,
    }

    // Adjusts pattern weights before solving, to steer what the output contains
    public static class PatternWeighting
    {
        private const double MinWeight = 1e-6;
        public static void ApplyColourMultipliers(PatternSet patterns, IReadOnlyList<double> multipliers)
        {
            if (multipliers == null) return;
            if (multipliers.Count != patterns.Palette.Length)
                throw new ArgumentException("Need one colour multiplier per palette colour.");

            int area = patterns.KernelSize * patterns.KernelSize;
            var counts = new int[multipliers.Count];

            for (int t = 0; t < patterns.Count; t++)
            {
                Array.Clear(counts, 0, counts.Length);
                IReadOnlyList<int> pixels = patterns.GetPixels(t);
                for (int i = 0; i < pixels.Count; i++) counts[pixels[i]]++;

                double factor = 1.0;
                for (int c = 0; c < counts.Length; c++)
                {
                    if (counts[c] == 0) continue;
                    double m = Math.Max(MinWeight, multipliers[c]);
                    factor *= Math.Pow(m, (double)counts[c] / area);
                }
                patterns.SetWeight(t, Math.Max(MinWeight, patterns.GetWeight(t) * factor));
            }
        }
        
        public static void ApplyDirectionalBias(PatternSet patterns, BiasAxis axis, double strength)
        {
            if (axis == BiasAxis.None || strength == 0) return;

            int n = patterns.KernelSize;
            for (int t = 0; t < patterns.Count; t++)
            {
                double horizontal = SameNeighbourShare(patterns, t, n, 1, 0);
                double vertical = SameNeighbourShare(patterns, t, n, 0, 1);
                double score = axis == BiasAxis.Horizontal ? horizontal - vertical : vertical - horizontal;
                patterns.SetWeight(t, Math.Max(MinWeight, patterns.GetWeight(t) * Math.Exp(strength * score)));
            }
        }

        private static double SameNeighbourShare(PatternSet patterns, int t, int n, int dx, int dy)
        {
            int same = 0, total = 0;
            for (int y = 0; y + dy < n; y++)
                for (int x = 0; x + dx < n; x++)
                {
                    total++;
                    if (patterns.GetPixel(t, x, y) == patterns.GetPixel(t, x + dx, y + dy)) same++;
                }
            return total == 0 ? 0 : (double)same / total;
        }
    }
}
