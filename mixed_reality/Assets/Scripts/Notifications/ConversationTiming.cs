using System;
using UnityEngine;

namespace VRSchool.Notifications
{
    /// <summary>
    /// Tempo van de gesprekken en gedachten. Bewust rustig: de speler moet alles kunnen lezen
    /// en tussendoor de omgeving kunnen bekijken. Instelbaar op de NotificationManager.
    /// </summary>
    [Serializable]
    public class ConversationTiming
    {
        [Header("Lezen")]
        [Tooltip("Leestijd = basis + per teken, nooit korter dan het minimum.")]
        [Min(0f)] public float readBaseSeconds = 2.5f;
        [Min(0f)] public float readSecondsPerChar = 0.065f;
        [Min(0f)] public float minReadSeconds = 4f;
        [Tooltip("Rust tussen twee teksten van hetzelfde gesprek.")]
        [Min(0f)] public float gapBetweenMessages = 3f;

        [Header("Typen van de jongen")]
        [Tooltip("Nadat de gsm open is, voor het typen begint.")]
        [Min(0f)] public float pauseBeforeTyping = 2f;
        [Min(0f)] public float typeSecondsPerChar = 0.11f;
        [Tooltip("Twijfel nadat de tekst er staat, voor het wissen begint.")]
        [Min(0f)] public float doubtBeforeDelete = 3f;
        [Min(0f)] public float deleteSecondsPerChar = 0.06f;
        [Min(0f)] public float pauseBeforeSend = 1.5f;
        [Tooltip("Na het versturen of wissen.")]
        [Min(0f)] public float pauseAfterTyping = 2.5f;

        [Header("De ander typt (drie puntjes)")]
        [Min(0f)] public float minDotsSeconds = 2.5f;
        [Min(0f)] public float maxDotsSeconds = 5f;
        [Min(0f)] public float dotsSecondsPerChar = 0.05f;

        public float ReadSeconds(string text) =>
            Mathf.Max(minReadSeconds, readBaseSeconds + readSecondsPerChar * Length(text));

        public float DotsSeconds(string text) =>
            Mathf.Clamp(dotsSecondsPerChar * Length(text), minDotsSeconds, Mathf.Max(minDotsSeconds, maxDotsSeconds));

        static int Length(string text) => string.IsNullOrEmpty(text) ? 0 : text.Length;
    }
}
