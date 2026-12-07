#if UNITY_EDITOR
using System.Reflection;
using UnityEngine;
using UnityEngine.XR.Management;

namespace VRSchool.Interaction
{
    /// <summary>
    /// De XR Interaction Simulator start in de editor automatisch en verwijdert dan de echte headset als hoofdtracker:
    /// de camera blijft op de vloer staan en de wereld beweegt mee met je hoofd. Daarom start hij alleen nog
    /// als er geen headset actief is (bv. geen Quest Link). Heeft geen effect op builds.
    /// </summary>
    static class SimulatorOnlyWithoutHeadset
    {
        const string SettingsResource = "XRDeviceSimulatorSettings";
        const string AutoStartField = "m_AutomaticallyInstantiateSimulatorPrefab";

        // BeforeSceneLoad: XR is dan al geïnitialiseerd en de simulator (AfterSceneLoad) is nog niet aangemaakt.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            var xr = XRGeneralSettings.Instance;
            if (xr == null || xr.Manager == null || xr.Manager.activeLoader == null)
                return;   // geen headset: de simulator mag gewoon starten

            // De instellingenklasse van het pakket is internal, vandaar reflectie.
            var settings = Resources.Load<ScriptableObject>(SettingsResource);
            var field = settings != null
                ? settings.GetType().GetField(AutoStartField, BindingFlags.Instance | BindingFlags.NonPublic)
                : null;
            if (field == null)
            {
                Debug.LogWarning("VRSchool: simulatorinstelling niet gevonden; zet de XR Interaction Simulator uit " +
                                 "via Project Settings > XR Plug-in Management > XR Interaction Toolkit.");
                return;
            }
            if (!(bool)field.GetValue(settings))
                return;

            // Alleen in het geheugen uitzetten en na Play terugzetten; het asset op schijf verandert niet.
            field.SetValue(settings, false);
            Application.quitting += Restore;
            Debug.Log("VRSchool: headset actief, XR Interaction Simulator niet gestart.");

            void Restore()
            {
                field.SetValue(settings, true);
                Application.quitting -= Restore;
            }
        }
    }
}
#endif
