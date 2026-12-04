using System.Collections.Generic;
using UnityEngine;
using HorseFarm.Core;

namespace HorseFarm.World
{
    public class DayNightCycleManager : MonoBehaviour
    {
        public static DayNightCycleManager Instance { get; private set; }

        public Light directionalLight;
        public float dayLengthSeconds = 300f; // 5 minutes per full 24h day
        [Range(0f, 1f)] public float normalizedTime = 0.375f; // 09:00 AM
        public float timeScaleMultiplier = 1f;

        public List<Light> nightLanternLights = new List<Light>();

        public float CurrentHour => normalizedTime * 24f;
        public bool IsNight => CurrentHour >= 20.0f || CurrentHour < 5.5f;
        public bool IsThiefWindow => (CurrentHour >= 14.0f && CurrentHour <= 19.5f) || (CurrentHour >= 21.0f || CurrentHour < 3.5f);

        private Color _regionSkyTint = new Color(0.53f, 0.81f, 0.92f);
        private Color _regionFogColor = new Color(0.78f, 0.90f, 0.79f);
        private bool _dangerLightingActive;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.State != null)
            {
                normalizedTime = Mathf.Repeat(GameManager.Instance.State.dayTimeNormalized, 1f);
            }

            if (directionalLight == null)
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional)
                    {
                        directionalLight = l;
                        break;
                    }
                }
            }

            if (nightLanternLights.Count == 0)
            {
                var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.type == LightType.Point && l.gameObject.name.Contains("Lantern"))
                        nightLanternLights.Add(l);
                }
            }

            ApplyLighting(true);
        }

        private void Update()
        {
            if (GameInput.IsSkipTimePressed())
            {
                normalizedTime = Mathf.Repeat(normalizedTime + (3f / 24f), 1f);
                if (GameManager.Instance?.State != null)
                    GameManager.Instance.State.dayTimeNormalized = normalizedTime;
            }

            if (dayLengthSeconds > 1f)
            {
                normalizedTime = Mathf.Repeat(normalizedTime + (Time.deltaTime * Mathf.Max(0.1f, timeScaleMultiplier) / dayLengthSeconds), 1f);
                if (GameManager.Instance?.State != null)
                    GameManager.Instance.State.dayTimeNormalized = normalizedTime;
            }

            ApplyLighting(false);
        }

        public void SetRegionAtmosphere(Color skyTint, Color fogColor)
        {
            _regionSkyTint = skyTint;
            _regionFogColor = fogColor;
        }

        public void SetDangerLighting(bool active)
        {
            _dangerLightingActive = active;
        }

        public string GetFormattedTime()
        {
            int totalMinutes = Mathf.FloorToInt(normalizedTime * 24f * 60f) % (24 * 60);
            int h = totalMinutes / 60;
            int m = totalMinutes % 60;
            return $"{h:00}:{m:00}";
        }

        public string GetPeriodKey()
        {
            float h = CurrentHour;
            if (h >= 5.5f && h < 9.5f) return "time_morning";
            if (h >= 9.5f && h < 17.5f) return "time_day";
            if (h >= 17.5f && h < 20.0f) return "time_evening";
            return "time_night";
        }

        private void ApplyLighting(bool instant)
        {
            float h = CurrentHour;

            // Sun angle: sunrise at 6:00 (0 deg), noon at 12:00 (90 deg), sunset at 18:00 (180 deg)
            float sunPitch = (normalizedTime - 0.25f) * 360f;

            // Compute smooth daylight factor (0 at night, 1 at noon)
            float sunHeight = Mathf.Sin((normalizedTime - 0.25f) * Mathf.PI * 2f);
            float dayFactor = Mathf.Clamp01((sunHeight + 0.15f) / 0.55f);
            float twilightFactor = Mathf.Clamp01(1f - Mathf.Abs(sunHeight) * 3.2f);

            Color noonLight = new Color(1.0f, 0.96f, 0.88f);
            Color duskLight = new Color(1.0f, 0.58f, 0.32f);
            Color nightLight = new Color(0.32f, 0.42f, 0.68f);

            Color targetLightColor = Color.Lerp(nightLight, noonLight, dayFactor);
            targetLightColor = Color.Lerp(targetLightColor, duskLight, twilightFactor * 0.72f);

            float targetIntensity = Mathf.Lerp(0.30f, 1.32f, dayFactor);

            if (_dangerLightingActive)
            {
                float pulse = 0.50f + 0.25f * Mathf.Sin(Time.time * 4.5f);
                targetLightColor = Color.Lerp(targetLightColor, new Color(1.0f, 0.28f, 0.22f), pulse);
                targetIntensity = Mathf.Max(0.75f, targetIntensity * 0.85f);
            }

            if (directionalLight != null)
            {
                float clampedPitch = IsNight ? 32f : Mathf.Clamp(sunPitch, 10f, 170f);
                directionalLight.transform.rotation = Quaternion.Euler(clampedPitch, -38f, 0f);
                directionalLight.color = instant ? targetLightColor : Color.Lerp(directionalLight.color, targetLightColor, Time.deltaTime * 3f);
                directionalLight.intensity = instant ? targetIntensity : Mathf.Lerp(directionalLight.intensity, targetIntensity, Time.deltaTime * 3f);
            }

            // Sky & Fog colors
            Color nightSky = new Color(0.06f, 0.09f, 0.18f);
            Color duskSky = new Color(0.86f, 0.48f, 0.34f);
            Color targetSky = Color.Lerp(nightSky, _regionSkyTint, dayFactor);
            targetSky = Color.Lerp(targetSky, duskSky, twilightFactor * 0.65f);

            Color nightFog = new Color(0.08f, 0.11f, 0.20f);
            Color targetFog = Color.Lerp(nightFog, _regionFogColor, dayFactor);
            targetFog = Color.Lerp(targetFog, new Color(0.82f, 0.55f, 0.42f), twilightFactor * 0.5f);

            if (Camera.main != null)
                Camera.main.backgroundColor = instant ? targetSky : Color.Lerp(Camera.main.backgroundColor, targetSky, Time.deltaTime * 3f);

            RenderSettings.ambientLight = Color.Lerp(new Color(0.18f, 0.22f, 0.34f), Color.Lerp(_regionSkyTint, Color.white, 0.45f), dayFactor);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Mathf.Lerp(28f, 52f, dayFactor);
            RenderSettings.fogEndDistance = Mathf.Lerp(105f, 160f, dayFactor);
            RenderSettings.fogColor = instant ? targetFog : Color.Lerp(RenderSettings.fogColor, targetFog, Time.deltaTime * 3f);

            // Toggle farm lanterns smoothly at dusk & night
            float lanternIntensity = (1f - dayFactor) * 3.8f;
            bool lanternsOn = lanternIntensity > 0.15f;
            for (int i = 0; i < nightLanternLights.Count; i++)
            {
                if (nightLanternLights[i] == null) continue;
                nightLanternLights[i].enabled = lanternsOn;
                nightLanternLights[i].intensity = lanternIntensity;
            }
        }
    }
}
