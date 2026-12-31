using System;

namespace ProceduralGen.Wfc.Core
{
    // Makes the chosen output edges look like the same edges of the input.
    public sealed class EdgeConstraint : IWfcConstraint
    {
        public EdgeSides Sides { get; }

        public EdgeConstraint(EdgeSides sides)
        {
            Sides = sides;
        }

        public bool Apply(WfcSolver solver, Random rng)
        {
            if (Sides == EdgeSides.None) return true;

            OutputGrid grid = solver.Grid;
            PatternSet patterns = solver.Patterns;

            for (int cell = 0; cell < grid.Count; cell++)
            {
                EdgeSides required = EdgesOfCell(grid, cell) & Sides;
                if (required == EdgeSides.None) continue;

                for (int t = 0; t < patterns.Count; t++)
                    if (solver.IsPossible(cell, t) && (patterns.GetInputEdges(t) & required) != required)
                        solver.BanDeferred(cell, t);
            }
            return solver.PropagatePending();
        }

        private static EdgeSides EdgesOfCell(OutputGrid grid, int cell)
        {
            int x = grid.CellX(cell), y = grid.CellY(cell);
            EdgeSides sides = EdgeSides.None;
            if (y == 0) sides |= EdgeSides.Bottom;
            if (y == grid.CellsY - 1) sides |= EdgeSides.Top;
            if (x == 0) sides |= EdgeSides.Left;
            if (x == grid.CellsX - 1) sides |= EdgeSides.Right;
            return sides;
        }
    }
}
