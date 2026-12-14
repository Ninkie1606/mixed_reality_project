using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;

namespace VRSchool.Editor
{
    /// <summary>
    /// VR-comfort op de XR Origin (Complete XR Origin Set Up Variant), tegen zeeziekte:
    /// - linkerstick: vloeiend lopen, rustiger tempo (1,6 m/s, normaal wandeltempo) en zacht versnellen (ComfortLocomotion);
    /// - rechterstick: vloeiend draaien (45°/s) i.p.v. sprongen van 45°; vooruit duwen = teleporteren (blijft);
    /// - vignette: minder sterk (opening 0,85, zachtere rand) en ook bij het vloeiend draaien.
    /// Opnieuw uitvoeren is veilig.
    /// </summary>
    public static class VRSchoolComfortSetup
    {
        const string RigPath = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";

        const float MoveSpeed = 1.6f;
        const float TurnSpeed = 45f;
        const float Aperture = 0.85f, Feather = 0.35f, Ease = 0.4f;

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

                var vignette = root.GetComponentInChildren<TunnelingVignetteController>(true);
                if (vignette != null)
                {
                    var p = vignette.defaultParameters;
                    p.apertureSize = Aperture;
                    p.featheringEffect = Feather;
                    p.easeInTime = Ease;
                    p.easeOutTime = Ease;
                    vignette.defaultParameters = p;

                    var providers = vignette.locomotionVignetteProviders;
                    foreach (var vp in providers)
                        vp.overrideDefaultParameters = false;
                    if (turn != null && providers.All(vp => vp.locomotionProvider != (LocomotionProvider)turn))
                        providers.Add(new LocomotionVignetteProvider { locomotionProvider = turn, enabled = true });
                    vignette.locomotionVignetteProviders = providers;
                    EditorUtility.SetDirty(vignette);
                    log.AppendLine($"Vignette: opening {Aperture}, rand {Feather}, {providers.Count} providers");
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
