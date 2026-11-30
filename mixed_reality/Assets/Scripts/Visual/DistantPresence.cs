using UnityEngine;

namespace VRSchool.Visual
{
    /// <summary>
    /// Refter (scène 3, "iedereen lijkt ver weg"): een leerling-silhouet dat vervaagt naarmate de camera dichterbij komt.
    /// Van ver zie je groepjes aan tafel zitten; wie naar hen toe stapt, ziet ze bijna doorzichtig worden.
    /// Werkt met een transparant URP Lit-materiaal: de alfa van _BaseColor gaat via een MaterialPropertyBlock.
    /// Optioneel een kleine ademhalings-/wiegbeweging zodat de figuren niet als standbeelden voelen.
    /// </summary>
    public class DistantPresence : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [Tooltip("Vanaf deze afstand (m) is het silhouet het duidelijkst.")]
        [SerializeField] float farDistance = 6f;
        [Tooltip("Op deze afstand (m) en dichterbij is het silhouet het vaagst.")]
        [SerializeField] float nearDistance = 1.5f;
        [SerializeField, Range(0f, 1f)] float farAlpha = 0.85f;
        [SerializeField, Range(0f, 1f)] float nearAlpha = 0.08f;
        [Tooltip("Hoe snel de alfa de doelwaarde volgt (per seconde).")]
        [SerializeField] float fadeSpeed = 2f;

        [Header("Beweging")]
        [Tooltip("Child dat licht wiegt (bv. het hoofd). Leeg = geen beweging.")]
        [SerializeField] Transform sway;
        [SerializeField] float swayDegrees = 4f;
        [SerializeField] float swaySpeed = 0.6f;

        Renderer[] renderers;
        Color[] baseColors;
        MaterialPropertyBlock block;
        Camera cam;
        float alpha = -1f;
        float phase;
        Quaternion swayRest;

        void Awake()
        {
            renderers = GetComponentsInChildren<Renderer>();
            baseColors = System.Array.ConvertAll(renderers, r =>
                r.sharedMaterial != null && r.sharedMaterial.HasProperty(BaseColor) ? r.sharedMaterial.GetColor(BaseColor) : Color.white);
            block = new MaterialPropertyBlock();
            phase = Random.value * 10f;
            if (sway != null)
                swayRest = sway.localRotation;
        }

        void LateUpdate()
        {
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;

            var target = farAlpha;
            if (cam != null)
            {
                var flat = transform.position - cam.transform.position;
                flat.y = 0f;
                target = Mathf.Lerp(nearAlpha, farAlpha, Mathf.InverseLerp(nearDistance, farDistance, flat.magnitude));
            }
            alpha = alpha < 0f ? target : Mathf.MoveTowards(alpha, target, fadeSpeed * Time.deltaTime);

            for (var i = 0; i < renderers.Length; i++)
            {
                var c = baseColors[i];
                c.a *= alpha;
                renderers[i].GetPropertyBlock(block);
                block.SetColor(BaseColor, c);
                renderers[i].SetPropertyBlock(block);
            }

            if (sway != null)
            {
                var t = Time.time * swaySpeed + phase;
                sway.localRotation = swayRest * Quaternion.Euler(Mathf.Sin(t) * swayDegrees * 0.5f, Mathf.Sin(t * 0.7f) * swayDegrees, 0f);
            }
        }
    }
}
