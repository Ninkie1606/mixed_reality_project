#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using VRSchool.Notifications;

namespace VRSchool.Editor
{
    public static class NotificationSampleCreator
    {
        private const string TargetFolder = "Assets/_Project/Data/Notifications";

        [MenuItem("Tools/VRSchool/Maak Voorbeeld SMS Notificaties Aan")]
        public static void CreateSampleNotifications()
        {
            if (!AssetDatabase.IsValidFolder("Assets/_Project"))
            {
                AssetDatabase.CreateFolder("Assets", "_Project");
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data"))
            {
                AssetDatabase.CreateFolder("Assets/_Project", "Data");
            }
            if (!AssetDatabase.IsValidFolder(TargetFolder))
            {
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Notifications");
            }

            CreateOrUpdateAsset("SMS_Fase1_Mama_Ochtend", "Mom", new Color(0.3f, 0.7f, 1f), "Don't forget your lunch! Good luck at school today x", 4.5f);
            CreateOrUpdateAsset("SMS_Fase2_Lucas_Gang", "Lucas", new Color(0.4f, 0.9f, 0.5f), "Where are you? The bell already rang, class is starting!", 4f);
            CreateOrUpdateAsset("SMS_Fase3_Groepswerk_Stress", "Class group", new Color(1f, 0.45f, 0.35f), "Have you finished your part of the presentation? We're still waiting...", 5f);
            CreateOrUpdateAsset("SMS_Fase3_Mama_Zorgen", "Mom", new Color(0.8f, 0.6f, 1f), "Everything okay, sweetie? You seemed so distant this morning. Let me know.", 5f);
            CreateOrUpdateAsset("SMS_Fase5_Lichtpunt_Steun", "Friend", new Color(1f, 0.85f, 0.4f), "No stress about today. Let me know if you want to talk, there's no rush.", 5.5f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[VRSchool] 5 voorbeeld SMS-notificaties succesvol gegenereerd in {TargetFolder}!");
        }

        private static void CreateOrUpdateAsset(string assetName, string sender, Color color, string message, float duration)
        {
            string path = $"{TargetFolder}/{assetName}.asset";
            NotificationData data = AssetDatabase.LoadAssetAtPath<NotificationData>(path);

            if (data == null)
            {
                data = ScriptableObject.CreateInstance<NotificationData>();
                AssetDatabase.CreateAsset(data, path);
            }

            data.sender = sender;
            data.senderColor = color;
            data.message = message;
            data.displayDuration = duration;
            data.triggerHaptics = true;
            data.hapticAmplitude = 0.45f;
            data.hapticDuration = 0.2f;

            EditorUtility.SetDirty(data);
        }
    }
}
#endif
