using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Interaction;
using VRSchool.Visual;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// Scène 5 ("De gang zonder uitgang"): sluit en vergrendelt de lokaaldeuren langs de hoofdgang en trekt de
    /// gangmist dichterbij zodat de uitgang ver weg en afgesloten aanvoelt.
    /// </summary>
    public class HallwayEndSequence : MonoBehaviour
    {
        [SerializeField] SwingDoor[] hallwayDoors;
        [SerializeField] InteriorZone interiorZone;
        [SerializeField] float scene5FogStart = 16f;
        [SerializeField] float scene5FogEnd = 62f;

        bool activated;

        public event System.Action LockdownActivated;

        public void ActivateHallwayLockdown()
        {
            if (activated)
                return;
            activated = true;

            if (hallwayDoors != null)
            {
                foreach (var door in hallwayDoors)
                {
                    if (door == null)
                        continue;
                    door.SetOpen(false);
                    foreach (var interactable in door.GetComponentsInChildren<XRBaseInteractable>(true))
                        interactable.enabled = false;
                }
            }

            if (interiorZone != null)
                interiorZone.SetInteriorFog(scene5FogStart, scene5FogEnd);

            LockdownActivated?.Invoke();
        }
    }
}
