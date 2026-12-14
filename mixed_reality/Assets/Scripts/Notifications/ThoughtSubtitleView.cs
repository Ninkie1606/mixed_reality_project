using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Gedachten van de jongen als zwevende ondertitel, los van de gsm. Volgt rustig het blikveld
    /// (LazyFollowHUD op het canvas) en tekent bovenop alles, zodat een muur of toiletdeur de tekst niet verbergt.
    /// </summary>
    public class ThoughtSubtitleView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI text;
        [SerializeField] private Image background;
        [SerializeField] private LazyFollowHUD lazyFollow;
        [SerializeField] private float fadeSeconds = 0.9f;

        private Material textMaterial;
        private Material backgroundMaterial;

        /// <summary>Waar zolang een gedachte-ondertitel zichtbaar is (alpha > 0).</summary>
        public bool IsVisible => isActiveAndEnabled && canvasGroup != null && canvasGroup.alpha > 0.005f;

        private void Awake()
        {
            if (lazyFollow == null) lazyFollow = GetComponentInParent<LazyFollowHUD>();
            if (canvasGroup != null) canvasGroup.alpha = 0f;

            if (background != null)
            {
                backgroundMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
                OnTop(backgroundMaterial, 0);
                background.material = backgroundMaterial;
            }
            if (text != null)
            {
                textMaterial = text.fontMaterial;   // instantie, het font-asset blijft onaangeroerd
                OnTop(textMaterial, 1);
            }
        }

        private void OnDestroy()
        {
            if (backgroundMaterial != null) Destroy(backgroundMaterial);
            if (textMaterial != null) Destroy(textMaterial);
        }

        public IEnumerator ShowRoutine(string thought, float holdSeconds)
        {
            if (lazyFollow != null) lazyFollow.SnapToTarget();
            if (text != null) text.text = thought;
            yield return Fade(0f, 1f);
            yield return new WaitForSeconds(holdSeconds);
            yield return Fade(1f, 0f);
        }

        private IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < fadeSeconds; t += Time.deltaTime)
            {
                if (canvasGroup != null) canvasGroup.alpha = Mathf.SmoothStep(from, to, t / fadeSeconds);
                yield return null;
            }
            if (canvasGroup != null) canvasGroup.alpha = to;
        }

        private static void OnTop(Material m, int order)
        {
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            m.renderQueue = (int)RenderQueue.Overlay + order;
        }
    }
}
