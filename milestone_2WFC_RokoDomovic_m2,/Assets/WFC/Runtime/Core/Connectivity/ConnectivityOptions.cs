using System;

namespace ProceduralGen.Wfc.Core
{
    public enum ConnectivityMode
    {
        None,
        RetryUntilConnected,
        RemoveIslands,
        BridgeIslands,
    }

    public sealed class ConnectivityOptions
    {
        public ConnectivityMode Mode = ConnectivityMode.None;
        public bool[] Walkable;

        // -1 - most common non-walkable color of the output
        public int FillColour = -1;

        public int MaxRetries = 10;

        // BridgeIslands: most corridors to build, how many cells around a corridor are regenerated,
        // and islands smaller than this many pixels are filled instead of bridged
        public int MaxBridges = 32;
        public int RepairRadius = 2;
        public int MinBridgeSize = 4;

        public void Validate(int paletteSize)
        {
            if (Mode == ConnectivityMode.None) return;
            if (Walkable == null || Walkable.Length != paletteSize)
                throw new ArgumentException("Connectivity needs one walkable flag per palette colour.");
            if (Array.IndexOf(Walkable, true) < 0)
                throw new ArgumentException("Connectivity is enabled but no colour is marked walkable. Tick at least one colour in the Palette section.");
            if (FillColour >= paletteSize)
                throw new ArgumentException("Fill colour is not in the palette.");
            if (FillColour >= 0 && Walkable[FillColour])
                throw new ArgumentException("The fill colour must not be a walkable colour.");
        }
    }

    public sealed class ConnectivityReport
    {
        public WfcResult Result;
        public ConnectivityMode Mode;
        public bool Measured;            // false when no walkable colors were given
        public int RegionsBefore;
        public int RegionsAfter;
        public int UnreachableBefore;    // walkable pixels not reachable from the biggest area
        public int Retries;
        public int Bridges;
        public int IslandsFilled;
        public int PixelsFilled;

        public bool IsConnected => RegionsAfter <= 1;

        public string Describe()
        {
            if (!Measured) return "Connectivity: not checked (no walkable colours selected)";
            string state = IsConnected ? "connected" : $"{RegionsAfter} separate areas";
            string before = RegionsBefore == RegionsAfter ? "" : $" (was {RegionsBefore} areas, {UnreachableBefore} px unreachable)";
            string work = "";
            if (Retries > 0) work += $" · {Retries} retries";
            if (Bridges > 0) work += $" · {Bridges} corridors built";
            if (IslandsFilled > 0) work += $" · {IslandsFilled} islands filled ({PixelsFilled} px)";
            return $"Connectivity: {state}{before}{work}";
        }
    }
}
