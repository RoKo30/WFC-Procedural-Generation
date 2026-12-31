using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProceduralGen.Wfc
{
    // Match inspector colors (Color32) to palette indices of the input image
    public static class PaletteRules
    {
        public static int IndexOf(int[] palette, Color32 colour) => Array.IndexOf(palette, TextureConversion.Pack(colour));

        public static bool SameColour(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

        public static string Describe(Color32 c) => $"#{c.r:X2}{c.g:X2}{c.b:X2}{(c.a == 255 ? "" : c.a.ToString("X2"))}";

        public static double[] Multipliers(int[] palette, List<ColourRule> rules)
        {
            var result = new double[palette.Length];
            for (int i = 0; i < result.Length; i++) result[i] = 1.0;
            foreach (ColourRule rule in rules)
            {
                int index = IndexOf(palette, rule.colour);
                if (index >= 0) result[index] = Mathf.Max(0f, rule.weight);
            }
            return result;
        }

        public static bool[] Walkable(int[] palette, List<ColourRule> rules)
        {
            var result = new bool[palette.Length];
            foreach (ColourRule rule in rules)
            {
                int index = IndexOf(palette, rule.colour);
                if (index >= 0) result[index] = rule.walkable;
            }
            return result;
        }

        // True when rules list holds exactly the inputs colors
        public static bool Matches(int[] palette, List<ColourRule> rules)
        {
            if (palette.Length != rules.Count) return false;
            foreach (ColourRule rule in rules)
                if (IndexOf(palette, rule.colour) < 0) return false;
            return true;
        }
        
        public static List<ColourRule> Synced(int[] palette, List<ColourRule> rules)
        {
            var result = new List<ColourRule>(palette.Length);
            foreach (int packed in palette)
            {
                Color32 colour = TextureConversion.Unpack(packed);
                ColourRule existing = rules.Find(r => SameColour(r.colour, colour));
                result.Add(existing ?? new ColourRule { colour = colour });
            }
            return result;
        }
    }
}
