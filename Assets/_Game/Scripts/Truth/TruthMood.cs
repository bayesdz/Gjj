using System.Collections.Generic;
using UnityEngine;

namespace FalseParadise
{
    /// <summary>
    /// Настроение мира в иллюзии и в правде. Когда включается Око, плавно меняет
    /// фоновый свет, туман и цвет факелов: иллюзия — тревожная, красная; правда — тёплая, живая.
    /// </summary>
    public class TruthMood : MonoBehaviour
    {
        [Header("Иллюзия (что показывает Глас)")]
        [SerializeField] Color illusionAmbient = new Color(0.07f, 0.05f, 0.07f);
        [SerializeField] Color illusionFog = new Color(0.08f, 0.03f, 0.04f);
        [SerializeField] Color illusionTorch = new Color(1f, 0.35f, 0.15f);

        [Header("Правда (Око истины)")]
        [SerializeField] Color truthAmbient = new Color(0.16f, 0.15f, 0.12f);
        [SerializeField] Color truthFog = new Color(0.12f, 0.11f, 0.09f);
        [SerializeField] Color truthTorch = new Color(1f, 0.78f, 0.45f);

        [Header("Солнце (необязательно, для зон под открытым небом)")]
        [SerializeField] Light sun;
        [SerializeField] Color illusionSun = new Color(1f, 0.3f, 0.2f);
        [SerializeField] Color truthSun = new Color(1f, 0.75f, 0.5f);
        [SerializeField] float illusionSunIntensity = 1.5f;
        [SerializeField] float truthSunIntensity = 2f;

        [SerializeField] float fadeTime = 0.35f;
        [SerializeField] List<Light> torches = new List<Light>();

        [Header("Необязательно: небо (видно сквозь пролом), туман и лучи")]
        [SerializeField] Material skyIllusion;
        [SerializeField] Material skyTruth;
        [SerializeField] bool driveFogDensity;
        [SerializeField] float illusionFogDensity = 0.02f;
        [SerializeField] float truthFogDensity = 0.012f;
        [Tooltip("Рендеры световых лучей: их цвет (_BaseColor) меняется вместе с солнцем")]
        [SerializeField] List<Renderer> beams = new List<Renderer>();
        [SerializeField] Color illusionBeam = new Color(1f, 0.25f, 0.12f, 0.10f);
        [SerializeField] Color truthBeam = new Color(1f, 0.72f, 0.38f, 0.14f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;

        float t;      // 0 = иллюзия, 1 = правда
        float target;

        void OnEnable()
        {
            GameEvents.EyeToggled += OnEye;
            target = t = EyeOfTruth.Active ? 1f : 0f;
            Apply();
        }

        void OnDisable() => GameEvents.EyeToggled -= OnEye;

        void OnEye(bool active) => target = active ? 1f : 0f;

        void Update()
        {
            if (Mathf.Approximately(t, target)) return;
            t = Mathf.MoveTowards(t, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeTime));
            Apply();
        }

        void Apply()
        {
            RenderSettings.ambientLight = Color.Lerp(illusionAmbient, truthAmbient, t);
            RenderSettings.fogColor = Color.Lerp(illusionFog, truthFog, t);
            var torch = Color.Lerp(illusionTorch, truthTorch, t);
            foreach (var l in torches) if (l != null) l.color = torch;
            if (sun != null)
            {
                sun.color = Color.Lerp(illusionSun, truthSun, t);
                sun.intensity = Mathf.Lerp(illusionSunIntensity, truthSunIntensity, t);
            }
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = RenderSettings.fogColor;

            if (skyIllusion != null && skyTruth != null)
            {
                var sky = t >= 0.5f ? skyTruth : skyIllusion;
                if (RenderSettings.skybox != sky) RenderSettings.skybox = sky;
            }
            if (driveFogDensity) RenderSettings.fogDensity = Mathf.Lerp(illusionFogDensity, truthFogDensity, t);
            if (beams.Count > 0)
            {
                if (block == null) block = new MaterialPropertyBlock();
                block.SetColor(BaseColorId, Color.Lerp(illusionBeam, truthBeam, t));
                foreach (var r in beams) if (r != null) r.SetPropertyBlock(block);
            }
        }
    }
}
