using System;
using System.Collections.Generic;
using UnityEngine;
using HorseFarm.Core;
using HorseFarm.Player;

namespace HorseFarm.World
{
    [Serializable]
    public class RegionBiomeRootEntry
    {
        public string regionId;
        public GameObject rootObject;
    }

    public class RegionEnvironmentController : MonoBehaviour
    {
        public static RegionEnvironmentController Instance { get; private set; }

        public Renderer groundRenderer;
        public Light directionalLight;
        public List<RegionBiomeRootEntry> biomeRoots = new List<RegionBiomeRootEntry>();

        private ParticleSystem _weatherParticles;
        private ParticleSystemRenderer _weatherRenderer;
        private Material _weatherParticleMat;
        private string _activeRegionId = "region_starter_farm";

        private void Awake()
        {
            Instance = this;
            EnsureWeatherParticleSystem();
        }

        private void Start()
        {
            GameEvents.OnRegionChanged += ApplyRegionTheme;
            DiscoverBiomeRootsIfEmpty();
        }

        private void OnDestroy()
        {
            GameEvents.OnRegionChanged -= ApplyRegionTheme;
        }

        private void Update()
        {
            if (_weatherParticles != null && PlayerController.Instance != null)
            {
                Vector3 p = PlayerController.Instance.transform.position;
                _weatherParticles.transform.position = new Vector3(p.x, 14f, p.z);

                // Hide outdoor weather particles while player is inside the farmhouse
                bool inside = PlayerController.Instance.IsInsideHouse;
                if (_weatherRenderer != null && _weatherRenderer.enabled == inside)
                {
                    _weatherRenderer.enabled = !inside;
                }
            }
        }

        private void DiscoverBiomeRootsIfEmpty()
        {
            if (biomeRoots.Count > 0) return;

            string[] ids =
            {
                "region_starter_farm",
                "region_highlands",
                "region_deep_forest",
                "region_hidden_oasis",
                "region_legend_summit"
            };

            GameObject world = GameObject.Find("FarmWorld");
            if (world == null) return;

            foreach (string id in ids)
            {
                Transform child = world.transform.Find("RegionEnv_" + id);
                if (child != null)
                {
                    biomeRoots.Add(new RegionBiomeRootEntry { regionId = id, rootObject = child.gameObject });
                }
            }
        }

        public void SetDangerLighting(bool active)
        {
            if (DayNightCycleManager.Instance != null)
                DayNightCycleManager.Instance.SetDangerLighting(active);
        }

        public void ApplyRegionTheme(string regionId)
        {
            if (string.IsNullOrEmpty(regionId)) return;
            _activeRegionId = regionId;
            DiscoverBiomeRootsIfEmpty();

            // 1. Toggle per-region complete environment (distinct fence style, trees, terrain hills, oasis water, snow peaks, rocks!)
            bool matchedAny = false;
            for (int i = 0; i < biomeRoots.Count; i++)
            {
                var entry = biomeRoots[i];
                if (entry == null || entry.rootObject == null) continue;
                bool active = entry.regionId == regionId;
                entry.rootObject.SetActive(active);
                if (active) matchedAny = true;
            }
            if (!matchedAny && biomeRoots.Count > 0 && biomeRoots[0].rootObject != null)
            {
                biomeRoots[0].rootObject.SetActive(true);
            }

            // 2. Apply Ground Color, Sky Tint, and Fog Color
            Color gCol = GetBiomeGroundColor(regionId);
            Color sCol = new Color(0.53f, 0.81f, 0.92f);
            Color fCol = new Color(0.78f, 0.90f, 0.79f);

            if (DataManager.Instance != null)
            {
                RegionConfig reg = DataManager.Instance.GetRegion(regionId);
                if (reg != null)
                {
                    if (regionId != "region_legend_summit" && ColorUtility.TryParseHtmlString(reg.groundColor, out Color parsedGround))
                        gCol = parsedGround;
                    ColorUtility.TryParseHtmlString(reg.skyTint, out sCol);
                    ColorUtility.TryParseHtmlString(reg.fogColor, out fCol);
                }
            }

            if (groundRenderer != null && groundRenderer.material != null)
            {
                groundRenderer.material.color = gCol;
                if (groundRenderer.material.HasProperty("_BaseColor"))
                    groundRenderer.material.SetColor("_BaseColor", gCol);
            }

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

            // 3. Configure Region-Specific Weather Particles (Snow, Sandstorm Dust, Highland Wind Mist, Forest Fireflies, Meadow Pollen)
            ConfigureWeatherForRegion(regionId);
        }

        private static Color GetBiomeGroundColor(string regionId)
        {
            switch (regionId)
            {
                case "region_highlands": return new Color(0.39f, 0.56f, 0.34f);
                case "region_deep_forest": return new Color(0.22f, 0.39f, 0.21f);
                case "region_hidden_oasis": return new Color(0.84f, 0.72f, 0.44f);
                case "region_legend_summit": return new Color(0.86f, 0.91f, 0.96f); // Crisp alpine snow!
                default: return new Color(0.37f, 0.55f, 0.26f);
            }
        }

        private void EnsureWeatherParticleSystem()
        {
            if (_weatherParticles != null) return;

            GameObject go = new GameObject("RegionWeatherParticles");
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 14f, 0f);

            _weatherParticles = go.AddComponent<ParticleSystem>();
            _weatherRenderer = go.GetComponent<ParticleSystemRenderer>();

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");
            _weatherParticleMat = new Material(sh);
            _weatherParticleMat.color = Color.white;
            if (_weatherParticleMat.HasProperty("_BaseColor"))
                _weatherParticleMat.SetColor("_BaseColor", Color.white);
            if (_weatherRenderer != null)
            {
                _weatherRenderer.sharedMaterial = _weatherParticleMat;
                _weatherRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            }

            var main = _weatherParticles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 450;

            var shape = _weatherParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(48f, 4f, 48f);

            ConfigureWeatherForRegion(_activeRegionId);
        }

        private void ConfigureWeatherForRegion(string regionId)
        {
            EnsureWeatherParticleSystem();
            if (_weatherParticles == null) return;

            _weatherParticles.Clear();

            var main = _weatherParticles.main;
            var emission = _weatherParticles.emission;
            var vel = _weatherParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;

            switch (regionId)
            {
                case "region_legend_summit":
                    // Heavy crisp falling snowflakes
                    main.startLifetime = 6.0f;
                    main.startSpeed = 0.6f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                    main.startColor = new Color(0.95f, 0.98f, 1.0f, 0.92f);
                    main.gravityModifier = 0.22f;
                    emission.rateOverTime = 85f;
                    vel.x = new ParticleSystem.MinMaxCurve(-1.4f, -0.5f);
                    vel.y = new ParticleSystem.MinMaxCurve(-2.2f, -1.3f);
                    vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
                    break;

                case "region_hidden_oasis":
                    // Swirling golden desert sand & dust wind
                    main.startLifetime = 4.2f;
                    main.startSpeed = 0.5f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.36f);
                    main.startColor = new Color(0.94f, 0.80f, 0.50f, 0.65f);
                    main.gravityModifier = 0.04f;
                    emission.rateOverTime = 65f;
                    vel.x = new ParticleSystem.MinMaxCurve(4.2f, 6.8f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.2f, -0.3f);
                    vel.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                    break;

                case "region_deep_forest":
                    // Floating golden-green fireflies & forest spores
                    main.startLifetime = 7.0f;
                    main.startSpeed = 0.25f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
                    main.startColor = new Color(0.75f, 0.98f, 0.45f, 0.85f);
                    main.gravityModifier = 0.01f;
                    emission.rateOverTime = 38f;
                    vel.x = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                    vel.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.2f);
                    vel.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
                    break;

                case "region_highlands":
                    // Cool brisk highland wind mist
                    main.startLifetime = 3.8f;
                    main.startSpeed = 0.5f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
                    main.startColor = new Color(0.84f, 0.92f, 0.98f, 0.55f);
                    main.gravityModifier = 0.06f;
                    emission.rateOverTime = 52f;
                    vel.x = new ParticleSystem.MinMaxCurve(-5.5f, -3.2f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.5f, -0.6f);
                    vel.z = new ParticleSystem.MinMaxCurve(0.5f, 2.0f);
                    break;

                default:
                    // Gentle warm meadow pollen motes
                    main.startLifetime = 7.5f;
                    main.startSpeed = 0.2f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
                    main.startColor = new Color(1.0f, 0.96f, 0.72f, 0.55f);
                    main.gravityModifier = 0.01f;
                    emission.rateOverTime = 18f;
                    vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                    vel.y = new ParticleSystem.MinMaxCurve(-0.6f, -0.2f);
                    vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                    break;
            }

            if (_weatherParticleMat != null)
            {
                Color c = main.startColor.color;
                _weatherParticleMat.color = c;
                if (_weatherParticleMat.HasProperty("_BaseColor"))
                    _weatherParticleMat.SetColor("_BaseColor", c);
            }

            _weatherParticles.Play();
        }
    }
}
