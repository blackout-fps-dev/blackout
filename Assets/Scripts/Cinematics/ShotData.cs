using System;

namespace Blackout.Cinematics
{
    [Serializable]
    public class AnchorData
    {
        public string name;
        public string where;
        // machine hints for placing the empty in the scene
        public string space;   // "indoor" | "outdoor"
        public string side;    // where the camera sits, e.g. "north east corner"
        public string faces;   // what the camera looks at, e.g. "the shop door"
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
        public string audioCue;      // cue IDs, comma separated, e.g. "AMB_CITY_NIGHT,SFX_FOOTSTEPS"
        public string audioDesc;     // the same cue in plain Arabic, for the mixer and the doc
        public string voKey;         // voice line id, empty when the shot has no line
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
        public string music;
        public AnchorData[] anchors;
        public ShotData[] shots;
        public ShotData[] moments;
    }
}
