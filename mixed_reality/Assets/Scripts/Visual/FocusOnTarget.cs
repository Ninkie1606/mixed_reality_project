using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRSchool.Interaction;
using VRSchool.Notifications;
using VRSchool.UI;

namespace VRSchool.Visual
{
    /// <summary>
    /// Houdt een doel (bv. de schoolingang) scherp en laat alles wat verder ligt vervagen:
    /// de far-blur van Depth of Field (Gaussian) en de lineaire mist beginnen telkens net achter het doel,
    /// gemeten vanaf de camera. Zo blijft het doel helder, waar de speler ook staat.
    /// Wanneer er zwevende tekst te lezen is (menu, notificatiebanner, gedachte, wake-up intro, tutorialbord of gsm),
    /// zakt de DoF-blur tijdelijk naar 0. DoF kijkt naar de diepte van de scene áchter een pixel: transparante
    /// World Space UI schrijft geen diepte, dus tekst vóór een verre achtergrond werd anders vlekkerig wazig.
    /// </summary>
    public class FocusOnTarget : MonoBehaviour
    {
        [SerializeField] Transform target;
        [SerializeField] Volume volume;
        [Tooltip("Afstand achter het doel die nog volledig scherp blijft (m).")]
        [SerializeField] float sharpMargin = 0.5f;
        [Tooltip("Overgang van scherp naar maximaal vaag (m).")]
        [SerializeField] float blurFalloff = 5f;
        [SerializeField] bool driveFog = true;
        [Tooltip("Afstand achter het doel waarover de mist volledig dicht wordt (m).")]
        [SerializeField] float fogFalloff = 25f;
        [Tooltip("Snelheid waarmee DoF-blur wegzakt zodra HUD-tekst verschijnt.")]
        [SerializeField] float hudBlurFadeOutSpeed = 10f;
        [Tooltip("Snelheid waarmee DoF-blur terugkomt zodra HUD-tekst verdwijnt.")]
        [SerializeField] float hudBlurFadeInSpeed = 3.5f;

        DepthOfField dof;
        Camera cam;
        NotificationHUDView hudView;
        ThoughtSubtitleView subtitleView;
        MainMenuController mainMenu;
        WakeUpIntro intro;
        GsmToggleController gsm;
        float baseMaxRadius = 1.5f;
        float currentMaxRadius;

        void Start()
        {
            // .profile maakt een runtime-kopie: het profiel-asset zelf blijft onaangeroerd.
            if (volume != null && volume.profile.TryGet(out dof))
            {
                baseMaxRadius = dof.gaussianMaxRadius.value;
                currentMaxRadius = IsHudTextVisible() ? 0f : baseMaxRadius;
                ApplyDofRadius();
            }
        }

        void LateUpdate()
        {
            if (target == null)
                return;
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (cam == null)
                return;

            var start = Vector3.Distance(cam.transform.position, target.position) + sharpMargin;
            if (dof != null)
            {
                dof.gaussianStart.value = start;
                dof.gaussianEnd.value = start + blurFalloff;

                bool hudVisible = IsHudTextVisible();
                float targetRadius = hudVisible ? 0f : baseMaxRadius;
                float speed = hudVisible ? hudBlurFadeOutSpeed : hudBlurFadeInSpeed;
                currentMaxRadius = Mathf.MoveTowards(currentMaxRadius, targetRadius, speed * Time.unscaledDeltaTime);
                ApplyDofRadius();
            }
            if (driveFog)
            {
                RenderSettings.fogStartDistance = start;
                RenderSettings.fogEndDistance = start + fogFalloff;
            }
        }

        void ApplyDofRadius()
        {
            dof.gaussianMaxRadius.value = currentMaxRadius;
            dof.active = currentMaxRadius > 0.01f;
        }

        bool IsHudTextVisible()
        {
            if (mainMenu == null) mainMenu = FindAnyObjectByType<MainMenuController>(FindObjectsInactive.Exclude);
            if (mainMenu != null && mainMenu.isActiveAndEnabled && !mainMenu.IsDismissed)
                return true;

            if (hudView == null) hudView = FindAnyObjectByType<NotificationHUDView>(FindObjectsInactive.Exclude);
            if (hudView != null && hudView.IsVisible)
                return true;

            if (subtitleView == null) subtitleView = FindAnyObjectByType<ThoughtSubtitleView>(FindObjectsInactive.Exclude);
            if (subtitleView != null && subtitleView.IsVisible)
                return true;

            // zwart beeld met de quotes (het hoofdmenu ervoor valt al onder mainMenu)
            if (intro == null) intro = FindAnyObjectByType<WakeUpIntro>(FindObjectsInactive.Exclude);
            if (intro != null && intro.IsPlaying)
                return true;

            // deurhint en bewegingshint
            if (HintPanel.AnyVisible)
                return true;

            // pauzemenu en eindscherm: tekst die scherp moet zijn
            if (VRSchool.UI.PauseMenu.IsOpen || VRSchool.Gameplay.StoryFlow.Ended)
                return true;

            if (gsm == null) gsm = FindAnyObjectByType<GsmToggleController>(FindObjectsInactive.Exclude);
            if (gsm != null && gsm.IsVisible)
                return true;

            return false;
        }
    }
}
