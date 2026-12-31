using System;
using ProceduralGen.Wfc.Core;
using UnityEngine;

namespace ProceduralGen.Wfc
{
    // Make sure all walkable colors form connected playable area
    [Serializable]
    public sealed class ConnectivitySettings
    {
        [Tooltip("None: only report. RetryUntilConnected: generate again with new seeds. " +
                 "RemoveIslands: fill every area not connected to the biggest one. " +
                 "BridgeIslands: regenerate corridors with WFC to connect islands, fill the rest.")]
        public ConnectivityMode mode = ConnectivityMode.None;

        [Tooltip("Off: removed islands are filled with the most common non-walkable colour (usually the wall).")]
        public bool customFillColour;

        [Tooltip("Colour used to fill removed islands. Must be a non-walkable colour of the input.")]
        public Color32 fillColour = new Color32(0, 0, 0, 255);

        [Tooltip("RetryUntilConnected: how many extra generations to try.")]
        [Min(1)] public int maxRetries = 10;

        [Tooltip("BridgeIslands: most corridors to build.")]
        [Min(1)] public int maxBridges = 32;

        [Tooltip("BridgeIslands: how many cells around a corridor are regenerated. Bigger = more natural corridors, slower.")]
        [Range(0, 8)] public int repairRadius = 2;

        [Tooltip("BridgeIslands: islands smaller than this many pixels are filled instead of connected.")]
        [Min(1)] public int minBridgeSize = 4;

        public ConnectivityOptions ToOptions(int[] palette, bool[] walkable)
        {
            int fill = -1;
            if (customFillColour)
            {
                fill = PaletteRules.IndexOf(palette, fillColour);
                if (fill < 0) throw new ArgumentException($"Connectivity fill colour {PaletteRules.Describe(fillColour)} is not in the input image.");
            }

            return new ConnectivityOptions
            {
                Mode = mode,
                Walkable = walkable,
                FillColour = fill,
                MaxRetries = maxRetries,
                MaxBridges = maxBridges,
                RepairRadius = repairRadius,
                MinBridgeSize = minBridgeSize,
            };
        }
    }
}
