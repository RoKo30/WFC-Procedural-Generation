using System;

namespace ProceduralGen.Wfc.Core
{
    // Fixes cells to patterns from an earlier result
    // cells marked -1 are left free to be generated again
    public sealed class KeepCellsConstraint : IWfcConstraint
    {
        private readonly int[] _cellPatterns;

        public KeepCellsConstraint(int[] cellPatterns)
        {
            _cellPatterns = cellPatterns ?? throw new ArgumentNullException(nameof(cellPatterns));
        }

        // Keep every cell of result except the ones marked free
        public static KeepCellsConstraint AllExcept(WfcResult result, bool[] freeCells)
        {
            var cells = (int[])result.CellPatterns.Clone();
            for (int c = 0; c < cells.Length; c++)
                if (freeCells[c]) cells[c] = -1;
            return new KeepCellsConstraint(cells);
        }

        public bool Apply(WfcSolver solver, Random rng)
        {
            if (_cellPatterns.Length != solver.Grid.Count)
                throw new ArgumentException("Kept cells were taken from an output of a different size.");

            int patternCount = solver.Patterns.Count;
            for (int cell = 0; cell < _cellPatterns.Length; cell++)
            {
                int keep = _cellPatterns[cell];
                if (keep < 0) continue;
                if (!solver.IsPossible(cell, keep)) return false;
                for (int t = 0; t < patternCount; t++)
                    if (t != keep) solver.BanDeferred(cell, t);
            }
            return solver.PropagatePending();
        }
    }
}
