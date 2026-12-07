using UnityEngine;

namespace VRSchool.Notifications
{
    /// <summary>Wat er met een tekst gebeurt wanneer hij aan de beurt komt.</summary>
    public enum MessageKind
    {
        /// <summary>Bericht van iemand anders (of de agenda): banner en bubbel links op de gsm.</summary>
        Incoming,
        /// <summary>De jongen typt dit en verstuurt het: bubbel rechts.</summary>
        Reply,
        /// <summary>De jongen typt dit en wist het weer.</summary>
        Deleted,
        /// <summary>Gedachte: zwevende ondertitel, niet op de gsm.</summary>
        Thought,
    }

    /// <summary>
    /// ScriptableObject voor het definiëren van een SMS-notificatie.
    /// Eenvoudig aan te maken in de Unity Inspector via Assets > Create > VRSchool > Notification Data.
    /// </summary>
    [CreateAssetMenu(fileName = "NewNotification", menuName = "VRSchool/Notification Data")]
    public class NotificationData : ScriptableObject
    {
        [Header("Soort")]
        public MessageKind kind = MessageKind.Incoming;

        [Tooltip("Met wie dit gesprek is (bijv. 'Mom'); bepaalt wanneer de drie puntjes verschijnen. Leeg = de afzender.")]
        public string contact = "";

        [Tooltip("Alleen bij Reply: de speler drukt zelf op Send.")]
        public bool waitForSend;

        [Tooltip("Extra stilte (s) vóór deze tekst (bijv. de schoolbel).")]
        [Min(0f)] public float pauseBefore;

        [Header("Afzender")]
        [Tooltip("Naam van de afzender, zichtbaar op de bubbel (bijv. 'Mom', 'Lucas'; de speler is 'Noah')")]
        public string sender = "Mom";

        [Tooltip("Kleur van de afzendernaam ter herkenning")]
        public Color senderColor = new Color(0.2f, 0.7f, 1f, 1f);

        [Header("Bericht")]
        [TextArea(2, 5)]
        [Tooltip("De inhoud van het SMS-bericht")]
        public string message = "Don't forget your lunch! Good luck today.";

        [Header("Weergave")]
        [Tooltip("Hoeveel seconden het bericht op het scherm blijft")]
        public float displayDuration = 4.5f;

        [Header("Feedback (Audio & Haptics)")]
        [Tooltip("Optioneel geluidssignaal bij ontvangst")]
        public AudioClip notificationSound;

        [Tooltip("Optionele voice-over (Noah's innerlijke stem) bij deze gedachte of dit bericht.")]
        public AudioClip voiceOver;

        [Tooltip("Trilsignaal sturen naar de VR controllers")]
        public bool triggerHaptics = true;

        [Range(0f, 1f)]
        public float hapticAmplitude = 0.4f;

        [Range(0.05f, 1f)]
        public float hapticDuration = 0.2f;

        /// <summary>Met wie dit gesprek is.</summary>
        public string Contact => string.IsNullOrEmpty(contact) ? sender : contact;
    }
}
