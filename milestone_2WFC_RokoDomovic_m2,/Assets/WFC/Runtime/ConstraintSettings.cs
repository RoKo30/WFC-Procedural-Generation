using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProceduralGen.Wfc
{
    // A rectangle of the output forced to one color of the input palette
    [Serializable]
    public sealed class PaintedRegion
    {
        public bool enabled = true;

        [Tooltip("Area in output pixels, measured from the bottom-left corner.")]
        public RectInt area = new RectInt(0, 0, 8, 4);

        [Tooltip("Must be one of the input image's colours.")]
        public Color32 colour = new Color32(255, 255, 255, 255);
    }

    // Rules the solver must respect while generating
    [Serializable]
    public sealed class ConstraintSettings
    {
        [Tooltip("Output edges that must look like the same edges of the input. " +
                 "Bottom = the output's bottom row looks like the input's bottom row (e.g. ground under a skyline).")]
        public Core.EdgeSides matchInputEdges = Core.EdgeSides.None;

        [Tooltip("Rectangles of the output forced to a colour (e.g. a lake, a spawn room, a road).")]
        public List<PaintedRegion> paintedRegions = new List<PaintedRegion>();
    }
}
