using System;

namespace Deadfire.DialogOverhaul
{
    public static class TextPixelGrid
    {
        // Distances are in reference-canvas units; only the final screen-space
        // displacement must be integral. Never round glyph widths or UVs.
        public static float AlignDistance(float distance, float scale)
        {
            if (scale <= 0 || Single.IsNaN(scale) || Single.IsInfinity(scale)) return distance;
            return (float)Math.Round(distance * scale) / scale;
        }
    }
}
