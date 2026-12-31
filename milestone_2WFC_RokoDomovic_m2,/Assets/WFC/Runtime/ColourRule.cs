using System;
using UnityEngine;

namespace ProceduralGen.Wfc
{
    // Per color settings of the input palette: how much to favor the color, and whether it is walkable
    [Serializable]
    public sealed class ColourRule
    {
        public Color32 colour = new Color32(255, 255, 255, 255);

        [Tooltip("Weight multiplier for patterns containing this colour. 1 = unchanged, 2 = more of it, 0.5 = less of it.")]
        [Min(0f)] public float weight = 1f;

        [Tooltip("The player can stand on this colour (floor, door, road...). Used by the connectivity check.")]
        public bool walkable;
    }
}
