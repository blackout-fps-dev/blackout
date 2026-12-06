using System.IO;
using UnityEditor.Android;
using UnityEngine;

// Two things Unity's own manifest step cannot do for this game.
//
// VIBRATE: the editor image ships no manifest template to copy, so the permission is added to the
// gradle manifest Unity generates, after Unity writes it and before gradle packs the APK.
//
// ICON: the launcher icons are generated into Assets/Plugins/Android/res (a legacy icon per density
// plus an adaptive icon for Android 8 and up), and the application tag is pointed at them here, so
// the home screen shows the helmet instead of Unity's default mark.
public class ManifestFix : IPostGenerateGradleAndroidProject
{
    public int callbackOrder { get { return 1; } }

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        try
        {
            string mf = Path.Combine(path, "src/main/AndroidManifest.xml");
            if (!File.Exists(mf)) { Debug.LogWarning("VIBRATE: no gradle manifest at " + mf); return; }
            string xml = File.ReadAllText(mf);

            if (xml.Contains("android.permission.VIBRATE"))
            {
                Debug.Log("VIBRATE: already in the gradle manifest");
            }
            else
            {
                int close = xml.LastIndexOf("</manifest>");
                if (close < 0) { Debug.LogWarning("VIBRATE: gradle manifest has no closing tag"); return; }
                xml = xml.Insert(close, "    <uses-permission android:name=\"android.permission.VIBRATE\" />\n");
                Debug.Log("VIBRATE: permission written into the gradle manifest at " + mf);
            }

            xml = PointIconAtHelmet(xml);
            File.WriteAllText(mf, xml);
        }
        catch (System.Exception e) { Debug.LogWarning("VIBRATE: gradle manifest step failed: " + e.Message); }
    }

    static string PointIconAtHelmet(string xml)
    {
        int ic = xml.IndexOf("android:icon=\"");
        if (ic < 0)
        {
            Debug.LogWarning("ICON: the application tag carries no android:icon to point at the helmet");
            return xml;
        }
        int q0 = xml.IndexOf('"', ic) + 1;
        int q1 = xml.IndexOf('"', q0);
        xml = xml.Substring(0, q0) + "@mipmap/ic_launcher" + xml.Substring(q1);

        int ri = xml.IndexOf("android:roundIcon=\"");
        if (ri >= 0)
        {
            int r0 = xml.IndexOf('"', ri) + 1;
            int r1 = xml.IndexOf('"', r0);
            xml = xml.Substring(0, r0) + "@mipmap/ic_launcher_round" + xml.Substring(r1);
        }
        else
        {
            int app = xml.IndexOf("<application");
            int close = xml.IndexOf('>', app < 0 ? 0 : app);
            if (close > 0) xml = xml.Insert(close, " android:roundIcon=\"@mipmap/ic_launcher_round\"");
        }
        Debug.Log("ICON: launcher and round icon point at the generated helmet set");
        return xml;
    }
}
