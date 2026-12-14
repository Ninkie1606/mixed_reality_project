using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VRSchool.Notifications;
using VRSchool.UI;

namespace VRSchool.Visual
{
    /// <summary>
    /// Houdt een doel (bv. de schoolingang) scherp en laat alles wat verder ligt vervagen:
    /// de far-blur van Depth of Field (Gaussian) en de lineaire mist beginnen telkens net achter het doel,
    /// gemeten vanaf de camera. Zo blijft het doel helder, waar de speler ook staat.
    /// Wanneer een zwevend HUD-venster (menu, notificatiebanner of gedachte) zichtbaar is, zakt de
    /// DoF-blur tijdelijk naar 0 zodat transparante World Space UI-tekst altijd haarscherp blijft.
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

            return false;
        }
    }
}
