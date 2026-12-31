using System;

namespace ProceduralGen.Wfc.Core
{
    // Visits cells in a fixed order decided at the start of each attempt
    // Scanline: row by row from the bottom left 
    // Random: a seeded random of all cells
    public sealed class OrderedSelector : ICellSelector
    {
        private readonly bool _random;
        private WfcSolver _solver;
        private int[] _order;
        private int _next;

        public OrderedSelector(bool random)
        {
            _random = random;
        }

        public void Begin(WfcSolver solver, int startCell, Random rng)
        {
            _solver = solver;
            _next = 0;
            int count = solver.Grid.Count;
            _order = new int[count];
            for (int i = 0; i < count; i++) _order[i] = i;

            if (!_random) return;
            for (int i = count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
        }

        public int NextCell()
        {
            // Cells already decided by propagation are skipped
            for (; _next < _order.Length; _next++)
            {
                int cell = _order[_next];
                if (_solver.PossibleCount(cell) > 1) return cell;
            }
            return -1;
        }
    }
}
