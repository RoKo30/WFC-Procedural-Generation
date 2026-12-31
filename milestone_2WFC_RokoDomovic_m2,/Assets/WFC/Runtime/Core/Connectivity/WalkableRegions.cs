using System;
using System.Collections.Generic;

namespace ProceduralGen.Wfc.Core
{
    // Splits the walkable pixels of an image into connected regions (4-neighbour flood fill)
    public sealed class WalkableRegions
    {
        public int Width { get; }
        public int Height { get; }
        public int[] Labels { get; }
        public int[] Sizes { get; }
        public int Count => Sizes.Length;
        public int Largest { get; }
        public int WalkablePixels { get; }
        public int UnreachablePixels => Largest < 0 ? 0 : WalkablePixels - Sizes[Largest];
        public bool IsConnected => Count <= 1;

        private WalkableRegions(int width, int height, int[] labels, int[] sizes, int walkable)
        {
            Width = width;
            Height = height;
            Labels = labels;
            Sizes = sizes;
            WalkablePixels = walkable;
            Largest = -1;
            for (int i = 0; i < sizes.Length; i++)
                if (Largest < 0 || sizes[i] > sizes[Largest]) Largest = i;
        }

        public static WalkableRegions Find(int[] pixels, int width, int height, bool[] walkable)
        {
            if (pixels.Length != width * height) throw new ArgumentException("Pixel array has the wrong size.");

            var labels = new int[pixels.Length];
            for (int i = 0; i < labels.Length; i++) labels[i] = -1;

            var sizes = new List<int>();
            var queue = new Queue<int>();
            int walkableCount = 0;

            for (int start = 0; start < pixels.Length; start++)
            {
                if (labels[start] >= 0 || !walkable[pixels[start]]) continue;

                int id = sizes.Count;
                int size = 0;
                labels[start] = id;
                queue.Enqueue(start);

                while (queue.Count > 0)
                {
                    int p = queue.Dequeue();
                    size++;
                    int x = p % width, y = p / width;
                    for (int d = 0; d < Directions.Count; d++)
                    {
                        int nx = x + Directions.DX[d], ny = y + Directions.DY[d];
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                        int q = nx + ny * width;
                        if (labels[q] >= 0 || !walkable[pixels[q]]) continue;
                        labels[q] = id;
                        queue.Enqueue(q);
                    }
                }
                sizes.Add(size);
                walkableCount += size;
            }

            return new WalkableRegions(width, height, labels, sizes.ToArray(), walkableCount);
        }
    }
}
