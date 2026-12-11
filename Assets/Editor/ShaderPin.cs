using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// A SHADER THAT IS ONLY EVER REACHED THROUGH Shader.Find IS NOT REFERENCED BY ANY ASSET, so the build is free
// to strip it. The viewmodel then draws with a missing shader, which on the phone is the white arms and the
// invisible rifle. The same cause has a second effect: even when the shader survives, the keyword variant the
// code turns on at runtime (_NORMALMAP, _EMISSION) may not have been compiled into the build.
//
// Always Included Shaders fixes both, because a shader in that list is compiled with all of its variants.
// This is that list, edited through the API at build time rather than by hand, for one reason: this repo does
// not carry ProjectSettings/GraphicsSettings.asset (only ProjectVersion.txt and EditorBuildSettings.asset are
// in it), so the build machine generates that file with its own defaults, and a hand-written partial copy for
// one specific Unity version is a project whose settings may fail to load at all. The API reads whatever the
// machine generated and appends to it, and the line below prints what the list really contains afterwards.
public static class ShaderPin
{
    // the same order ViewShader() tries them in: Standard first, then what a phone build can be relied on
    static readonly string[] Pin =
    {
        "Standard", "Legacy Shaders/Diffuse", "Mobile/Diffuse", "Unlit/Texture", "Sprites/Default",
        // the weapon models come in through glTFast at runtime, and glTFast builds its materials on these by
        // name: a shader only reached that way is exactly the one a build may strip
        "glTF/PbrMetallicRoughness", "glTF/PbrSpecularGlossiness", "glTF/Unlit"
    };

    public static void Run()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (objs == null || objs.Length == 0) { Debug.LogWarning("SHADERPIN: GraphicsSettings.asset did not load"); return; }
        var so = new SerializedObject(objs[0]);
        var list = so.FindProperty("m_AlwaysIncludedShaders");
        if (list == null || !list.isArray) { Debug.LogWarning("SHADERPIN: m_AlwaysIncludedShaders not found on GraphicsSettings"); return; }

        var before = new List<string>();
        for (int i = 0; i < list.arraySize; i++)
        {
            var s = list.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (s != null) before.Add(s.name);
        }

        int added = 0;
        foreach (var name in Pin)
        {
            var sh = Shader.Find(name);
            if (sh == null) { Debug.Log("SHADERPIN: not in this build, not pinned: " + name); continue; }
            if (before.Contains(sh.name)) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = sh;
            before.Add(sh.name);
            added++;
        }
        if (added > 0) so.ApplyModifiedProperties();

        // read the list back out of the serialized object, because the point of the line is what the build
        // will actually carry, not what this method intended to add
        var after = new List<string>();
        for (int i = 0; i < list.arraySize; i++)
        {
            var s = list.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (s != null) after.Add(s.name);
        }
        Debug.Log("SHADERPIN: added " + added + ", always included now " + after.Count + ": " + string.Join(", ", after.ToArray()));

        // and the one question the list cannot answer: will the device run it
        var std = Shader.Find("Standard");
        Debug.Log("SHADERPIN: Standard " + (std == null ? "MISSING" : "present, isSupported " + std.isSupported));
    }
}
