using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace VRSchool.Editor
{
    /// <summary>
    /// VR-comfort op de XR Origin (Complete XR Origin Set Up Variant), tegen zeeziekte:
    /// - linkerstick: vloeiend lopen, rustiger tempo (1,6 m/s, normaal wandeltempo) en zacht versnellen (ComfortLocomotion);
    /// - rechterstick: vloeiend draaien (45°/s) i.p.v. sprongen van 45°; vooruit duwen = teleporteren (blijft);
    /// - teleport: de boog komt op vlakke vloer nooit verder dan 10 m;
    /// - vignette: uit, het beeld verdonkert niet bij bewegen of draaien.
    /// Opnieuw uitvoeren is veilig.
    /// </summary>
    public static class VRSchoolComfortSetup
    {
        const string RigPath = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";

        const float MoveSpeed = 1.6f;
        const float TurnSpeed = 45f;
        // Worpsnelheid van de teleportboog (9,8 m/s² zwaartekracht): landt op vlakke vloer op hoogstens 9,0 m (hand op 1,2 m)
        // tot 9,8 m (hand op 2,1 m). Hoger zetten = verder dan 10 m.
        const float TeleportVelocity = 8.8f;

        [MenuItem("VR School/VR-comfort instellen (XR Origin)")]
        public static void ApplyMenu() => Debug.Log(Apply());

        public static string Apply()
        {
            var log = new StringBuilder();
            var root = PrefabUtility.LoadPrefabContents(RigPath);
            try
            {
                foreach (var manager in root.GetComponentsInChildren<MonoBehaviour>(true)
                             .Where(m => m.GetType().Name == "ControllerInputActionManager"))
                {
                    var so = new SerializedObject(manager);
                    var right = manager.gameObject.name.Contains("Right");
                    // links: vloeiend lopen; rechts: vloeiend draaien + teleport
                    so.FindProperty("m_SmoothMotionEnabled").boolValue = !right;
                    so.FindProperty("m_SmoothTurnEnabled").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"{manager.gameObject.name}: smooth motion {!right}, smooth turn aan");
                }

                var move = root.GetComponentInChildren<ContinuousMoveProvider>(true);
                if (move != null)
                    move.moveSpeed = MoveSpeed;
                var turn = root.GetComponentInChildren<ContinuousTurnProvider>(true);
                if (turn != null)
                    turn.turnSpeed = TurnSpeed;

                // SetActive i.p.v. verwijderen: zo is de vignette later met één vinkje terug te zetten
                var vignette = root.GetComponentInChildren<TunnelingVignetteController>(true);
                if (vignette != null)
                {
                    vignette.gameObject.SetActive(false);
                    log.AppendLine("Vignette bij bewegen: uit");
                }

                var teleportLayer = InteractionLayerMask.GetMask("Teleport");
                foreach (var ray in root.GetComponentsInChildren<XRRayInteractor>(true)
                             .Where(r => r.interactionLayers.value == teleportLayer))
                {
                    ray.velocity = TeleportVelocity;
                    log.AppendLine($"{ray.transform.parent.name}: teleportstraal {TeleportVelocity} m/s (max. 10 m)");
                }

                PrefabUtility.SaveAsPrefabAsset(root, RigPath);
                log.Insert(0, $"VR-comfort ingesteld op {RigPath}: lopen {MoveSpeed} m/s, draaien {TurnSpeed}°/s\n");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return log.ToString();
        }
    }
}
