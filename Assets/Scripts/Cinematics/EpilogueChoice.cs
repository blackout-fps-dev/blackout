using System;
using UnityEngine;

namespace Blackout.Cinematics
{
    /// <summary>
    /// The campaign's ending: three closing beats, and one decision the player makes.
    ///
    /// The decision is explicit: one moment, at the end of the last scene, when the choice is actually
    /// a choice and not a hidden flag built out of things he did hours earlier. Mohamed settled both
    /// halves of it on 15 December: the player picks the ending in the last scene, and each ending is a
    /// different scene. The question is asked by a beat in the last frame stage (see the campaign's
    /// ending section), the three labels are the campaign's words, and this file only holds the answer
    /// and plays the ending that belongs to it.
    ///
    /// The chooser is on by default now that the decision has been made. The switch stays so a build
    /// that must not ask can turn it off without editing this file.
    /// </summary>
    public static class EpilogueChoice
    {
        /// the saved answer: 0 = not made yet, 1 = A, 2 = B, 3 = C
        public const string PrefChoice = "bl_epilogue_choice";
        /// the switch that lets the game ask at all. Off unless it is set on purpose.
        public const string PrefEnabled = "bl_epilogue_chooser";

        public static bool ChooserEnabled
        {
            // on unless a build turns it off: the ending is the player's to choose, by decision
            get { return PlayerPrefs.GetInt(PrefEnabled, 1) == 1; }
        }

        public static int Choice
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(PrefChoice, 0), 0, 3); }
        }

        public static bool Chosen { get { return Choice > 0; } }

        /// the key the epilogue JSON uses for the saved choice
        public static string Key
        {
            get
            {
                switch (Choice)
                {
                    case 1: return "A";
                    case 2: return "B";
                    case 3: return "C";
                    default: return string.Empty;
                }
            }
        }

        /// turns the chooser on or off. Only a build that is meant to ask calls this.
        public static void EnableChooser(bool on)
        {
            PlayerPrefs.SetInt(PrefEnabled, on ? 1 : 0);
            PlayerPrefs.Save();
            Debug.Log("[EPILOGUE] chooser " + (on ? "on" : "off"));
        }

        /// the player's answer, recorded once. Returns false when the chooser is not enabled.
        public static bool Choose(int choice)
        {
            if (!ChooserEnabled)
            {
                Debug.LogWarning("[EPILOGUE] refused a choice: the chooser is off");
                return false;
            }
            if (choice < 1 || choice > 3)
            {
                Debug.LogWarning("[EPILOGUE] refused a choice of " + choice + ": only 1, 2 or 3 exist");
                return false;
            }
            if (Chosen)
            {
                // the first answer stands: the ending is not something to re-roll at the last second
                Debug.Log("[EPILOGUE] already chosen: " + Key + ", keeping it");
                return false;
            }
            PlayerPrefs.SetInt(PrefChoice, choice);
            PlayerPrefs.Save();
            Debug.Log("[EPILOGUE] chosen: " + Key);
            return true;
        }

        /// clears the answer, for a new campaign or for testing
        public static void Clear()
        {
            PlayerPrefs.DeleteKey(PrefChoice);
            PlayerPrefs.Save();
        }

        /// the three options, in the order the player sees them, taken from the epilogue file so the
        /// game never hardcodes them. Empty when the chooser is off or the file has no endings.
        public static string[] Options()
        {
            if (!ChooserEnabled) return new string[0];
            CutsceneData data = CutscenePlayer.Load("epilogue");
            if (data == null || data.endings == null || data.endings.Length == 0) return new string[0];
            var labels = new string[data.endings.Length];
            for (int i = 0; i < data.endings.Length; i++)
                labels[i] = data.endings[i] != null ? data.endings[i].label : "";
            return labels;
        }

        /// plays the closing beat that belongs to the saved choice. False when nothing was chosen.
        public static bool PlayChosen(Action onDone = null)
        {
            if (!Chosen)
            {
                Debug.Log("[EPILOGUE] nothing chosen, no closing beat");
                return false;
            }
            return CutscenePlayer.PlayEpilogueEnding(Key, onDone);
        }
    }
}
