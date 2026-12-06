using System.IO;
using UnityEditor.Android;
using UnityEngine;

// Unity's own manifest template does not carry android.permission.VIBRATE, and the copy-the-template
// trick in BuildScript depends on a file path that this editor image does not have. The gradle build
// generates a real AndroidManifest.xml for the app, so the permission is added there instead, after
// Unity writes it and before gradle packs the APK.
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
            if (xml.Contains("android.permission.VIBRATE")) { Debug.Log("VIBRATE: already in the gradle manifest"); return; }
            int close = xml.LastIndexOf("</manifest>");
            if (close < 0) { Debug.LogWarning("VIBRATE: gradle manifest has no closing tag"); return; }
            xml = xml.Insert(close, "    <uses-permission android:name=\"android.permission.VIBRATE\" />\n");
            File.WriteAllText(mf, xml);
            Debug.Log("VIBRATE: permission written into the gradle manifest at " + mf);
        }
        catch (System.Exception e) { Debug.LogWarning("VIBRATE: gradle manifest step failed: " + e.Message); }
    }
}
