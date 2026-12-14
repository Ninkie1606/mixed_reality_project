using System;
using UnityEngine;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Tempo van de gesprekken en gedachten. Afgesteld op een experience van ongeveer 8 minuten:
    /// elke tekst blijft lang genoeg staan om te lezen (minstens 3 s), maar de pauzes ertussen zijn kort.
    /// Instelbaar op de NotificationManager.
    /// </summary>
    [Serializable]
    public class ConversationTiming
    {
        [Header("Lezen")]
        [Tooltip("Leestijd = basis + per teken, nooit korter dan het minimum.")]
        [Min(0f)] public float readBaseSeconds = 1.5f;
        [Min(0f)] public float readSecondsPerChar = 0.05f;
        [Min(0f)] public float minReadSeconds = 3f;
        [Tooltip("Rust tussen twee teksten van hetzelfde gesprek.")]
        [Min(0f)] public float gapBetweenMessages = 1f;

        [Header("Typen van de jongen")]
        [Tooltip("Nadat de gsm open is, voor het typen begint.")]
        [Min(0f)] public float pauseBeforeTyping = 1f;
        [Min(0f)] public float typeSecondsPerChar = 0.06f;
        [Tooltip("Twijfel nadat de tekst er staat, voor het wissen begint.")]
        [Min(0f)] public float doubtBeforeDelete = 1.5f;
        [Min(0f)] public float deleteSecondsPerChar = 0.03f;
        [Min(0f)] public float pauseBeforeSend = 1f;
        [Tooltip("Na het versturen of wissen.")]
        [Min(0f)] public float pauseAfterTyping = 1f;

        [Header("De ander typt (drie puntjes)")]
        [Min(0f)] public float minDotsSeconds = 1.5f;
        [Min(0f)] public float maxDotsSeconds = 3f;
        [Min(0f)] public float dotsSecondsPerChar = 0.04f;

        public float ReadSeconds(string text) =>
            Mathf.Max(minReadSeconds, readBaseSeconds + readSecondsPerChar * Length(text));

        public float DotsSeconds(string text) =>
            Mathf.Clamp(dotsSecondsPerChar * Length(text), minDotsSeconds, Mathf.Max(minDotsSeconds, maxDotsSeconds));

        static int Length(string text) => string.IsNullOrEmpty(text) ? 0 : text.Length;
    }
}
