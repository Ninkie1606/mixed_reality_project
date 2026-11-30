using UnityEngine;
using VRSchool.Interaction;

namespace VRSchool.Visual
{
    /// <summary>
    /// Een TL-lamp die het af en toe moeilijk heeft: lange rustige periodes, dan een korte reeks flikkeringen.
    /// Stuurt de intensiteit van de (realtime) Light-children en de emissie van de behuizing (MaterialPropertyBlock).
    /// Respecteert LightFixture: staat de lamp uit via de schakelaar, dan flikkert er niets.
    /// </summary>
    public class FlickerLight : MonoBehaviour
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Seconden tussen twee flikkerreeksen (min, max).")]
        [SerializeField] Vector2 calmSeconds = new(4f, 12f);
        [Tooltip("Duur van één flikkerreeks in seconden (min, max).")]
        [SerializeField] Vector2 burstSeconds = new(0.3f, 1.4f);
        [Tooltip("Laagste helderheid tijdens het flikkeren (0 = helemaal uit).")]
        [SerializeField, Range(0f, 1f)] float minLevel = 0.05f;
        [Tooltip("Optioneel: zoemgeluid dat mee stilvalt als de lamp uit flikkert.")]
        [SerializeField] AudioSource hum;
        [Tooltip("Optioneel: additieve 'nep-licht'-meshes (lichtvlekken) waarvan _BaseColor mee flikkert.")]
        [SerializeField] Renderer[] glows;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        Light[] lights;
        Color[] glowColors;
        float[] baseIntensity;
        Renderer[] renderers;
        Color[] baseEmission;
        MaterialPropertyBlock block;
        LightFixture fixture;
        float humVolume;
        float nextBurst, burstEnd, nextToggle;
        float level = 1f;

        void Awake()
        {
            fixture = GetComponent<LightFixture>();
            lights = GetComponentsInChildren<Light>();
            baseIntensity = System.Array.ConvertAll(lights, l => l.intensity);
            renderers = GetComponentsInChildren<Renderer>();
            baseEmission = System.Array.ConvertAll(renderers, r =>
                r.sharedMaterial != null && r.sharedMaterial.HasProperty(EmissionColor) ? r.sharedMaterial.GetColor(EmissionColor) : Color.black);
            block = new MaterialPropertyBlock();
            glows ??= System.Array.Empty<Renderer>();
            glowColors = System.Array.ConvertAll(glows, r =>
                r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColor) ? r.sharedMaterial.GetColor(BaseColor) : Color.white);
            if (hum != null)
                humVolume = hum.volume;
            nextBurst = Time.time + Random.Range(calmSeconds.x, calmSeconds.y);
        }

        void Update()
        {
            if (fixture != null && !fixture.IsOn)
                return;

            var now = Time.time;
            if (now >= nextBurst && now >= burstEnd)
            {
                burstEnd = now + Random.Range(burstSeconds.x, burstSeconds.y);
                nextBurst = burstEnd + Random.Range(calmSeconds.x, calmSeconds.y);
            }

            float target;
            if (now < burstEnd)
            {
                if (now >= nextToggle)
                {
                    level = level > 0.5f ? Random.Range(minLevel, 0.35f) : Random.Range(0.7f, 1f);
                    nextToggle = now + Random.Range(0.03f, 0.12f);
                }
                target = level;
            }
            else
            {
                target = 1f;
            }
            Apply(target);
        }

        void Apply(float value)
        {
            for (var i = 0; i < lights.Length; i++)
                lights[i].intensity = baseIntensity[i] * value;
            for (var i = 0; i < renderers.Length; i++)
            {
                renderers[i].GetPropertyBlock(block);
                block.SetColor(EmissionColor, baseEmission[i] * value);
                renderers[i].SetPropertyBlock(block);
            }
            for (var i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null)
                    continue;
                glows[i].GetPropertyBlock(block);
                block.SetColor(BaseColor, glowColors[i] * value);
                glows[i].SetPropertyBlock(block);
            }
            if (hum != null)
                hum.volume = humVolume * Mathf.Lerp(0.2f, 1f, value);
        }

        void OnDisable()
        {
            // Terug naar de oorspronkelijke staat, zodat LightFixture het daarna gewoon overneemt.
            if (lights == null)
                return;
            for (var i = 0; i < lights.Length; i++)
                lights[i].intensity = baseIntensity[i];
            foreach (var r in renderers)
                r.SetPropertyBlock(null);
            foreach (var r in glows)
                if (r != null)
                    r.SetPropertyBlock(null);
        }
    }
}
