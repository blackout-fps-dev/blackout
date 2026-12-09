// The soldier FBX ships split normals on the head, so the face shaded as triangular patches and
// read as bruising in a close-up. Importing the model with calculated normals at a 60 degree
// smoothing angle gives one continuous face; the angle keeps the helmet and vest edges hard.
using UnityEditor;

public class SoldierModelImport : AssetPostprocessor
{
    private const string Target = "Models/Soldier/soldier.fbx";

    void OnPreprocessModel()
    {
        string path = assetPath.Replace('\\', '/');
        if (!path.EndsWith(Target, System.StringComparison.OrdinalIgnoreCase)) return;

        ModelImporter mi = (ModelImporter)assetImporter;
        mi.importNormals = ModelImporterNormals.Calculate;
        mi.normalSmoothingAngle = 60f;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
    }
}
