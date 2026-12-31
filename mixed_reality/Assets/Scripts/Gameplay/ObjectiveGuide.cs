using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRSchool.Interaction;
using VRSchool.Notifications;
using VRSchool.UI;
using VRSchool.Visual;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// Maakt het doel van de schooldag (SchoolDay.ObjectiveActive) duidelijk voor wie weinig VR-ervaring heeft:
    /// - het voorwerp licht zacht pulserend op (een gloed over het model, in de kleur van de gedachten en het spoor);
    /// - boven het voorwerp zweeft een klein ruitje dat zacht op en neer gaat, met een zwak licht: vindbaar in het donker;
    /// - een control hint ("Squeeze GRIP to pick up the pen") zodra de speler in de buurt is, op leesafstand;
    /// - de eerste keer dat de gsm opengaat: hoe je hem zelf opent en sluit (X).
    /// De stippenlijn naar het voorwerp komt van GoalGuide. Installeert zichzelf in elke scene met een SchoolDay.
    /// </summary>
    public class ObjectiveGuide : MonoBehaviour
    {
        static readonly Color GuideColor = new(0.6f, 0.75f, 0.95f);   // zelfde kleur als de gedachten en het spoor
        const float HintRange = 4.5f;         // zo dicht bij het voorwerp verschijnt de control hint
        const float FadeSeconds = 0.6f;
        const float AboveEyes = 0.14f;        // boven de kijkrichting (de gedachte-ondertitel staat eronder)
        const float FollowSpeed = 3f;
        const float GlowScale = 1.025f;
        const float PhoneHintSeconds = 7f;
        const string PhoneHint = "Press <b>X</b> to open or close your phone";

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        SchoolDay day;
        Camera cam;
        Transform current;
        readonly List<GameObject> glows = new();
        readonly List<Renderer> glowRenderers = new();
        MaterialPropertyBlock block;
        Material glowMaterial, markerMaterial;
        Transform marker;
        Light markerLight;
        HintPanel hintPanel;
        string hintText;
        float hintAlpha, yaw;

        GsmToggleController phone;
        HintPanel phonePanel;
        bool phoneHintDone;
        float phoneHintUntil = -1f, phoneAlpha;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryAdd();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryAdd();

        static void TryAdd()
        {
            if (FindAnyObjectByType<ObjectiveGuide>() != null || FindAnyObjectByType<SchoolDay>() == null)
                return;
            new GameObject("ObjectiveGuide").AddComponent<ObjectiveGuide>();
        }

        void Awake()
        {
            block = new MaterialPropertyBlock();
            // Additieve gloed: materiaal-asset (zodat de transparante shadervariant in de Quest-build zit).
            glowMaterial = Resources.Load<Material>("M_ObjectiveGlow");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            markerMaterial = new Material(unlit != null ? unlit : Shader.Find("Unlit/Color")) { name = "M_ObjectiveMarker (runtime)" };

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ObjectiveMarker";
            Destroy(go.GetComponent<Collider>());
            go.layer = 2;   // Ignore Raycast
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = markerMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            marker = go.transform;
            var lightGo = new GameObject("ObjectiveLight");
            lightGo.transform.SetParent(transform, false);
            markerLight = lightGo.AddComponent<Light>();
            markerLight.type = LightType.Point;
            markerLight.shadows = LightShadows.None;
            markerLight.color = GuideColor;
            markerLight.range = 1.6f;
            markerLight.intensity = 0f;
            marker.gameObject.SetActive(false);
        }

        void Update()
        {
            if (day == null)
                day = FindAnyObjectByType<SchoolDay>();
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (day == null || cam == null)
                return;

            var target = day.ObjectiveActive && !StoryFlow.Ended ? day.ObjectiveTarget : null;
            if (target != current)
                SetTarget(target);
            if (current != null)
                Animate();

            UpdateHint();
            UpdatePhoneHint();
        }

        // ------------------------------------------------------------------ oplichten

        void SetTarget(Transform target)
        {
            ClearGlow();
            current = target;
            marker.gameObject.SetActive(current != null);
            markerLight.intensity = 0f;
            if (current == null)
                return;
            // De tutorialmuur (een groot vlak) krijgt geen gloed, alleen het ruitje: anders wordt de tekst onleesbaar.
            if (day.ObjectiveStageKind != SchoolDay.ObjectiveKind.Look && glowMaterial != null)
                foreach (var mf in current.GetComponentsInChildren<MeshFilter>())
                    AddGlow(mf);
        }

        void AddGlow(MeshFilter source)
        {
            var mesh = source.sharedMesh;
            var sourceRenderer = source.GetComponent<MeshRenderer>();
            if (mesh == null || sourceRenderer == null || !sourceRenderer.enabled)
                return;
            var go = new GameObject("ObjectiveGlow");
            go.layer = 2;
            go.transform.SetParent(source.transform, false);
            // iets groter dan het model, rond het midden van de mesh
            var c = mesh.bounds.center;
            go.transform.localPosition = c * (1f - GlowScale);
            go.transform.localScale = Vector3.one * GlowScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            var mats = new Material[Mathf.Max(1, mesh.subMeshCount)];
            for (var i = 0; i < mats.Length; i++)
                mats[i] = glowMaterial;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            glows.Add(go);
            glowRenderers.Add(r);
        }

        void ClearGlow()
        {
            foreach (var g in glows)
                if (g != null)
                    Destroy(g);
            glows.Clear();
            glowRenderers.Clear();
        }

        void Animate()
        {
            var renderers = current.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(current.position, Vector3.zero);
            var first = true;
            foreach (var r in renderers)
            {
                if (r.gameObject.name == "ObjectiveGlow")
                    continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }

            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            // gloed: zacht pulserend
            var glow = GuideColor * (0.18f + 0.22f * pulse);
            glow.a = 1f;
            block.SetColor(BaseColorId, glow);
            block.SetColor(ColorId, glow);
            foreach (var r in glowRenderers)
                if (r != null)
                    r.SetPropertyBlock(block);

            // ruitje boven het voorwerp: zacht op en neer, draait langzaam
            var top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            marker.position = top + Vector3.up * (0.22f + 0.04f * Mathf.Sin(Time.time * 2.2f));
            marker.rotation = Quaternion.Euler(0f, Time.time * 60f, 0f) * Quaternion.Euler(45f, 0f, 45f);
            marker.localScale = Vector3.one * 0.06f;
            var bright = GuideColor * (1.2f + 0.5f * pulse);
            bright.a = 1f;
            block.SetColor(BaseColorId, bright);
            block.SetColor(ColorId, bright);
            marker.GetComponent<MeshRenderer>().SetPropertyBlock(block);

            markerLight.transform.position = top + Vector3.up * 0.3f;
            markerLight.intensity = 0.9f + 0.5f * pulse;
        }

        // ------------------------------------------------------------------ control hints

        void UpdateHint()
        {
            var text = current != null ? day.ObjectiveHint : null;
            var near = false;
            if (current != null && !string.IsNullOrEmpty(text))
            {
                var renderer = current.GetComponentInChildren<Renderer>();
                var p = renderer != null ? renderer.bounds.center : current.position;
                var flat = p - cam.transform.position;
                flat.y = 0f;
                near = flat.magnitude <= HintRange || day.ObjectiveStageKind == SchoolDay.ObjectiveKind.Look;
            }
            if (!string.IsNullOrEmpty(text) && text != hintText)
            {
                hintPanel?.Destroy();
                hintPanel = new HintPanel(transform, text);
                hintText = text;
                hintAlpha = 0f;
                yaw = cam.transform.eulerAngles.y;
            }
            if (hintPanel == null)
                return;
            hintAlpha = Mathf.MoveTowards(hintAlpha, near && !PhoneHintVisible ? 1f : 0f, Time.deltaTime / FadeSeconds);
            hintPanel.SetAlpha(hintAlpha);
            if (hintAlpha > 0f)
                PlaceInView(hintPanel);
            if (hintAlpha <= 0f && current == null)
            {
                hintPanel.Destroy();
                hintPanel = null;
                hintText = null;
            }
        }

        bool PhoneHintVisible => phoneAlpha > 0.01f;

        void UpdatePhoneHint()
        {
            if (phoneHintDone && phonePanel == null)
                return;
            if (phone == null)
                phone = FindAnyObjectByType<GsmToggleController>();
            if (!phoneHintDone && phone != null && phone.IsVisible && FindAnyObjectByType<WakeUpIntro>() == null)
            {
                phoneHintDone = true;   // één keer: de eerste keer dat de gsm opengaat
                phonePanel = new HintPanel(transform, PhoneHint);
                phoneHintUntil = Time.time + PhoneHintSeconds;
                yaw = cam.transform.eulerAngles.y;
            }
            if (phonePanel == null)
                return;
            phoneAlpha = Mathf.MoveTowards(phoneAlpha, Time.time < phoneHintUntil ? 1f : 0f, Time.deltaTime / FadeSeconds);
            phonePanel.SetAlpha(phoneAlpha);
            if (phoneAlpha > 0f)
                PlaceInView(phonePanel);
            else if (Time.time >= phoneHintUntil)
            {
                phonePanel.Destroy();
                phonePanel = null;
            }
        }

        void PlaceInView(HintPanel panel)
        {
            var eye = cam.transform.position;
            yaw = Mathf.LerpAngle(yaw, cam.transform.eulerAngles.y, 1f - Mathf.Exp(-FollowSpeed * Time.deltaTime));
            var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var d = ReadingComfort.TextDistance;
            panel.Place(eye + dir * d + Vector3.up * (AboveEyes * d), Quaternion.LookRotation(dir, Vector3.up), d);
        }

        void OnDestroy()
        {
            ClearGlow();
            hintPanel?.Destroy();
            phonePanel?.Destroy();
            if (markerMaterial != null)
                Destroy(markerMaterial);
        }
    }
}
