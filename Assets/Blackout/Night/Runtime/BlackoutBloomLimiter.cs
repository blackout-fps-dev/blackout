// BLACKOUT - keep bloom and glare deliberately small.
// Reads the Post Processing Stack v2 volume already in the scene and clamps its
// bloom per tier. Reflection only, so this file compiles whether or not PPSv2 is
// in the project, and it never edits an asset.
using System;
using System.Reflection;
using UnityEngine;

namespace Blackout.Night
{
    public class BlackoutBloomLimiter : MonoBehaviour
    {
        Type _bloomType;
        Type _volumeType;
        MethodInfo _tryGet;
        FieldInfo _intensity, _threshold, _diffusion, _softKnee, _fastMode, _anamorphic;

        void Start()
        {
            _bloomType = FindType("UnityEngine.Rendering.PostProcessing.Bloom");
            _volumeType = FindType("UnityEngine.Rendering.PostProcessing.PostProcessVolume");
            if (_bloomType == null || _volumeType == null)
            {
                Debug.Log("[BLACKOUT] Post Processing Stack v2 not found, bloom limiter idle");
                return;
            }

            _intensity = Field("intensity");
            _threshold = Field("threshold");
            _diffusion = Field("diffusion");
            _softKnee = Field("softKnee");
            _fastMode = Field("fastMode");
            _anamorphic = Field("anamorphic");

            Apply();
        }

        static Type FindType(string fullName)
        {
            Type t = Type.GetType(fullName + ", Unity.Postprocessing.Runtime");
            if (t != null) return t;
            Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < all.Length; i++)
            {
                t = all[i].GetType(fullName);
                if (t != null) return t;
            }
            return null;
        }

        FieldInfo Field(string name)
        {
            return _bloomType.GetField(name, BindingFlags.Public | BindingFlags.Instance);
        }

        [ContextMenu("Apply tier bloom")]
        public void Apply()
        {
            if (_bloomType == null || _volumeType == null) return;

            UnityEngine.Object[] volumes = FindObjectsOfType(_volumeType);
            if (volumes == null || volumes.Length == 0) return;

            PropertyInfo profileProp = _volumeType.GetProperty("profile", BindingFlags.Public | BindingFlags.Instance);
            if (profileProp == null) return;

            int touched = 0;
            for (int i = 0; i < volumes.Length; i++)
            {
                object profile = profileProp.GetValue(volumes[i], null);
                if (profile == null) continue;

                if (_tryGet == null) _tryGet = FindTryGet(profile.GetType());
                if (_tryGet == null) continue;

                MethodInfo generic = _tryGet.MakeGenericMethod(_bloomType);
                object[] args = new object[] { null };
                try { generic.Invoke(profile, args); }
                catch { continue; }

                object bloom = args[0];
                if (bloom == null) continue;

                Set(_intensity, bloom, BlackoutNightSettings.BloomIntensity);
                Set(_threshold, bloom, BlackoutNightSettings.BloomThreshold);
                Set(_diffusion, bloom, (float)BlackoutNightSettings.BloomDiffusion);
                Set(_softKnee, bloom, 0.4f);
                SetBool(_fastMode, bloom, true);
                SetBool(_anamorphic, bloom, false);
                touched++;
            }
            if (touched > 0)
                Debug.Log("[BLACKOUT] bloom clamped on " + touched + " volume(s), tier " + BlackoutNightSettings.Tier);
        }

        static MethodInfo FindTryGet(Type profileType)
        {
            MethodInfo[] ms = profileType.GetMethods(BindingFlags.Public | BindingFlags.Instance);
            for (int i = 0; i < ms.Length; i++)
                if (ms[i].Name == "TryGetSettings" && ms[i].IsGenericMethodDefinition) return ms[i];
            return null;
        }

        static void Set(FieldInfo f, object target, float v)
        {
            if (f == null || target == null) return;
            try { f.SetValue(target, v); } catch { }
        }

        static void SetBool(FieldInfo f, object target, bool v)
        {
            if (f == null || target == null) return;
            try { f.SetValue(target, v); } catch { }
        }
    }
}
