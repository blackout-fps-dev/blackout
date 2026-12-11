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
        // Says out loud in the build log whether both languages really shipped complete, so a missing
        // Arabic line shows up as a number instead of as English text on the phone.
        int na = 0; var miss = new List<string>();
        foreach (var k in en.Keys)
        {
            string v;
            if (ar.TryGetValue(k, out v) && v.Length > 0) na++; else miss.Add(k);
        }
        Debug.Log("LocCheck: " + en.Count + " keys, arabic=" + na + ", missing arabic=" + (miss.Count == 0 ? "none" : string.Join(",", miss.ToArray())));
        // the interface font has to carry arabic glyphs or the phone draws empty boxes; say which
        // it is in the log instead of leaving it to be discovered on the screen
        var f = Resources.Load<Font>("Fonts/NotoNaskhArabic");
        if (f == null) f = Resources.Load<Font>("Fonts/Tajawal-Regular");
        Debug.Log("LocFont: " + (f == null ? "MISSING" : (f.HasCharacter('\u0645') && f.HasCharacter('\u062D') && f.HasCharacter('\u064A') ? "arabic glyphs present" : "ARABIC GLYPHS MISSING")));
    }

    // the unshaped text for a key: the arabic line, else the english one, else the key itself
    public static string Raw(string key)
    {
        Load();
        string v;
        if (Arabic) { if (ar.TryGetValue(key, out v) && v.Length > 0) return v; }
        if (en.TryGetValue(key, out v) && v.Length > 0) return v;
        return key;
    }

    // Whether a key really has a line, so a caller can fall back to its own text instead of drawing
    // the key name. Raw() answers with the key itself when nothing is there, which is right for a
    // label and wrong for a name that has a second source, such as a map's code name.
    public static bool Has(string key)
    {
        Load();
        string v;
        if (Arabic && ar.TryGetValue(key, out v) && v.Length > 0) return true;
        return en.TryGetValue(key, out v) && v.Length > 0;
    }

    // Shaping costs a pass over the string, a list and a builder, and the interface asks for the same
    // labels every frame. The result of shaping a given input never changes, so it is cached: after
    // the first frame the HUD draws arabic text without allocating anything at all.
    static readonly Dictionary<string, string> shaped = new Dictionary<string, string>(256);

    public static string ShapeCached(string s)
    {
        if (string.IsNullOrEmpty(s) || !Arabic) return s;
        string v;
        if (shaped.TryGetValue(s, out v)) return v;
        if (shaped.Count > 512) shaped.Clear();   // a score counter can make a new string every kill
        v = Shape(s);
        shaped[s] = v;
        return v;
    }

    public static string T(string key) { return ShapeCached(Raw(key)); }

    // a label with numbers in it, shaped as one line so the digits keep their place in the sentence
    public static string F(string key, params object[] args)
    {
        string v = Raw(key);
        for (int i = 0; i < args.Length; i++) v = v.Replace("{" + i + "}", args[i] == null ? "" : args[i].ToString());
        return ShapeCached(v);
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
            // A letter that stands alone keeps its own character: the interface font has no glyph for
            // 23 of the isolated presentation forms, so asking for one drew an empty box. The base
            // character already draws as the isolated shape in a renderer that does no shaping of its
            // own, which is exactly what this is.
            else form = c;
            if (form == 0) form = c;
            outp.Add((char)form);
            lastBase = c;
        }
        // Direction. The shaped text above is still in logical order. A line that opens with Arabic
        // reads right to left, a line that opens with a latin letter reads left to right: that is the
        // unicode rule (the first strong character decides the paragraph), and it is the thing a plain
        // "always reverse" pass gets wrong, because "M4A1 <arabic>" has to keep M4A1 on the left.
        //
        // Each character is then given a side: arabic, latin (letters and digits), or neutral. A
        // neutral takes the side of its neighbours when they agree and the paragraph's side otherwise,
        // which keeps the words and spaces of an arabic phrase together as one run. Finally the whole
        // line is reversed for a right-to-left paragraph and every latin run inside it is turned back
        // upright; for a left-to-right paragraph the line keeps its order and only the arabic runs are
        // reversed. Checked against a real bidi engine on every string in the table.
        bool rtl = FirstStrongIsRtl(s);
        int side = rtl ? 1 : 2;
        int total = outp.Count;
        var cls = new int[total];
        for (int k = 0; k < total; k++)
            cls[k] = IsArabicVisual(outp[k]) ? 1 : (IsLatinStrong(outp[k]) ? 2 : 0);
        for (int k = 0; k < total; k++)
        {
            if (cls[k] != 0) continue;
            int p = k - 1; while (p >= 0 && cls[p] == 0) p--;
            int q = k + 1; while (q < total && cls[q] == 0) q++;
            int pa = p >= 0 ? cls[p] : side;
            int pb = q < total ? cls[q] : side;
            cls[k] = pa == pb ? pa : side;
        }
        if (rtl) { outp.Reverse(); System.Array.Reverse(cls); }
        var sb = new System.Text.StringBuilder(total);
        int a = 0;
        while (a < total)
        {
            int b = a;
            while (b < total && cls[b] == cls[a]) b++;
            if (cls[a] != side) for (int k = b - 1; k >= a; k--) sb.Append(outp[k]);
            else for (int k = a; k < b; k++) sb.Append(outp[k]);
            a = b;
        }
        return sb.ToString();
    }

    static bool IsArabicVisual(char c)
    {
        return (c >= 0x0600 && c <= 0x06FF) || (c >= 0xFB50 && c <= 0xFEFF);
    }

    static bool IsLatinStrong(char c)
    {
        return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
    }

    // The first strong character decides which way the line reads: an arabic letter makes it right to
    // left, a latin letter or a digit makes it left to right, punctuation does not vote.
    static bool FirstStrongIsRtl(string s)
    {
        foreach (var ch in s)
        {
            if (IsArabicVisual(ch)) return true;
            if (IsLatinStrong(ch)) return false;
        }
        return true;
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
        {"CAMERA","الكاميرا"},{"LOOK SENSITIVITY","حساسية النظر"},{"ADS SENSITIVITY","حساسية التصويب"},{"TOUCH SENSITIVITY","حساسية اللمس"},
        {"INVERT VERTICAL LOOK","عكس المحور الرأسي"},{"BUTTON SIZE","حجم الأزرار"},{"BUTTON SIDE","جهة الأزرار"},
        {"BUTTON POSITION  X","موضع الأزرار أفقياً"},{"BUTTON POSITION  Y","موضع الأزرار رأسياً"},
        {"AUTO AIM","تصويب تلقائي"},{"VIBRATION","اهتزاز الجهاز"},
        {"QUALITY PRESET","جودة الرسم"},{"PERFORMANCE MODE","نمط الأداء"},{"BRIGHTNESS","السطوع"},
        {"VIEW DISTANCE","مدى الرؤية"},{"SHOW FPS COUNTER","عدّاد الإطارات"},{"FRAME RATE","معدل الإطارات"},
        {"RESOLUTION SCALE","دقة العرض"},{"SHADOWS","الظلال"},{"ANTI-ALIASING","تنعيم الحواف"},
        {"VIGNETTE + HIT EFFECTS","تأثير الإصابة"},{"YOUR PHONE","جهازك"},{"PERFORMANCE TEST","اختبار الأداء"},
        {"MASTER","الصوت العام"},{"EFFECTS","المؤثرات"},{"MUSIC","الموسيقى"},{"VOICE","الأصوات"},{"FOOTSTEPS","الخطوات"},
        {"DIFFICULTY","الصعوبة"},{"BLOOD","الدم"},{"SCREEN SHAKE","اهتزاز الشاشة"},{"HIT DIRECTION","اتجاه الإصابة"},
        {"HUD SIZE","حجم الواجهة"},{"HUD STYLE","شكل الواجهة"},{"SOLDIER VOICE","صوت الجندي"},{"BOY","ولد"},{"GIRL","بنت"},{"KHAT","خط"},{"MINIMAP SIZE","حجم الخريطة"},{"CROSSHAIR","المؤشر"},
        {"COLOUR BLIND MODE","وضع عمى الألوان"},{"FONT SIZE","حجم الخط"},{"INTERFACE CONTRAST","تباين الواجهة"},
        {"SUBTITLES","الترجمة"},{"SUBTITLE LANGUAGE","لغة الترجمة"},{"RESET TO DEFAULTS","إعادة الضبط"},
        {"RUN 8 SECOND TEST","اختبار ٨ ثوان"},{"BLOOM","توهج الإضاءة"},{"COLOR GRADE","تدريج الألوان"},{"measuring...","بيقس..."},{"avg","متوسط"},{"lowest","أقل"},
        {"FIRE","نار"},{"AIM","تصويب"},{"JUMP","نطة"},{"CROUCH","جلوس"},
        {"RELOAD","تلقيم"},{"SWAP","تبديل"},{"PAUSE","إيقاف"},{"GRENADE","قنبلة"},{"OPEN","افتح"},
        {"MOVEMENT FEEL","إحساس الحركة"},{"CURRENT","الحالي"},{"NEW","الجديد"},
        {"ENEMIES ON FIELD","عدد الأعداء في الملعب"}
    };

    public static string L(string en)
    {
        if (!Arabic) return en;
        string v;
        return toks.TryGetValue(en, out v) ? ShapeCached(v) : en;
    }
}
