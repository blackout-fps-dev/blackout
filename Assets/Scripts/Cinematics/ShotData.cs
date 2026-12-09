using System;

namespace Blackout.Cinematics
{
    [Serializable]
    public class AnchorData
    {
        public string name;
        public string where;
    }

    [Serializable]
    public class ShotData
    {
        public string id;
        public string move;
        public float duration = 5f;
        public string anchor;
        public string anchorTo;
        public float fovFrom = 50f;
        public float fovTo = 50f;
        public float height = 1.6f;
        public string line;
        public string lineEn;
        public string speaker;
        public string audioCue;
        public string note;
        public string trigger;
        public float slowMoScale;
        public float slowMoSeconds;
        public float[] offset;
    }

    [Serializable]
    public class CutsceneData
    {
        public string id;
        public string title;
        public string scene;
        public string seenKey;
        public bool skippable = true;
        public float skipDelay = 1.5f;
        public bool letterbox = true;
        public AnchorData[] anchors;
        public ShotData[] shots;
        public ShotData[] moments;
    }
}
