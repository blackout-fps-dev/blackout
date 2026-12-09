// BLACKOUT - editor: throw a quick test rig into the open scene so the destruction can be
// checked without art: ground, wall, three crates, a car, the pools and a click-to-shoot camera helper.
using UnityEditor;
using UnityEngine;

namespace Blackout.Destruction.EditorTools
{
    public static class BlackoutDestructionTestRig
    {
        [MenuItem("Blackout/Destruction/Create Test Rig In Scene")]
        public static void CreateRig()
        {
            EnsurePool<BlackoutDebrisPool>("Blackout_Debris");
            var decalPool = EnsurePool<BlackoutDecalPool>("Blackout_Decals");
            if (decalPool.impactSet == null)
                decalPool.impactSet = AssetDatabase.LoadAssetAtPath<BlackoutImpactSet>("Assets/Blackout/Destruction/ImpactSet.asset");

            var root = new GameObject("Blackout_DestructionTest");

            // ground + wall
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "TestGround";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localScale = new Vector3(40f, 1f, 40f);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            AddSurface(ground, SurfaceType.Concrete);

            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall";
            wall.transform.SetParent(root.transform, false);
            wall.transform.localScale = new Vector3(10f, 4f, 0.4f);
            wall.transform.localPosition = new Vector3(0f, 2f, 6f);
            AddSurface(wall, SurfaceType.Concrete);

            // crates
            var crateFragments = BuildBoxFragments("Assets/Blackout/Destruction/Fractured/Crate_FR.prefab");
            for (int i = 0; i < 3; i++)
            {
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "TestCrate_" + i;
                crate.transform.SetParent(root.transform, false);
                crate.transform.localScale = Vector3.one * 0.9f;
                crate.transform.localPosition = new Vector3(-2f + i * 2f, 0.45f, 2f);
                AddSurface(crate, SurfaceType.Wood);
                var hp = crate.AddComponent<BlackoutHealth>();
                hp.maxHealth = 60f;
                var fr = crate.AddComponent<BlackoutFracture>();
                fr.fragmentPrefab = crateFragments;
                fr.maxPieces = 8;
            }

            // car
            var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
            car.name = "TestCar";
            car.transform.SetParent(root.transform, false);
            car.transform.localScale = new Vector3(1.9f, 1.3f, 4.2f);
            car.transform.localPosition = new Vector3(4f, 0.65f, 0f);
            AddSurface(car, SurfaceType.Metal);
            var carHp = car.AddComponent<BlackoutHealth>();
            carHp.maxHealth = 220f;
            car.AddComponent<BlackoutVehicle>();

            // camera helper
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<BlackoutDebugShooter>() == null)
                cam.gameObject.AddComponent<BlackoutDebugShooter>();

            Undo.RegisterCreatedObjectUndo(root, "Create destruction test rig");
            Selection.activeGameObject = root;
            Debug.Log("[Blackout] test rig created. Press play, hold the left mouse button on a crate or the car.");
        }

        static T EnsurePool<T>(string name) where T : Component
        {
            var existing = Object.FindObjectOfType<T>();
            if (existing != null) return existing;
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            return go.AddComponent<T>();
        }

        static void AddSurface(GameObject go, SurfaceType type)
        {
            var s = go.AddComponent<BlackoutSurface>();
            s.surface = type;
        }

        static GameObject BuildBoxFragments(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;

            string dir = System.IO.Path.GetDirectoryName(path);
            if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);

            var root = new GameObject("Crate_FR");
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                    for (int z = 0; z < 2; z++)
                    {
                        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.DestroyImmediate(p.GetComponent<Collider>());
                        p.name = "piece_" + x + y + z;
                        p.transform.SetParent(root.transform, false);
                        p.transform.localScale = Vector3.one * 0.5f;
                        p.transform.localPosition = new Vector3(
                            x == 0 ? -0.25f : 0.25f,
                            y == 0 ? -0.25f : 0.25f,
                            z == 0 ? -0.25f : 0.25f);
                    }

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return prefab;
        }
    }
}
