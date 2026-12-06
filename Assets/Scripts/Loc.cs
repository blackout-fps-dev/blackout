using System.Collections.Generic;
using UnityEngine;

// Two languages, one strings file. Arabic is shaped here (letters joined into their presentation
// forms and the line reversed) because Unity's built-in text has no Arabic shaping of its own.
public static class Loc
{
    static Dictionary<string, string> en = new Dictionary<string, string>();
    static Dictionary<string, string> ar = new Dictionary<string, string>();
    static bool loaded;

    public static bool Arabic { get { return FpsSettings.language == 1; } }

    public static void Load()
    {
        if (loaded) return; loaded = true;
        var ta = Resources.Load<TextAsset>("strings");
        if (ta == null) { Debug.LogWarning("LOC: strings file missing"); return; }
        foreach (var raw in ta.text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0 || line.StartsWith("#")) continue;
            var p = line.Split('\t');
            if (p.Length < 3) continue;
            en[p[0]] = p[1];
            ar[p[0]] = p[2];
        }
    }

    public static string T(string key)
    {
        Load();
        string v;
        if (Arabic) { if (ar.TryGetValue(key, out v) && v.Length > 0) return Shape(v); }
        if (en.TryGetValue(key, out v) && v.Length > 0) return v;
        return key;
    }

    // ---------------------------------------------------------------- Arabic shaping
    // (isolated, final, initial, medial) presentation forms for each letter
    static readonly int[][] Forms = {
        new[]{0x0621,0xFE80,0,0,0},
        new[]{0x0622,0xFE81,0xFE82,0,0},
        new[]{0x0623,0xFE83,0xFE84,0,0},
        new[]{0x0624,0xFE85,0xFE86,0,0},
        new[]{0x0625,0xFE87,0xFE88,0,0},
        new[]{0x0626,0xFE89,0xFE8A,0xFE8B,0xFE8C},
        new[]{0x0627,0xFE8D,0xFE8E,0,0},
        new[]{0x0628,0xFE8F,0xFE90,0xFE91,0xFE92},
        new[]{0x0629,0xFE93,0xFE94,0,0},
        new[]{0x062A,0xFE95,0xFE96,0xFE97,0xFE98},
        new[]{0x062B,0xFE99,0xFE9A,0xFE9B,0xFE9C},
        new[]{0x062C,0xFE9D,0xFE9E,0xFE9F,0xFEA0},
        new[]{0x062D,0xFEA1,0xFEA2,0xFEA3,0xFEA4},
        new[]{0x062E,0xFEA5,0xFEA6,0xFEA7,0xFEA8},
        new[]{0x062F,0xFEA9,0xFEAA,0,0},
        new[]{0x0630,0xFEAB,0xFEAC,0,0},
        new[]{0x0631,0xFEAD,0xFEAE,0,0},
        new[]{0x0632,0xFEAF,0xFEB0,0,0},
        new[]{0x0633,0xFEB1,0xFEB2,0xFEB3,0xFEB4},
        new[]{0x0634,0xFEB5,0xFEB6,0xFEB7,0xFEB8},
        new[]{0x0635,0xFEB9,0xFEBA,0xFEBB,0xFEBC},
        new[]{0x0636,0xFEBD,0xFEBE,0xFEBF,0xFEC0},
        new[]{0x0637,0xFEC1,0xFEC2,0xFEC3,0xFEC4},
        new[]{0x0638,0xFEC5,0xFEC6,0xFEC7,0xFEC8},
        new[]{0x0639,0xFEC9,0xFECA,0xFECB,0xFECC},
        new[]{0x063A,0xFECD,0xFECE,0xFECF,0xFED0},
        new[]{0x0641,0xFED1,0xFED2,0xFED3,0xFED4},
        new[]{0x0642,0xFED5,0xFED6,0xFED7,0xFED8},
        new[]{0x0643,0xFED9,0xFEDA,0xFEDB,0xFEDC},
        new[]{0x0644,0xFEDD,0xFEDE,0xFEDF,0xFEE0},
        new[]{0x0645,0xFEE1,0xFEE2,0xFEE3,0xFEE4},
        new[]{0x0646,0xFEE5,0xFEE6,0xFEE7,0xFEE8},
        new[]{0x0647,0xFEE9,0xFEEA,0xFEEB,0xFEEC},
        new[]{0x0648,0xFEED,0xFEEE,0,0},
        new[]{0x0649,0xFEEF,0xFEF0,0,0},
        new[]{0x064A,0xFEF1,0xFEF2,0xFEF3,0xFEF4}
    };

    static int FormIndex(char c)
    {
        for (int i = 0; i < Forms.Length; i++) if (Forms[i][0] == c) return i;
        return -1;
    }

    // letters that do not connect to the letter that follows them
    static bool NonJoining(char c)
    {
        return c == 0x0621 || c == 0x0622 || c == 0x0623 || c == 0x0624 || c == 0x0625 ||
               c == 0x0627 || c == 0x062F || c == 0x0630 || c == 0x0631 || c == 0x0632 ||
               c == 0x0648 || c == 0x0629 || c == 0x0649;
    }

    static bool IsArabicLetter(char c) { return c >= 0x0621 && c <= 0x064A; }
    static bool IsMark(char c) { return (c >= 0x064B && c <= 0x0652) || c == 0x0640 || c == 0x0670; }

    public static string Shape(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var outp = new List<char>(s.Length + 8);
        char lastBase = '\0';
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            // lam + alef becomes a single ligature
            if (c == 0x0644 && i + 1 < s.Length)
            {
                char n = s[i + 1];
                int lig = 0;
                if (n == 0x0627) lig = 0xFEFB;
                else if (n == 0x0622) lig = 0xFEF5;
                else if (n == 0x0623) lig = 0xFEF7;
                else if (n == 0x0625) lig = 0xFEF9;
                if (lig != 0)
                {
                    bool prevJoin = lastBase != '\0' && !NonJoining(lastBase);
                    outp.Add((char)(lig + (prevJoin ? 1 : 0)));
                    i++; lastBase = '\0';
                    continue;
                }
            }
            if (!IsArabicLetter(c)) { if (!IsMark(c)) lastBase = '\0'; outp.Add(c); continue; }
            int fi = FormIndex(c);
            if (fi < 0) { outp.Add(c); continue; }
            // does the previous letter connect forward into this one?
            bool joinPrev = lastBase != '\0' && !NonJoining(lastBase);
            // does this letter connect forward to the next one?
            int j = i + 1; while (j < s.Length && IsMark(s[j])) j++;
            bool joinNext = j < s.Length && IsArabicLetter(s[j]) && !NonJoining(c) && !(c == 0x0644 && j == i + 1 && (s[j] == 0x0627 || s[j] == 0x0622 || s[j] == 0x0623 || s[j] == 0x0625));
            int form;
            if (joinPrev && joinNext) form = Forms[fi][4] != 0 ? Forms[fi][4] : Forms[fi][2];
            else if (joinPrev) form = Forms[fi][2];
            else if (joinNext) form = Forms[fi][3];
            else form = Forms[fi][1];
            if (form == 0) form = Forms[fi][1];
            outp.Add((char)form);
            lastBase = c;
        }
        // right to left: reverse, but keep latin runs and numbers readable
        outp.Reverse();
        var sb = new System.Text.StringBuilder(outp.Count);
        int a = 0;
        while (a < outp.Count)
        {
            if (outp[a] < 0x0590 || (outp[a] > 0x06FF && outp[a] < 0xFB50))
            {
                int b = a;
                while (b < outp.Count && (outp[b] < 0x0590 || (outp[b] > 0x06FF && outp[b] < 0xFB50))) b++;
                for (int k = b - 1; k >= a; k--) sb.Append(outp[k]);
                a = b;
            }
            else sb.Append(outp[a++]);
        }
        return sb.ToString();
    }

    // Short interface words and settings labels. English is the key, so a missing entry
    // simply stays English instead of showing a key name.
    static readonly Dictionary<string, string> toks = new Dictionary<string, string>
    {
        {"OFF","مطفي"},{"ON","شغال"},{"LOW","منخفض"},{"MEDIUM","متوسط"},{"HIGH","عالي"},{"ULTRA","فائق"},
        {"EASY","سهل"},{"NORMAL","عادي"},{"HARD","صعب"},{"SMALL","صغير"},{"LARGE","كبير"},
        {"RIGHT HAND","يمين"},{"LEFT HAND","شمال"},{"PERF","أداء"},{"BALANCED","متوازن"},{"BATTERY","بطارية"},
        {"AUTO","تلقائي"},{"PROTAN","أحمر"},{"DEUTAN","أخضر"},{"TRITAN","أزرق"},{"SAME AS GAME","زي اللعبة"},
        {"ENGLISH","إنجليزي"},{"ARABIC","عربي"},{"DOT","نقطة"},{"CROSS","صليب"},{"DYNAMIC","متحرك"},{"custom","مخصص"},
        {"CONTROLS","تحكم"},{"VIDEO","فيديو"},{"AUDIO","صوت"},{"GAMEPLAY","لعب"},{"ACCESS","وصول"},{"LANGUAGE","اللغة"},
        {"LOOK SENSITIVITY","حساسية النظر"},{"ADS SENSITIVITY","حساسية التصويب"},{"TOUCH SENSITIVITY","حساسية اللمس"},
        {"INVERT VERTICAL LOOK","عكس المحور الرأسي"},{"BUTTON SIZE","حجم الأزرار"},{"BUTTON SIDE","جهة الأزرار"},
        {"BUTTON POSITION  X","موضع الأزرار أفقياً"},{"BUTTON POSITION  Y","موضع الأزرار رأسياً"},
        {"AUTO AIM","تصويب تلقائي"},{"VIBRATION","اهتزاز الجهاز"},
        {"QUALITY PRESET","جودة الرسم"},{"PERFORMANCE MODE","نمط الأداء"},{"BRIGHTNESS","السطوع"},
        {"VIEW DISTANCE","مدى الرؤية"},{"SHOW FPS COUNTER","عدّاد الإطارات"},{"FRAME RATE","معدل الإطارات"},
        {"RESOLUTION SCALE","دقة العرض"},{"SHADOWS","الظلال"},{"ANTI-ALIASING","تنعيم الحواف"},
        {"VIGNETTE + HIT EFFECTS","تأثير الإصابة"},{"YOUR PHONE","جهازك"},{"PERFORMANCE TEST","اختبار الأداء"},
        {"MASTER","الصوت العام"},{"EFFECTS","المؤثرات"},{"MUSIC","الموسيقى"},{"VOICE","الأصوات"},{"FOOTSTEPS","الخطوات"},
        {"DIFFICULTY","الصعوبة"},{"BLOOD","الدم"},{"SCREEN SHAKE","اهتزاز الشاشة"},{"HIT DIRECTION","اتجاه الإصابة"},
        {"HUD SIZE","حجم الواجهة"},{"MINIMAP SIZE","حجم الخريطة"},{"CROSSHAIR","المؤشر"},
        {"COLOUR BLIND MODE","وضع عمى الألوان"},{"FONT SIZE","حجم الخط"},{"INTERFACE CONTRAST","تباين الواجهة"},
        {"SUBTITLES","الترجمة"},{"SUBTITLE LANGUAGE","لغة الترجمة"},{"RESET TO DEFAULTS","إعادة الضبط"},
        {"RUN 8 SECOND TEST","اختبار ٨ ثوان"},{"BLOOM","توهج الإضاءة"},{"COLOR GRADE","تدريج الألوان"},{"measuring...","بيقس..."},{"avg","متوسط"},{"lowest","أقل"}
    };

    public static string L(string en)
    {
        if (!Arabic) return en;
        string v;
        return toks.TryGetValue(en, out v) ? Shape(v) : en;
    }
}
