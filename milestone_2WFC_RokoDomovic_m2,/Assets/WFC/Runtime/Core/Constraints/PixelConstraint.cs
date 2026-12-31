using System;
using System.Collections.Generic;

namespace ProceduralGen.Wfc.Core
{
    // Restricts chosen output pixels to a set of allowed colors (palette indices).
    // Every cell covering such a pixel loses the patterns that would paint it another color
    public sealed class PixelConstraint : IWfcConstraint
    {
        private readonly struct Requirement
        {
            public readonly int X;
            public readonly int Y;
            public readonly bool[] Allowed;

            public Requirement(int x, int y, bool[] allowed)
            {
                X = x;
                Y = y;
                Allowed = allowed;
            }
        }

        private readonly List<Requirement> _requirements = new List<Requirement>();

        public int Count => _requirements.Count;

        public void Require(int x, int y, bool[] allowed)
        {
            if (allowed == null) throw new ArgumentNullException(nameof(allowed));
            _requirements.Add(new Requirement(x, y, allowed));
        }

        public void RequireRect(int x, int y, int width, int height, bool[] allowed)
        {
            for (int py = y; py < y + height; py++)
                for (int px = x; px < x + width; px++)
                    Require(px, py, allowed);
        }

        public bool Apply(WfcSolver solver, Random rng)
        {
            OutputGrid grid = solver.Grid;
            PatternSet patterns = solver.Patterns;
            var covering = new List<CellPixel>();

            foreach (Requirement r in _requirements)
            {
                if (r.X < 0 || r.Y < 0 || r.X >= grid.ImageWidth || r.Y >= grid.ImageHeight) continue;
                if (r.Allowed.Length != patterns.Palette.Length)
                    throw new ArgumentException("Allowed-colour mask must have one entry per palette colour.");

                grid.CellsCoveringPixel(r.X, r.Y, covering);
                foreach (CellPixel cp in covering)
                    for (int t = 0; t < patterns.Count; t++)
                        if (solver.IsPossible(cp.Cell, t) && !r.Allowed[patterns.GetPixel(t, cp.LocalIndex)])
                            solver.BanDeferred(cp.Cell, t);
            }
            return solver.PropagatePending();
        }
    }
}
