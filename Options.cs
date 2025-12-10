using System;
using Nautilus.Json;
using Nautilus.Options.Attributes;
using UnityEngine;

namespace CyclopsNearFieldSonar
{
    [Menu("Cyclops Near Field Sonar")]
    public class Options : ConfigFile
    {
        public event Action<float> OnScaleChanged;
        public event Action<float> OnFadeChanged;
        public event Action<float> OnRotationChanged;
        public event Action<bool> OnEnabledChanged;

        public event Action<bool> OnNoiseSphereChanged;
        public event Action<bool> OnSonarBoostChanged;
        public event Action<float> OnSonarZoomMultChanged;

        // --- konstanty pro zoom a mapu ---
        private const float VanillaMapScale = 0.5f;

        // JEDINÝ zdroj pravdy pro rozsah sonar zoomu
        private const float SONAR_ZOOM_MIN = 0.50f;
        private const float SONAR_ZOOM_MAX = 1.00f;

        // --- Toggles ---

        [Toggle("Enable Near Field Sonar",
            Tooltip = "If disabled, vanilla Cyclops sonar display is left untouched (no holographic terrain map).")]
        [OnChange(nameof(_OnEnabledChanged))]
        public bool Enabled = true; // default: zapnuto

        // --- Rotace ---

        [Slider("Map Rotation (deg)",
            Min = -180f, Max = 180f, Step = 0.5f,
            Format = "{0:F0}", DefaultValue = float.NaN)]
        [OnChange(nameof(_OnRotationChanged))]
        public float RotationDeg = 0f; // default: 0° (dopředu)

        // --- Zoom (relativní k „vanilla“ scale) ---

        [Slider("Map Zoom",
            Min = 0.8f, Max = 2.3f, Step = 0.01f,
            Format = "{0:F2}", DefaultValue = float.NaN)]
        [OnChange(nameof(_OnScaleChanged))]
        public float ZoomFactor = 1.0f; // default: 1× vanilla

        // --- Fade radius ---

        [Slider("Map Fade Radius",
            Min = 0.1f, Max = 1.8f, Step = 0.01f,
            Format = "{0:F2}", DefaultValue = float.NaN)]
        [OnChange(nameof(_OnFadeChanged))]
        public float FadeRadius = 1.0f; // default: 1.0

        // --- Noise Sphere ---

        [Toggle("Show Noise Sphere",
            Tooltip = "Toggle visibility of the vanilla noise sphere around the Cyclops hologram.")]
        [OnChange(nameof(_OnNoiseSphereChanged))]
        public bool ShowNoiseSphere = true;

        // --- Sonar specifické chování ---

        [Toggle("Use custom zoom & fade when sonar is active",
            Tooltip = "If enabled, map zoom and fade radius are changed by the slider below while Cyclops sonar is active.")]
        [OnChange(nameof(_OnSonarBoostChanged))]
        public bool UseSonarTuning = true;

        [Slider("Sonar Zoom",
             Min = SONAR_ZOOM_MIN, Max = SONAR_ZOOM_MAX, Step = 0.01f,
             Format = "{0:F2}", DefaultValue = float.NaN)]
        [OnChange(nameof(_OnSonarZoomMultChanged))]
        public float SonarZoomMult = 0.60f;

        // --- Odvozené hodnoty pro controller ---

        // scale mapy, se kterým pracuje controller
        public float InternalScale => VanillaMapScale * ZoomFactor;

        // Mapování Sonar Zoom => fade faktor:
        public float SonarFadeFactorFromZoom
        {
            get
            {
                const float fadeAtMin = 2.2f;
                const float fadeAtMax = 1.3f;

                float z = Mathf.Clamp(SonarZoomMult, SONAR_ZOOM_MIN, SONAR_ZOOM_MAX);
                float t = (z - SONAR_ZOOM_MIN) / (SONAR_ZOOM_MAX - SONAR_ZOOM_MIN); // 0..1
                return Mathf.Lerp(fadeAtMin, fadeAtMax, t);
            }
        }


        // --- Event forwarders ---

        private void _OnEnabledChanged() => OnEnabledChanged?.Invoke(Enabled);
        private void _OnNoiseSphereChanged() => OnNoiseSphereChanged?.Invoke(ShowNoiseSphere);
        private void _OnSonarBoostChanged() => OnSonarBoostChanged?.Invoke(UseSonarTuning);
        private void _OnSonarZoomMultChanged() => OnSonarZoomMultChanged?.Invoke(SonarZoomMult);
        private void _OnScaleChanged() => OnScaleChanged?.Invoke(InternalScale);
        private void _OnFadeChanged() => OnFadeChanged?.Invoke(FadeRadius);
        private void _OnRotationChanged() => OnRotationChanged?.Invoke(RotationDeg);

        public void EmitAll()
        {
            OnEnabledChanged?.Invoke(Enabled);
            OnRotationChanged?.Invoke(RotationDeg);
            OnScaleChanged?.Invoke(InternalScale);
            OnFadeChanged?.Invoke(FadeRadius);

            OnNoiseSphereChanged?.Invoke(ShowNoiseSphere);
            OnSonarBoostChanged?.Invoke(UseSonarTuning);
            OnSonarZoomMultChanged?.Invoke(SonarZoomMult);
        }
    }
}
