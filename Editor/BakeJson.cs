// The <name>.json that Baker writes, read with JsonUtility: field names as in the json.
// new in C#, not in pixelfx
using System;

namespace PixelFx.Editor
{
    [Serializable]
    public class BakeJson
    {
        public const int SupportedFormat = 1;

        public int format;
        public string id;
        public string name;
        public int fps;
        public bool loop;
        public float duration;
        public int frameCount;
        public int[] canvas;
        public float[] origin;
        public string facing;
        public float pixelsPerUnit;
        public bool hasLight;
        public int[] sheet;
        public float hitAt;
        public BakeJsonAct act;
        public BakeJsonSprite[] sprites;
        public int[] timeline;

        /// <summary>The clip's length: frameCount / fps.</summary>
        public float clipLength => fps > 0 ? (float)frameCount / fps : 0f;
    }

    [Serializable]
    public class BakeJsonSprite
    {
        /// <summary>The sprite's rect in the sheet: x, y (from the bottom left), width, height, in pixels.</summary>
        public int[] rect;

        /// <summary>Normalized pivot; may lie outside the rect (the effect's origin needn't be inside this frame's pixels).</summary>
        public float[] pivot;
    }

    [Serializable]
    public class BakeJsonAct
    {
        public float windup;
        public float recovery;
        public bool onBody;
        public BakeJsonHit[] hits;
    }

    [Serializable]
    public class BakeJsonHit
    {
        public float t;
        public float freeze;
        public float shake;
        public float amp;
        public float push;
    }
}
