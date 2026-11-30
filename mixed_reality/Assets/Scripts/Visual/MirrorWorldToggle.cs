using UnityEngine;

namespace VRSchool.Visual
{
    /// <summary>
    /// Zet de spiegelwereld (kopieën van de toiletten) alleen aan als de camera in 'area' staat.
    /// De kopieën staan in de lokalen ernaast: zonder dit tekent de Quest ze ook vanuit de bib of de refter.
    /// </summary>
    public class MirrorWorldToggle : MonoBehaviour
    {
        [SerializeField] GameObject mirrorWorld;
        [SerializeField] Bounds area;

        Camera cam;

        void Update()
        {
            if (mirrorWorld == null)
                return;
            if (cam == null)
                cam = Camera.main;
            var on = cam != null && area.Contains(cam.transform.position);
            if (mirrorWorld.activeSelf != on)
                mirrorWorld.SetActive(on);
        }
    }
}
