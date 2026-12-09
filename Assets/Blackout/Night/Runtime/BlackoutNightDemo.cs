// BLACKOUT - runtime demo so the night look can be checked without opening an
// editor scene: add this one component in the map builder and it wires the whole
// pass for a small street.
using UnityEngine;

namespace Blackout.Night
{
    public class BlackoutNightDemo : MonoBehaviour
    {
        public Transform player;
        public float streetWidth = 9f;
        public int lampPairs = 4;
        public float lampSpacing = 14f;

        void Start()
        {
            if (player == null)
            {
                GameObject p = GameObject.FindGameObjectWithTag("Player");
                if (p != null) player = p.transform;
            }

            BlackoutStreetLights lights = GetComponent<BlackoutStreetLights>();
            if (lights == null) lights = gameObject.AddComponent<BlackoutStreetLights>();
            lights.follow = player;
            for (int i = 0; i < lampPairs; i++)
            {
                float z = i * lampSpacing;
                lights.AddAnchor(new Vector3(-streetWidth * 0.5f + 0.4f, 5.4f, z), true, 15f, 1.0f);
                lights.AddAnchor(new Vector3(streetWidth * 0.5f - 0.4f, 5.4f, z + lampSpacing * 0.5f), true, 15f, 1.0f);
                lights.AddAnchor(new Vector3(-streetWidth * 0.5f + 0.2f, 2.6f, z + 3f), false, 7f, 0.6f);
            }

            BlackoutWindowGlow glow = GetComponent<BlackoutWindowGlow>();
            if (glow == null) glow = gameObject.AddComponent<BlackoutWindowGlow>();
            for (int i = 0; i < 10; i++)
            {
                float z = 2f + i * 5.5f;
                bool warm = (i % 3) != 0;
                glow.AddPatch(new Vector3(-streetWidth * 0.5f - 0.02f, 3.6f + (i % 2) * 3f, z),
                              new Vector3(0f, 90f, 0f), new Vector2(2.2f, 1.6f), warm, false);
                glow.AddPatch(new Vector3(streetWidth * 0.5f + 0.02f, 3.6f + (i % 2) * 3f, z + 1.6f),
                              new Vector3(0f, -90f, 0f), new Vector2(2.2f, 1.6f), !warm, false);
            }
            glow.AddPatch(new Vector3(streetWidth * 0.5f + 0.02f, 2.2f, 6f), new Vector3(0f, -90f, 0f),
                          new Vector2(3.4f, 2.2f), false, true);

            Camera cam = Camera.main;
            if (cam != null && cam.GetComponent<BlackoutSeaFog>() == null) cam.gameObject.AddComponent<BlackoutSeaFog>();
            if (GetComponent<BlackoutBreeze>() == null) gameObject.AddComponent<BlackoutBreeze>();
            if (GetComponent<BlackoutBloomLimiter>() == null) gameObject.AddComponent<BlackoutBloomLimiter>();
            if (GetComponent<BlackoutRain>() == null)
            {
                BlackoutPuddles pud = GetComponent<BlackoutPuddles>();
                if (pud == null) pud = gameObject.AddComponent<BlackoutPuddles>();
                BlackoutRain rain = gameObject.AddComponent<BlackoutRain>();
                rain.follow = player;
                rain.puddles = pud;
            }
        }
    }
}
