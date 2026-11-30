using UnityEngine;
using VRSchool.Interaction;

namespace VRSchool.Visual
{
    /// <summary>
    /// Subtiele, rustige TL-licht-variatie (geen horror-strobo): af en toe een korte dip in lichtsterkte
    /// en emissie. Respecteert <see cref="LightFixture"/> als die door een schakelaar wordt uitgezet.
    /// </summary>
    public class FlickeringTL : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Color baseEmission = new Color(0.84f, 0.92f, 1f) * 1.9f;
        [SerializeField] float minInterval = 4f;
        [SerializeField] float maxInterval = 11f;
        [SerializeField] int seed = 1;

        Light tlLight;
        float baseLightIntensity;
        Renderer[] renderers;
        LightFixture fixture;
        MaterialPropertyBlock block;
        System.Random rng;

        float nextDipAt;
        float dipRemaining;
        float dipFactor = 1f;
        int pulsesLeft;

        void Awake()
        {
            tlLight = GetComponentInChildren<Light>();
            if (tlLight != null)
                baseLightIntensity = tlLight.intensity;
            renderers = GetComponentsInChildren<Renderer>();
            fixture = GetComponent<LightFixture>();
            block = new MaterialPropertyBlock();
            rng = new System.Random(seed);
            ScheduleNext();
        }

        void Update()
        {
            if (fixture != null && !fixture.IsOn)
                return;

            var t = Time.time;
            var factor = 1f - 0.04f * (0.5f + 0.5f * Mathf.Sin(t * 23f + seed * 1.7f));

            if (dipRemaining > 0f)
            {
                dipRemaining -= Time.deltaTime;
                factor = dipFactor;
                if (dipRemaining <= 0f)
                {
                    if (pulsesLeft > 0)
                    {
                        pulsesLeft--;
                        dipRemaining = Mathf.Lerp(0.06f, 0.14f, (float)rng.NextDouble());
                        dipFactor = pulsesLeft % 2 == 1 ? 0.92f : Mathf.Lerp(0.45f, 0.70f, (float)rng.NextDouble());
                    }
                    else
                    {
                        ScheduleNext();
                    }
                }
            }
            else if (t >= nextDipAt)
            {
                pulsesLeft = rng.NextDouble() < 0.45 ? 2 : 0;
                dipRemaining = Mathf.Lerp(0.06f, 0.14f, (float)rng.NextDouble());
                dipFactor = Mathf.Lerp(0.45f, 0.70f, (float)rng.NextDouble());
                factor = dipFactor;
            }

            if (tlLight != null && tlLight.enabled)
                tlLight.intensity = baseLightIntensity * factor;

            block.SetColor(EmissionColorId, baseEmission * factor);
            foreach (var r in renderers)
            {
                if (r == null)
                    continue;
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && mats[i].IsKeywordEnabled("_EMISSION"))
                        r.SetPropertyBlock(block, i);
                }
            }
        }

        void ScheduleNext()
        {
            nextDipAt = Time.time + Mathf.Lerp(minInterval, maxInterval, (float)rng.NextDouble());
        }
    }
}
