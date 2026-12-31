using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using VRSchool.Notifications;

namespace VRSchool.Interaction
{
    /// <summary>
    /// Zwevend tutorialbord voor MoveHint en DoorHint, in dezelfde stijl als de gedachte-ondertitel (ThoughtSubtitleView):
    /// een world-space canvas met een afgerond donker paneel en witte tekst, altijd bovenop getekend.
    /// Eerst werd het vlak met TMP &lt;mark&gt; getekend, maar dat bleef buiten in het licht doorschijnend en slecht leesbaar.
    /// Het afgeronde sprite-paneel komt van de ondertitel in de scene (als die er is), anders een gewoon vlak.
    /// </summary>
    public sealed class HintPanel
    {
        const float PixelsPerMeter = 1000f;      // canvas-schaal 0,001, zoals de ondertitel
        const float ReferenceDistance = 1.1f;    // op deze afstand is de tekst even groot als de ondertitel
        const float FontSize = 40f;
        static readonly Vector2 Padding = new(34f, 18f);
        static readonly Color PanelColor = new(0.03f, 0.04f, 0.07f, 0.9f);   // zelfde tint als de ondertitel, iets dekkender

        public Transform Transform { get; }

        /// <summary>Er staat ergens een tutorialbord in beeld (FocusOnTarget zet dan de DoF-blur uit).</summary>
        public static bool AnyVisible => visibleCount > 0;
        static int visibleCount;
        bool visible;

        readonly CanvasGroup group;
        readonly Material panelMaterial, textMaterial;

        public HintPanel(Transform parent, string content)
        {
            var go = new GameObject("HintPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Transform = go.transform;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 110;   // boven de ondertitel (100)
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            group = go.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            var subtitle = Object.FindAnyObjectByType<ThoughtSubtitleView>(FindObjectsInactive.Include);
            var subtitleImage = subtitle != null ? subtitle.GetComponentInChildren<Image>(true) : null;
            if (subtitle != null)
                SetLayer(go, subtitle.gameObject.layer);

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(go.transform, false);
            panelGo.layer = go.layer;
            var panel = panelGo.GetComponent<Image>();
            panel.color = PanelColor;
            panel.raycastTarget = false;
            if (subtitleImage != null && subtitleImage.sprite != null)
            {
                panel.sprite = subtitleImage.sprite;
                panel.type = Image.Type.Sliced;
                panel.pixelsPerUnitMultiplier = subtitleImage.pixelsPerUnitMultiplier;
            }
            panelMaterial = new Material(Canvas.GetDefaultCanvasMaterial());
            OnTop(panelMaterial, 0);
            panel.material = panelMaterial;

            var textGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(go.transform, false);
            textGo.layer = go.layer;
            var text = textGo.GetComponent<TextMeshProUGUI>();
            text.fontSize = FontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.color = new Color(0.95f, 0.97f, 1f);
            text.lineSpacing = 4f;
            text.raycastTarget = false;
            text.text = content;
            textMaterial = text.fontMaterial;   // instantie: het font-asset blijft onaangeroerd
            OnTop(textMaterial, 1);

            // Paneel en canvas zo groot als de tekst plus marge.
            var size = text.GetPreferredValues(content) + Padding * 2f;
            ((RectTransform)go.transform).sizeDelta = size;
            ((RectTransform)panelGo.transform).sizeDelta = size;
            ((RectTransform)textGo.transform).sizeDelta = size - Padding * 2f;
            go.SetActive(false);
        }

        /// <summary>Geen hints tijdens het pauzemenu en op het eindscherm (die tekenen anders bovenop).</summary>
        public static bool Suppressed => VRSchool.UI.PauseMenu.IsOpen || VRSchool.Gameplay.StoryFlow.Ended;

        /// <summary>0 = onzichtbaar (canvas uit), 1 = volledig zichtbaar.</summary>
        public void SetAlpha(float alpha)
        {
            if (Suppressed)
                alpha = 0f;
            group.alpha = alpha;
            SetVisible(alpha > 0f);
        }

        void SetVisible(bool value)
        {
            if (visible == value)
                return;
            visible = value;
            visibleCount += value ? 1 : -1;
            Transform.gameObject.SetActive(value);
        }

        /// <summary>Plaatst het bord; schaalt mee met de afstand tot de ogen, zodat het altijd even groot in beeld staat.</summary>
        public void Place(Vector3 position, Quaternion rotation, float distanceFromEyes)
        {
            Transform.SetPositionAndRotation(position, rotation);
            Transform.localScale = Vector3.one * (distanceFromEyes / ReferenceDistance / PixelsPerMeter);
        }

        public void Destroy()
        {
            SetVisible(false);
            if (panelMaterial != null)
                Object.Destroy(panelMaterial);
            if (textMaterial != null)
                Object.Destroy(textMaterial);
            if (Transform != null)
                Object.Destroy(Transform.gameObject);
        }

        static void OnTop(Material m, int order)
        {
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            m.renderQueue = (int)RenderQueue.Overlay + order;
        }

        static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }
    }
}
