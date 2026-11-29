using UnityEngine;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Een lamp die aan/uit kan: schakelt de emissie van de behuizing (via MaterialPropertyBlock) en de Light-component.
    /// Let op: een baked Light schakelt niet het gebakken licht uit, enkel de emissie en realtime/mixed-licht.
    /// </summary>
    public class LightFixture : MonoBehaviour
    {
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        Renderer[] renderers;
        Light[] lights;
        MaterialPropertyBlock offBlock;

        public bool IsOn { get; private set; } = true;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            lights = GetComponentsInChildren<Light>();
            offBlock = new MaterialPropertyBlock();
            offBlock.SetColor(EmissionColor, Color.black);
        }

        public void SetOn(bool on)
        {
            IsOn = on;
            foreach (var r in renderers)
                r.SetPropertyBlock(on ? null : offBlock);
            foreach (var l in lights)
                l.enabled = on;
        }
    }
}
