// BLACKOUT - short rain that leaves puddles.
// One particle system (one draw call), built in code. Rain falls for a while,
// wets the ground, stops, the puddles stay and then fade. Nothing accumulates.
using UnityEngine;

namespace Blackout.Night
{
    public class BlackoutRain : MonoBehaviour
    {
        public Transform follow;
        [Tooltip("Seconds of rain")]
        public float rainSeconds = 40f;
        [Tooltip("Seconds of dry weather before the next burst")]
        public float drySeconds = 150f;
        [Tooltip("Seconds the puddles take to fade after the rain stops")]
        public float puddleFadeSeconds = 60f;
        public float wetRampSeconds = 2.5f;
        public float rainHeight = 13f;
        public float rainArea = 34f;

        public BlackoutPuddles puddles;

        ParticleSystem _ps;
        ParticleSystem.EmissionModule _em;
        enum State { Dry, Raining, Wetting, Fading }
        State _state = State.Dry;
        float _timer;

        void Start()
        {
            Build();
            if (puddles == null) puddles = GetComponent<BlackoutPuddles>();
            if (puddles != null) puddles.follow = follow;
            _state = State.Dry;
            _timer = drySeconds * 0.35f;
        }

        void Build()
        {
            GameObject go = new GameObject("RainParticles");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.1f;
            main.startSpeed = 17f;
            main.startSize = 0.02f;
            main.gravityModifier = 0.5f;
            main.maxParticles = Mathf.Max(64, BlackoutNightSettings.RainParticleRate * 2);

            ParticleSystem.ShapeModule shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(rainArea, 0.5f, rainArea);

            ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.055f;
            rend.lengthScale = 2.4f;
            rend.cameraVelocityScale = 0f;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            rend.sharedMaterial = BlackoutNightMaterials.RainStreak;
            rend.sortMode = ParticleSystemSortMode.None;

            _em = _ps.emission;
            _em.rateOverTime = 0f;
            _ps.Play();
        }

        void Update()
        {
            Vector3 at = follow != null ? follow.position : transform.position;
            if (_ps != null) _ps.transform.position = new Vector3(at.x, at.y + rainHeight, at.z);

            if (!BlackoutNightSettings.RainEnabled)
            {
                if (_state == State.Raining) StopRain();
                return;
            }

            _timer -= Time.deltaTime;
            switch (_state)
            {
                case State.Dry:
                    if (_timer <= 0f) StartRain();
                    break;

                case State.Raining:
                    if (_timer <= 0f) StopRain();
                    break;

                case State.Wetting:
                    {
                        float w = Mathf.Clamp01(1f - _timer / Mathf.Max(wetRampSeconds, 0.01f));
                        BlackoutWetGround.SetWetAll(w);
                        if (puddles != null) puddles.SetAlpha(w);
                        if (_timer <= 0f) { _state = State.Fading; _timer = puddleFadeSeconds; }
                    }
                    break;

                case State.Fading:
                    {
                        float k = Mathf.Clamp01(_timer / Mathf.Max(puddleFadeSeconds, 0.01f));
                        BlackoutWetGround.SetWetAll(k);
                        if (puddles != null) puddles.SetAlpha(k);
                        if (_timer <= 0f)
                        {
                            if (puddles != null) puddles.Clear();
                            _state = State.Dry;
                            _timer = drySeconds;
                        }
                    }
                    break;
            }
        }

        void StartRain()
        {
            _state = State.Raining;
            _timer = rainSeconds;
            _em.rateOverTime = BlackoutNightSettings.RainParticleRate;
            BlackoutWetGround.SetWetAll(0.35f);
        }

        void StopRain()
        {
            _em.rateOverTime = 0f;
            _state = State.Wetting;
            _timer = wetRampSeconds;
            if (puddles != null) { puddles.follow = follow; puddles.Spawn(); }
        }
    }
}
