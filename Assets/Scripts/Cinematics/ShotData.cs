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

    /// one impact on the frame: "at" seconds into the shot, "amp" in metres
    [Serializable]
    public class ShakeData
    {
        public float at;
        public float amp;
    }

    [Serializable]
    public class ShotData
    {
        public string id;
        public string name;          // short label for the shot list and the debug log
        public string move;
        public float duration = 5f;
        public string anchor;
        public string anchorTo;
        public float fovFrom = 50f;
        public float fovTo = 50f;
        public float height = 1.6f;

        // Battlefield-3 grammar fields
        public bool firstPerson;     // true: the camera is Karim's own eyes, no anchor used
        public float handheld;       // 0 = locked off, 0.02 = normal hand held drift
        public ShakeData[] shake;    // impacts keyed to seconds inside the shot
        public string light;         // the practical light that must be visible in the shot (Arabic note)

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

        // Anchor free framing, in metres, in the cutscene's own local frame: the position of
        // ~CinemaOrigin in the map, or the world origin when the map has none. A shot with an
        // anchor uses the anchor; these are the fallback that lets a cutscene play on a map whose
        // anchors are not placed yet, and they are how the cutscene is blocked out before a map exists.
        public float[] posFrom;
        public float[] posTo;
        public float[] lookAt;

        // a centred title card held over this shot, e.g. "MISSION 1  ·  THE NORTHERN FRONTIER"
        public string card;

        // this shot holds the frame after its own time runs out, until the line that plays over it
        // ends (CutscenePlayer.NotifyLineFinished) or the cutscene's tailMaxSeconds is used up.
        // The scene ends on the audio, never on the clock.
        public bool holdTail;

        // the line this shot says is NOT written here when these are set: they name a beat in
        // Resources/Story/stages.json, and the campaign script stays the only copy of it.
        // stage is the numeric id; stageKey is for a campaign that keys its stages by name (the
        // approved six chapters key them as "م١" and so on). Either one, never both.
        public int stage;
        public string stageKey;
        public int beat;
    }

    /// the chapter ending cinematic: closes on the bigger question
    [Serializable]
    public class EndingData
    {
        public string title;
        public string question;
        public ShotData[] shots;
    }

    /// one closing beat per campaign ending, inside epilogue.json
    [Serializable]
    public class EpilogueEnding
    {
        public string key;      // "A" | "B" | "C"
        public string label;
        public ShotData[] shots;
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
        // the sub-stage this cutscene opens, and the last of its beats it says itself, so the story
        // director does not say the same lines again when gameplay starts.
        public int stageId;
        public int beatsThrough;
        // how long the held last frame may wait for the voice to finish before it gives up. 0 = no hold.
        public float tailMaxSeconds;

        // BF-style sequences: the camera never leaves the player's eyes. walkSpeed is the speed the
        // game walks him at (0 = his own), and controlReturnSeconds is how long the handover back to
        // full control takes at the end, so there is no cut.
        public bool walkMode;
        public float walkSpeed;
        public float controlReturnSeconds = 1.2f;
        public AnchorData[] anchors;
        public ShotData[] shots;
        public ShotData[] moments;
        public EndingData ending;          // null on mode_hay
        public EpilogueEnding[] endings;   // only in epilogue.json
    }
}
