// BLACKOUT - editor: quick test rig so the destruction can be checked without art.
// Ground, wall, a barrier, a door, three crates and a car, all using the shard sets from Resources.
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

            // concrete barrier 2.00 x 0.90 x 0.45
            var barrier = GameObject.CreatePrimitive(PrimitiveType.Cube);
            barrier.name = "TestBarrier";
            barrier.transform.SetParent(root.transform, false);
            barrier.transform.localScale = new Vector3(2.0f, 0.9f, 0.45f);
            barrier.transform.localPosition = new Vector3(-3.2f, 0.45f, 1.5f);
            AddSurface(barrier, SurfaceType.Concrete);
            MakeBreakable(barrier, "Blackout/Shards/Barrier", 140f);

            // wooden door 1.00 x 2.10 x 0.06
            var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
            door.name = "TestDoor";
            door.transform.SetParent(root.transform, false);
            door.transform.localScale = new Vector3(1.0f, 2.1f, 0.06f);
            door.transform.localPosition = new Vector3(3.4f, 1.05f, 2.4f);
            door.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            AddSurface(door, SurfaceType.Wood);
            MakeBreakable(door, "Blackout/Shards/Door", 70f);

            // crates 0.90 x 0.90 x 0.90
            for (int i = 0; i < 3; i++)
            {
                var crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crate.name = "TestCrate_" + i;
                crate.transform.SetParent(root.transform, false);
                crate.transform.localScale = Vector3.one * 0.9f;
                crate.transform.localPosition = new Vector3(-1.2f + i * 1.3f, 0.45f, 3.0f);
                AddSurface(crate, SurfaceType.Wood);
                MakeBreakable(crate, "Blackout/Shards/Crate", 60f);
            }

            // car
            var car = GameObject.CreatePrimitive(PrimitiveType.Cube);
            car.name = "TestCar";
            car.transform.SetParent(root.transform, false);
            car.transform.localScale = new Vector3(1.9f, 1.3f, 4.2f);
            car.transform.localPosition = new Vector3(4.5f, 0.65f, -0.5f);
            AddSurface(car, SurfaceType.Metal);
            var carHp = car.AddComponent<BlackoutHealth>();
            carHp.maxHealth = 220f;
            car.AddComponent<BlackoutVehicle>();

            var cam = Camera.main;
            if (cam != null && cam.GetComponent<BlackoutDebugShooter>() == null)
                cam.gameObject.AddComponent<BlackoutDebugShooter>();

            Undo.RegisterCreatedObjectUndo(root, "Create destruction test rig");
            Selection.activeGameObject = root;
            Debug.Log("[Blackout] test rig created. Press play, hold the left mouse button on a crate, the door, the barrier or the car.");
        }

        static void MakeBreakable(GameObject go, string shardFolder, float health)
        {
            var hp = go.AddComponent<BlackoutHealth>();
            hp.maxHealth = health;
            var fr = go.AddComponent<BlackoutFracture>();
            fr.shardResourceFolder = shardFolder;
            fr.shardsPerBreak = 6;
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
    }
}
