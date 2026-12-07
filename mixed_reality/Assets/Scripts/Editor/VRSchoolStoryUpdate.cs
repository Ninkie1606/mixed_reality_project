using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRSchool.Gameplay;
using VRSchool.Notifications;

namespace VRSchool.Editor
{
    /// <summary>
    /// Werkt in een bestaande Main-scene alleen de schooldag en de gsm bij: vervangt Systems/SchoolDay en
    /// Systems/GSM_HUD en koppelt de Fase 2-overgang en de vergrendeling van scène 5 (HallwayEndSequence) opnieuw.
    /// Andere zelf toegevoegde koppelingen op de oude SchoolDay gaan verloren. De rest van de scene blijft zoals hij is
    /// (in tegenstelling tot "Build Main Scene"). Het ingestelde tempo (Inspector) blijft behouden;
    /// andere handmatige aanpassingen binnen die twee objecten niet.
    /// Weigert als de scene niet-opgeslagen wijzigingen heeft, en slaat daarna op.
    /// </summary>
    public static class VRSchoolStoryUpdate
    {
        const string MainPath = "Assets/Scenes/Main.unity";

        [MenuItem("VR School/Schooldag en gsm bijwerken (Main)")]
        public static void UpdateMenu() => Debug.Log(UpdateMain());

        /// <summary>Zet alleen de teksten van de bestaande naambordjes gelijk met VRSchoolMainSceneBuilder (Engels).</summary>
        [MenuItem("VR School/Naambordjes bijwerken (Main)")]
        public static void UpdateSignsMenu() => Debug.Log(UpdateRoomSigns());

        public static string UpdateRoomSigns()
        {
            var problem = CheckMain(out var scene);
            if (problem != null)
                return problem;
            var labels = scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<TMPro.TextMeshPro>(true))
                .Where(t => t.name == "Label" && t.transform.parent != null && t.transform.parent.name.StartsWith("Sign_"))
                .ToArray();
            var count = 0;
            foreach (var label in labels)
                if (VRSchoolMainSceneBuilder.RoomSignNames.TryGetValue(label.transform.parent.name.Substring("Sign_".Length), out var text))
                {
                    label.text = text;
                    EditorUtility.SetDirty(label);
                    count++;
                }
            if (count == 0)
                return "!! Geen naambordjes gevonden. Niets aangepast.";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"{count} naambordjes bijgewerkt; scene opgeslagen: {MainPath}";
        }

        static string CheckMain(out Scene scene)
        {
            scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "!! Stop eerst de Play-modus.";
            if (scene.path != MainPath)
                return $"!! Open eerst {MainPath} (actieve scene: {scene.path}).";
            if (scene.isDirty)
                return $"!! {MainPath} heeft niet-opgeslagen wijzigingen: sla ze op (of gooi ze weg) en voer dit opnieuw uit. Niets aangepast.";
            return null;
        }

        public static string UpdateMain()
        {
            var problem = CheckMain(out var scene);
            if (problem != null)
                return problem;
            var systems = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Systems")?.transform;
            if (systems == null)
                return "!! Geen 'Systems' in de scene. Niets aangepast.";

            var log = new StringBuilder();
            var oldDay = systems.GetComponentInChildren<SchoolDay>(true);
            var oldManager = systems.GetComponentInChildren<NotificationManager>(true);
            var dayTiming = oldDay != null && oldDay.Timing != null ? JsonUtility.ToJson(oldDay.Timing) : null;
            var chatTiming = oldManager != null && oldManager.Timing != null ? JsonUtility.ToJson(oldManager.Timing) : null;

            var transition = systems.GetComponentInChildren<Phase2Transition>(true);
            if (transition != null)
                for (var i = transition.onTriggered.GetPersistentEventCount() - 1; i >= 0; i--)
                {
                    var target = transition.onTriggered.GetPersistentTarget(i);
                    if (target == null || target is SchoolDay)
                        UnityEventTools.RemovePersistentListener(transition.onTriggered, i);
                }

            foreach (var name in new[] { "SchoolDay", "GSM_HUD" })
            {
                var old = systems.Find(name);
                if (old != null)
                    Object.DestroyImmediate(old.gameObject);
            }

            VRSchoolDayBuilder.Add(systems, log);
            VRSchoolGsmSetup.AddToScene(scene, log);

            var day = systems.GetComponentInChildren<SchoolDay>(true);
            var manager = systems.GetComponentInChildren<NotificationManager>(true);
            if (day == null || manager == null)
                return log + "!! Opbouw mislukt; de scene is NIET opgeslagen (heropen hem om de wijzigingen weg te gooien).";
            if (dayTiming != null)
                JsonUtility.FromJsonOverwrite(dayTiming, day.Timing);
            if (chatTiming != null)
                JsonUtility.FromJsonOverwrite(chatTiming, manager.Timing);

            var lockdown = systems.GetComponentInChildren<HallwayEndSequence>(true);
            if (lockdown == null)
                log.AppendLine("!! Geen HallwayEndSequence in de scene: de gang gaat in scène 5 niet op slot.");
            else if (VRSchoolDayBuilder.ConnectHallwayLockdown(day, lockdown))
                log.AppendLine("HallwayEndSequence gekoppeld aan de aankomst in scène 5.");
            else
                return log + "!! Stap voor scène 5 niet gevonden voor HallwayEndSequence; de scene is NIET opgeslagen (heropen hem om de wijzigingen weg te gooien).";

            VRSchoolAudioSetup.AddToMainScene(scene, log);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Scene opgeslagen: {MainPath}");
            return log.ToString();
        }
    }
}
