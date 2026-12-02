using UnityEngine;
using HorseFarm.Core;

namespace HorseFarm.World
{
    public class RegionEnvironmentController : MonoBehaviour
    {
        public static RegionEnvironmentController Instance { get; private set; }

        public Renderer groundRenderer;
        public Light directionalLight;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            GameEvents.OnRegionChanged += ApplyRegionTheme;
        }

        private void OnDestroy()
        {
            GameEvents.OnRegionChanged -= ApplyRegionTheme;
        }

        public void SetDangerLighting(bool active)
        {
            if (DayNightCycleManager.Instance != null)
                DayNightCycleManager.Instance.SetDangerLighting(active);
        }

        public void ApplyRegionTheme(string regionId)
        {
            if (DataManager.Instance == null) return;
            RegionConfig reg = DataManager.Instance.GetRegion(regionId);
            if (reg == null) return;

            if (groundRenderer != null && ColorUtility.TryParseHtmlString(reg.groundColor, out Color gCol))
            {
                if (groundRenderer.material != null)
                {
                    groundRenderer.material.color = gCol;
                    if (groundRenderer.material.HasProperty("_BaseColor"))
                        groundRenderer.material.SetColor("_BaseColor", gCol);
                }
            }

            Color sCol = new Color(0.53f, 0.81f, 0.92f);
            Color fCol = new Color(0.78f, 0.90f, 0.79f);
            ColorUtility.TryParseHtmlString(reg.skyTint, out sCol);
            ColorUtility.TryParseHtmlString(reg.fogColor, out fCol);

            if (DayNightCycleManager.Instance != null)
            {
                DayNightCycleManager.Instance.SetRegionAtmosphere(sCol, fCol);
            }
            else
            {
                if (Camera.main != null) Camera.main.backgroundColor = sCol;
                RenderSettings.ambientLight = Color.Lerp(sCol, Color.white, 0.45f);
                RenderSettings.fogColor = fCol;
            }
        }
    }
}
