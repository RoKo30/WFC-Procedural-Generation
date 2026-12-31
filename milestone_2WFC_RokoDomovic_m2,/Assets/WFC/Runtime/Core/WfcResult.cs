using System;

namespace ProceduralGen.Wfc.Core
{
    public sealed class WfcResult
    {
        public PatternSet Patterns { get; }
        public OutputGrid Grid { get; }
        public int[] CellPatterns { get; }
        public int[] Pixels { get; }
        public int Width => Grid.ImageWidth;
        public int Height => Grid.ImageHeight;

        public bool PixelsEdited { get; }

        private WfcResult(PatternSet patterns, OutputGrid grid, int[] cellPatterns, int[] pixels, bool edited)
        {
            Patterns = patterns;
            Grid = grid;
            CellPatterns = cellPatterns;
            Pixels = pixels;
            PixelsEdited = edited;
        }

        public static WfcResult FromSolver(WfcSolver solver)
        {
            if (!solver.IsComplete) throw new InvalidOperationException("The solver has not decided every cell.");

            OutputGrid grid = solver.Grid;
            var cells = new int[grid.Count];
            for (int c = 0; c < cells.Length; c++) cells[c] = solver.GetDecidedPattern(c);

            var pixels = new int[grid.ImageWidth * grid.ImageHeight];
            for (int y = 0; y < grid.ImageHeight; y++)
                for (int x = 0; x < grid.ImageWidth; x++)
                {
                    int cell = grid.CellAtPixel(x, y, out int local);
                    pixels[x + y * grid.ImageWidth] = solver.Patterns.GetPixel(cells[cell], local);
                }

            return new WfcResult(solver.Patterns, grid, cells, pixels, false);
        }

        public WfcResult WithEditedPixels(int[] pixels)
        {
            if (pixels.Length != Pixels.Length) throw new ArgumentException("Pixel array has the wrong size.");
            return new WfcResult(Patterns, Grid, CellPatterns, pixels, true);
        }
    }
}
