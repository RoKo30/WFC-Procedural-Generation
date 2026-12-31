using System;
using System.Collections.Generic;

namespace ProceduralGen.Wfc.Core
{
    // Make sure every walkable part of a finished output can be reached from every other part.
    public static class ConnectivityProcessor
    {
        private const int RepairTriesPerBridge = 3;

        public static ConnectivityReport Process(WfcSetup setup, WfcResult result, ConnectivityOptions options,
                                                 int seed, IReadOnlyList<IWfcConstraint> extraConstraints = null)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (options == null) throw new ArgumentNullException(nameof(options));

            var report = new ConnectivityReport { Result = result, Mode = options.Mode };
            if (options.Walkable == null || Array.IndexOf(options.Walkable, true) < 0)
            {
                options.Validate(result.Patterns.Palette.Length); // throws if a mode needs walkable colours
                return report;
            }
            options.Validate(result.Patterns.Palette.Length);

            WalkableRegions before = Find(result, options);
            report.Measured = true;
            report.RegionsBefore = before.Count;
            report.UnreachableBefore = before.UnreachablePixels;

            switch (options.Mode)
            {
                case ConnectivityMode.RetryUntilConnected:
                    result = Retry(setup, result, before, options, seed, extraConstraints, report);
                    break;
                case ConnectivityMode.RemoveIslands:
                    result = FillIslands(result, options, report);
                    break;
                case ConnectivityMode.BridgeIslands:
                    result = Bridge(setup, result, options, seed, report);
                    result = FillIslands(result, options, report);
                    break;
            }

            report.Result = result;
            report.RegionsAfter = Find(result, options).Count;
            return report;
        }

        public static WalkableRegions Find(WfcResult result, ConnectivityOptions options) =>
            WalkableRegions.Find(result.Pixels, result.Width, result.Height, options.Walkable);

        // ---------------------------------------------------------------- retry

        private static WfcResult Retry(WfcSetup setup, WfcResult result, WalkableRegions regions,
                                       ConnectivityOptions options, int seed,
                                       IReadOnlyList<IWfcConstraint> extraConstraints, ConnectivityReport report)
        {
            WfcResult best = result;
            int bestUnreachable = regions.UnreachablePixels;
            if (regions.IsConnected) return best;

            for (int i = 1; i <= options.MaxRetries; i++)
            {
                report.Retries++;
                WfcGeneration generation = setup.CreateGeneration(WfcGeneration.DeriveSeed(seed, 1000 + i), extraConstraints);
                if (generation.RunToCompletion() != GenerationState.Succeeded) continue;

                WfcResult candidate = WfcResult.FromSolver(generation.Solver);
                WalkableRegions candidateRegions = Find(candidate, options);
                if (candidateRegions.IsConnected) return candidate;
                if (candidateRegions.UnreachablePixels < bestUnreachable)
                {
                    best = candidate;
                    bestUnreachable = candidateRegions.UnreachablePixels;
                }
            }
            return best;
        }

        // ---------------------------------------------------------------- fill

        private static WfcResult FillIslands(WfcResult result, ConnectivityOptions options, ConnectivityReport report)
        {
            WalkableRegions regions = Find(result, options);
            if (regions.IsConnected) return result;

            int fill = options.FillColour >= 0 ? options.FillColour : MostCommonNonWalkable(result, options.Walkable);
            if (fill < 0) return result; // every color is walkable: nothing to fill with

            var pixels = (int[])result.Pixels.Clone();
            for (int p = 0; p < pixels.Length; p++)
            {
                int label = regions.Labels[p];
                if (label < 0 || label == regions.Largest) continue;
                pixels[p] = fill;
                report.PixelsFilled++;
            }
            report.IslandsFilled += regions.Count - 1;
            return result.WithEditedPixels(pixels);
        }

        private static int MostCommonNonWalkable(WfcResult result, bool[] walkable)
        {
            var counts = new int[walkable.Length];
            foreach (int c in result.Pixels) counts[c]++;

            int best = -1;
            for (int c = 0; c < counts.Length; c++)
                if (!walkable[c] && (best < 0 || counts[c] > counts[best])) best = c;
            return best;
        }

        // ---------------------------------------------------------------- bridge

        private static WfcResult Bridge(WfcSetup setup, WfcResult result, ConnectivityOptions options, int seed,
                                        ConnectivityReport report)
        {
            WfcResult current = result;
            var givenUp = new bool[result.Pixels.Length]; // pixels of islands failed to connect
            int repairCounter = 0;

            for (int bridge = 0; bridge < options.MaxBridges; bridge++)
            {
                WalkableRegions regions = Find(current, options);
                if (regions.IsConnected) break;

                bool[] eligible = EligibleTargets(regions, givenUp, options.MinBridgeSize);
                List<int> corridor = FindCorridor(regions, eligible);
                if (corridor == null) break;

                int target = regions.Labels[corridor[0]];
                bool connected = false;

                for (int attempt = 0; attempt < RepairTriesPerBridge && !connected; attempt++)
                {
                    repairCounter++;
                    var constraints = BuildRepairConstraints(current, corridor, options.RepairRadius + attempt, options.Walkable);
                    WfcGeneration generation = setup.CreateGeneration(WfcGeneration.DeriveSeed(seed, 5000 + repairCounter), constraints);
                    if (generation.RunToCompletion() != GenerationState.Succeeded) continue;

                    WfcResult candidate = WfcResult.FromSolver(generation.Solver);
                    if (Find(candidate, options).UnreachablePixels >= regions.UnreachablePixels) continue;

                    current = candidate;
                    report.Bridges++;
                    connected = true;
                }

                if (!connected)
                    for (int p = 0; p < givenUp.Length; p++)
                        if (regions.Labels[p] == target) givenUp[p] = true;
            }
            return current;
        }

        private static bool[] EligibleTargets(WalkableRegions regions, bool[] givenUp, int minSize)
        {
            var eligible = new bool[regions.Count];
            for (int id = 0; id < regions.Count; id++)
                eligible[id] = id != regions.Largest && regions.Sizes[id] >= minSize;

            for (int p = 0; p < givenUp.Length; p++)
                if (givenUp[p] && regions.Labels[p] >= 0) eligible[regions.Labels[p]] = false;
            return eligible;
        }

        // Shortest 4-neighbor pixel path from the main area to the nearest eligible island
        // Returns the path from the island back to the main area
        private static List<int> FindCorridor(WalkableRegions regions, bool[] eligible)
        {
            int width = regions.Width, height = regions.Height;
            int[] labels = regions.Labels;
            var previous = new int[labels.Length];
            for (int i = 0; i < previous.Length; i++) previous[i] = -2; // unvisited

            var queue = new Queue<int>();
            for (int p = 0; p < labels.Length; p++)
            {
                if (labels[p] != regions.Largest) continue;
                previous[p] = -1; // start
                queue.Enqueue(p);
            }

            while (queue.Count > 0)
            {
                int p = queue.Dequeue();
                int x = p % width, y = p / width;
                for (int d = 0; d < Directions.Count; d++)
                {
                    int nx = x + Directions.DX[d], ny = y + Directions.DY[d];
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                    int q = nx + ny * width;
                    if (previous[q] != -2) continue;
                    previous[q] = p;

                    int label = labels[q];
                    if (label >= 0 && eligible[label])
                    {
                        var path = new List<int>();
                        for (int at = q; at >= 0; at = previous[at]) path.Add(at);
                        return path;
                    }
                    queue.Enqueue(q);
                }
            }
            return null;
        }

        // Keep every cell except those near the corridor, require the corridor pixels to be walkable
        private static IWfcConstraint[] BuildRepairConstraints(WfcResult current, List<int> corridor, int radius, bool[] walkable)
        {
            OutputGrid grid = current.Grid;
            var touched = new bool[grid.Count];
            var covering = new List<CellPixel>();
            var corridorPixels = new PixelConstraint();

            foreach (int p in corridor)
            {
                int x = p % current.Width, y = p / current.Width;
                corridorPixels.Require(x, y, walkable);
                grid.CellsCoveringPixel(x, y, covering);
                foreach (CellPixel cp in covering) touched[cp.Cell] = true;
            }

            bool[] free = Dilate(grid, touched, radius);
            return new IWfcConstraint[] { KeepCellsConstraint.AllExcept(current, free), corridorPixels };
        }

        private static bool[] Dilate(OutputGrid grid, bool[] cells, int radius)
        {
            var result = new bool[cells.Length];
            for (int cell = 0; cell < cells.Length; cell++)
            {
                if (!cells[cell]) continue;
                int cx = grid.CellX(cell), cy = grid.CellY(cell);
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if (grid.Periodic)
                        {
                            x = (x % grid.CellsX + grid.CellsX) % grid.CellsX;
                            y = (y % grid.CellsY + grid.CellsY) % grid.CellsY;
                        }
                        else if (x < 0 || y < 0 || x >= grid.CellsX || y >= grid.CellsY) continue;
                        result[grid.CellIndex(x, y)] = true;
                    }
            }
            return result;
        }
    }
}
