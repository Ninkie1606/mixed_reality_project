using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using VRSchool.Gameplay;
using VRSchool.Interaction;
using VRSchool.Notifications;
using VRSchool.Visual;

namespace VRSchool.Audio
{
    /// <summary>
    /// Centrale audio-regisseur voor de schooldag: stuurt de AudioMixer-snapshots (Reality, Dissociation,
    /// Toilet_isolation, Relief), de omgevingslagen, de 3D-ruimtegeluiden (schoolbel, dichtslaande deuren,
    /// leerkracht, bordkrijt, klok, vrienden in de refter) en de innerlijke lagen (ademhaling, hartslag,
    /// tinnitus en tussen-scène voice-overs) volgens docs/verhaal/verhaal_en_berichten.md.
    /// </summary>
    public class SchoolAudioDirector : MonoBehaviour
    {
        [Header("Audio Mixer & Snapshots")]
        [SerializeField] private AudioMixer mixer;
        [SerializeField] private AudioMixerGroup masterGroup;
        [SerializeField] private AudioMixerGroup worldGroup;
        [SerializeField] private AudioMixerGroup innerGroup;
        [SerializeField] private AudioMixerGroup droneGroup;
        [SerializeField] private AudioMixerSnapshot realitySnapshot;
        [SerializeField] private AudioMixerSnapshot dissociationSnapshot;
        [SerializeField] private AudioMixerSnapshot toiletIsolationSnapshot;
        [SerializeField] private AudioMixerSnapshot reliefSnapshot;

        [Header("Scene-systemen")]
        [SerializeField] private SchoolDay schoolDay;
        [SerializeField] private Phase2Transition phase2Transition;
        [SerializeField] private HallwayEndSequence hallwayEndSequence;
        [SerializeField] private NotificationManager notificationManager;
        [SerializeField] private GsmToggleController gsm;
        [SerializeField] private PlayerFootstepAudio footstepAudio;
        [SerializeField] private SwingDoor[] bathroomStallDoors;

        [Header("2D Loops")]
        [SerializeField] private AudioSource outdoorAmbienceSource;
        [SerializeField] private AudioSource hallwayAmbienceSource;
        [SerializeField] private AudioSource subDroneSource;
        [SerializeField] private AudioSource tiredBreathingSource;
        [SerializeField] private AudioSource heavyBreathingSource;
        [SerializeField] private AudioSource heartbeatSource;
        [SerializeField] private AudioSource tinnitusSource;
        [SerializeField] private AudioSource bookPagesSource;

        [Header("Ademhaling (losse clips & pauzes)")]
        [SerializeField] private AudioClip[] tiredBreathingClips;
        [SerializeField] private AudioClip[] heavyBreathingClips;
        [Tooltip("Standaard wachttijd (min, max in s) tussen vermoeide ademhalingen/zuchten.")]
        [SerializeField] private Vector2 tiredPauseRange = new Vector2(6f, 12f);
        [Tooltip("Standaard wachttijd (min, max in s) tussen zwaardere ademhalingen.")]
        [SerializeField] private Vector2 heavyPauseRange = new Vector2(2.8f, 5.8f);
        [Tooltip("Subtiele toonhoogte-variatie per ademhaling.")]
        [SerializeField] private Vector2 breathingPitchRange = new Vector2(0.96f, 1.04f);

        [Header("2D One-shots & Extra Voice-Overs")]
        [SerializeField] private AudioSource oneShot2DSource;
        [SerializeField] private AudioClip sitClothesImpactClip;
        [SerializeField] private AudioClip scene1ClosingVoClip;
        [SerializeField] private AudioClip scene2ClosingVoClip;

        [Header("3D Scene-geankerde Bronnen")]
        [SerializeField] private AudioSource schoolBellSource;
        [Tooltip("Leeg = er wordt een zachte schoolbel in de verte gesynthetiseerd.")]
        [SerializeField] private AudioClip schoolBellClip;
        [SerializeField] private AudioSource frontDoorSlamSource;
        [SerializeField] private AudioClip doorSlamClip;
        [SerializeField] private AudioClip doorLockClip;
        [SerializeField] private AudioSource classroomTeacherSource;
        [SerializeField] private AudioSource classroomChalkSource;
        [SerializeField] private AudioSource classroomClockSource;
        [SerializeField] private AudioSource cafeteriaFriendsSource;
        [SerializeField] private AudioClip friendsHeyClip;
        [SerializeField] private AudioClip friendsComingClip;
        [SerializeField] private AudioClip friendsLeaveHimClip;
        [SerializeField] private AudioSource hallwayLockdownSource;

        private class FadeTarget
        {
            public AudioSource source;
            public float targetVolume;
            public float fadeRate;
            public bool keepPlayingWhenZero;
        }

        private class BreathingChannel
        {
            public AudioSource source;
            public AudioClip[] clips;
            public float targetVolume;
            public float currentVolume;
            public float fadeRate = 0.2f;
            public float minPause = 5f;
            public float maxPause = 10f;
            public float pauseRemaining;
            public int lastClipIndex = -1;
        }

        private readonly List<FadeTarget> fadeTargets = new List<FadeTarget>();
        private BreathingChannel tiredBreathing;
        private BreathingChannel heavyBreathing;
        private Coroutine scene2ArcRoutine;
        private Coroutine tinnitusRoutine;
        private Coroutine sitFallbackRoutine;
        private bool scene4Active;
        private bool sitImpactPlayed;
        private bool lockdownPlayed;
        private bool phase2Handled;

        public AudioMixerGroup InnerGroup => innerGroup;
        public AudioMixerGroup WorldGroup => worldGroup;
        public AudioMixerGroup MasterGroup => masterGroup;
        public AudioMixerGroup DroneGroup => droneGroup;

        private void Awake()
        {
            RegisterLoop(outdoorAmbienceSource);
            RegisterLoop(hallwayAmbienceSource);
            RegisterLoop(subDroneSource, keepPlayingWhenZero: true);
            tiredBreathing = InitBreathingChannel(tiredBreathingSource, tiredBreathingClips, tiredPauseRange);
            heavyBreathing = InitBreathingChannel(heavyBreathingSource, heavyBreathingClips, heavyPauseRange);
            RegisterLoop(heartbeatSource);
            if (tinnitusSource != null)
            {
                tinnitusSource.loop = false;
                tinnitusSource.playOnAwake = false;
                tinnitusSource.volume = 0f;
            }
            RegisterLoop(bookPagesSource);
            RegisterLoop(classroomTeacherSource);
            RegisterLoop(classroomChalkSource);
            RegisterLoop(classroomClockSource);
        }

        private void OnEnable()
        {
            if (schoolDay != null)
            {
                schoolDay.PrologueStarted += OnPrologueStarted;
                schoolDay.StepStarted += OnStepStarted;
                schoolDay.StepArrived += OnStepArrived;
                schoolDay.StepCompleted += OnStepCompleted;
                schoolDay.DayCompleted += OnDayCompleted;
            }
            if (phase2Transition != null)
                phase2Transition.onTriggered.AddListener(OnPhase2Triggered);
            if (hallwayEndSequence != null)
                hallwayEndSequence.LockdownActivated += OnHallwayLockdownActivated;

            NotificationManager.MessageStarted += OnMessageStarted;
            NotificationManager.MessageCommitted += OnMessageCommitted;
            NotificationManager.MessageCompleted += OnMessageCompleted;

            if (bathroomStallDoors != null)
            {
                foreach (var door in bathroomStallDoors)
                    if (door != null)
                        door.Closed += OnBathroomStallClosed;
            }
        }

        private void OnDisable()
        {
            if (schoolDay != null)
            {
                schoolDay.PrologueStarted -= OnPrologueStarted;
                schoolDay.StepStarted -= OnStepStarted;
                schoolDay.StepArrived -= OnStepArrived;
                schoolDay.StepCompleted -= OnStepCompleted;
                schoolDay.DayCompleted -= OnDayCompleted;
            }
            if (phase2Transition != null)
                phase2Transition.onTriggered.RemoveListener(OnPhase2Triggered);
            if (hallwayEndSequence != null)
                hallwayEndSequence.LockdownActivated -= OnHallwayLockdownActivated;

            NotificationManager.MessageStarted -= OnMessageStarted;
            NotificationManager.MessageCommitted -= OnMessageCommitted;
            NotificationManager.MessageCompleted -= OnMessageCompleted;

            if (bathroomStallDoors != null)
            {
                foreach (var door in bathroomStallDoors)
                    if (door != null)
                        door.Closed -= OnBathroomStallClosed;
            }
        }

        private void Start()
        {
            TransitionSnapshot(realitySnapshot, 0f);

            if (subDroneSource != null && subDroneSource.clip != null)
            {
                subDroneSource.volume = 0.65f;
                if (!subDroneSource.isPlaying)
                    subDroneSource.Play();
            }

            if (footstepAudio != null)
                footstepAudio.SetSceneFootstepMultiplier(0.5f);

            StartCoroutine(WaitForIntroAndStartOutdoor());
        }

        private IEnumerator WaitForIntroAndStartOutdoor()
        {
            yield return null;
            while (FindAnyObjectByType<WakeUpIntro>() != null)
                yield return null;

            if (!phase2Handled)
                SetTargetVolume(outdoorAmbienceSource, 0.32f, 0.25f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < fadeTargets.Count; i++)
            {
                var entry = fadeTargets[i];
                var src = entry.source;
                if (src == null || src.clip == null) continue;

                if (entry.targetVolume > 0.001f && !src.isPlaying)
                    src.Play();

                if (!Mathf.Approximately(src.volume, entry.targetVolume))
                    src.volume = Mathf.MoveTowards(src.volume, entry.targetVolume, entry.fadeRate * dt);

                if (!entry.keepPlayingWhenZero && entry.targetVolume <= 0.0001f && src.volume <= 0.0005f && src.isPlaying)
                    src.Pause();
            }

            UpdateBreathingChannel(tiredBreathing, dt);
            UpdateBreathingChannel(heavyBreathing, dt);
        }

        // ------------------------------------------------------------------ Verhaalmomenten

        private void OnPrologueStarted()
        {
            // Beat 0.1: de jongen staat voor de poort, de schoolbel klinkt in de verte.
            if (!phase2Handled)
                SetTargetVolume(outdoorAmbienceSource, 0.32f, 0.3f);
            SetBreathing(tiredBreathing, 0.17f, 0.15f, 7f, 13f);
            PlaySchoolBell();
        }

        private void OnPhase2Triggered()
        {
            if (phase2Handled) return;
            phase2Handled = true;

            // Voordeur slaat dicht en gaat op slot; buitengeluid valt abrupt weg.
            if (frontDoorSlamSource != null && doorSlamClip != null)
            {
                frontDoorSlamSource.pitch = 0.80f;
                frontDoorSlamSource.PlayOneShot(doorSlamClip, 0.95f);
                if (doorLockClip != null)
                    StartCoroutine(PlayDelayedOneShot(frontDoorSlamSource, doorLockClip, 0.35f, 0.85f, 0.75f));
            }

            SetTargetVolume(outdoorAmbienceSource, 0f, 8f);
            SetTargetVolume(hallwayAmbienceSource, 0.34f, 0.3f);
        }

        // De stappen worden op naam herkend (zie VRSchoolDayBuilder), niet op nummer: zo kloppen de geluiden ook
        // als er stappen bijkomen of van plaats wisselen.
        private string StepName(int stepIndex) => schoolDay != null ? schoolDay.GetStepName(stepIndex) : null;

        private void OnStepStarted(int stepIndex)
        {
            switch (StepName(stepIndex))
            {
                case "Kantoor":
                case "Klas":
                    break;

                case "Toilet": // Naar de toiletten (Scène 4)
                    SetTargetVolume(heartbeatSource, 0.18f, 0.1f);
                    SetTargetVolume(hallwayAmbienceSource, 0.22f, 0.2f);
                    break;

                case "Klas_B": // Na de toiletten: terug de gang in, naar de toets
                    LeaveToilet();
                    LeaveRoom();
                    TransitionSnapshot(dissociationSnapshot, 3.0f);
                    break;

                case "Gang_Einde": // Naar de eindeloze gang (Scène 5)
                    LeaveToilet();
                    LeaveRoom();
                    TransitionSnapshot(dissociationSnapshot, 4.0f);
                    SetTargetVolume(hallwayAmbienceSource, 0.14f, 0.15f);
                    SetBreathing(heavyBreathing, 0.28f, 0.15f, 4.2f, 7.8f);
                    SetTargetVolume(heartbeatSource, 0.22f, 0.15f);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(1.05f);
                    break;

                default: // Uit een lokaal terug de gang in (computerlokaal, bib, refter, leraarskamer)
                    LeaveRoom();
                    break;
            }
        }

        /// <summary>Het lokaal uit, de gang in: klasgeluiden en bladzijden weg, de klok zacht op de achtergrond.</summary>
        private void LeaveRoom()
        {
            StopScene2Arc();
            SetTargetVolume(classroomTeacherSource, 0f, 0.25f);
            SetTargetVolume(classroomChalkSource, 0f, 0.3f);
            SetTargetVolume(bookPagesSource, 0f, 0.3f);
            SetTargetVolume(classroomClockSource, 0.12f, 0.2f);
            SetTargetVolume(hallwayAmbienceSource, 0.24f, 0.2f);
            if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(1.0f);
        }

        private void LeaveToilet()
        {
            scene4Active = false;
            if (sitFallbackRoutine != null)
            {
                StopCoroutine(sitFallbackRoutine);
                sitFallbackRoutine = null;
            }
        }

        /// <summary>De tikkende klok verhuist naar de klok van het lokaal waar de speler binnenkomt (als er een hangt).</summary>
        private void MoveClockTo(int stepIndex)
        {
            if (classroomClockSource == null || schoolDay == null)
                return;
            var area = schoolDay.GetStepArea(stepIndex);
            if (area == null)
                return;
            var bounds = area.bounds;
            foreach (var clock in FindObjectsByType<VRSchool.Interaction.WallClock>(FindObjectsSortMode.None))
            {
                if (!bounds.Contains(clock.transform.position))
                    continue;
                classroomClockSource.transform.position = clock.transform.position;
                return;
            }
        }

        private void OnStepArrived(int stepIndex)
        {
            switch (StepName(stepIndex))
            {
                case "Gang_Ochtend": // Scène 1: De lege schoolgang
                    TransitionSnapshot(realitySnapshot, 1.5f);
                    SetTargetVolume(hallwayAmbienceSource, 0.34f, 0.3f);
                    SetBreathing(tiredBreathing, 0.24f, 0.2f, 6f, 11f);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(1.0f);
                    break;

                case "Kantoor": // Scène 1b: Het kantoor, stil en leeg
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.5f);
                    SetTargetVolume(hallwayAmbienceSource, 0.12f, 0.2f);
                    SetBreathing(tiredBreathing, 0.20f, 0.15f, 7f, 12f);
                    break;

                case "Klas": // Scène 2: Het klaslokaal waar de tijd lijkt stil te staan
                    MoveClockTo(stepIndex);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.45f);
                    SetTargetVolume(hallwayAmbienceSource, 0.10f, 0.2f);
                    SetTargetVolume(classroomTeacherSource, 0.78f, 0.35f);
                    SetTargetVolume(classroomChalkSource, 0.42f, 0.25f);
                    SetTargetVolume(bookPagesSource, 0.22f, 0.2f);
                    SetTargetVolume(classroomClockSource, 0.22f, 0.2f);
                    SetBreathing(tiredBreathing, 0.20f, 0.15f, 7f, 12f);
                    StopScene2Arc();
                    scene2ArcRoutine = StartCoroutine(Scene2DissociationArc());
                    break;

                case "Computerlokaal": // Scène 2b: Groepswerk zonder hem
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.45f);
                    SetTargetVolume(hallwayAmbienceSource, 0.10f, 0.2f);
                    SetTargetVolume(heartbeatSource, 0.14f, 0.1f);
                    SetBreathing(tiredBreathing, 0.18f, 0.15f, 7f, 12f);
                    break;

                case "Bibliotheek": // Scène 2c: Studie-uur, dezelfde zin vijf keer lezen
                    MoveClockTo(stepIndex);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.4f);
                    SetTargetVolume(hallwayAmbienceSource, 0.06f, 0.2f);
                    SetTargetVolume(bookPagesSource, 0.20f, 0.2f);
                    SetTargetVolume(classroomClockSource, 0.18f, 0.2f);
                    SetBreathing(tiredBreathing, 0.16f, 0.15f, 8f, 13f);
                    break;

                case "Eetzaal": // Scène 3: De eindeloze eetzaal
                    TransitionSnapshot(dissociationSnapshot, 3.0f);
                    SetTargetVolume(classroomClockSource, 0f, 0.2f);
                    SetTargetVolume(hallwayAmbienceSource, 0.08f, 0.15f);
                    SetBreathing(tiredBreathing, 0.12f, 0.15f, 8f, 14f);
                    SetTargetVolume(heartbeatSource, 0.30f, 0.12f);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.45f);
                    StartCoroutine(PlayFriendsCueDelayed(friendsHeyClip, 1.2f, 0.85f));
                    break;

                case "Toilet": // Scène 4: Het toilet als een plek om te verdwijnen
                    scene4Active = true;
                    sitImpactPlayed = false;
                    TransitionSnapshot(toiletIsolationSnapshot, 3.5f);
                    SetTargetVolume(hallwayAmbienceSource, 0f, 0.3f);
                    SetBreathing(tiredBreathing, 0f, 0.25f, tiredPauseRange.x, tiredPauseRange.y);
                    SetBreathing(heavyBreathing, 0.36f, 0.2f, heavyPauseRange.x, heavyPauseRange.y);
                    SetTargetVolume(heartbeatSource, 0.20f, 0.15f);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.40f);
                    if (gsm != null) gsm.SetUseAltTyping(true);
                    if (sitFallbackRoutine != null) StopCoroutine(sitFallbackRoutine);
                    sitFallbackRoutine = StartCoroutine(ToiletSitFallbackRoutine());
                    break;

                case "Klas_B": // Scène 4b: De toets; de klok tikt luid, het hart klopt mee
                    MoveClockTo(stepIndex);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.45f);
                    SetTargetVolume(hallwayAmbienceSource, 0.06f, 0.2f);
                    SetTargetVolume(classroomClockSource, 0.32f, 0.2f);
                    SetTargetVolume(heartbeatSource, 0.28f, 0.12f);
                    SetBreathing(heavyBreathing, 0.20f, 0.15f, 5f, 9f);
                    break;

                case "Leraarskamer": // Scène 4c: Een lege leraarskamer
                    MoveClockTo(stepIndex);
                    if (footstepAudio != null) footstepAudio.SetSceneFootstepMultiplier(0.5f);
                    SetTargetVolume(hallwayAmbienceSource, 0.05f, 0.2f);
                    SetTargetVolume(classroomClockSource, 0.16f, 0.2f);
                    SetTargetVolume(heartbeatSource, 0.20f, 0.12f);
                    break;

                case "Gang_Einde": // Scène 5: De gang zonder uitgang
                    if (hallwayEndSequence == null)
                        OnHallwayLockdownActivated();
                    if (gsm != null) gsm.SetUseAltTyping(true);
                    break;
            }
        }

        private void OnStepCompleted(int stepIndex)
        {
            switch (StepName(stepIndex))
            {
                case "Gang_Ochtend": // Na Scène 1: "Why does everything take so much effort lately..."
                    if (notificationManager != null && scene1ClosingVoClip != null)
                        notificationManager.PlayVoiceOver(scene1ClosingVoClip);
                    break;

                case "Klas": // Na Scène 2: "Everyone else seems to be moving forward..."
                    if (notificationManager != null && scene2ClosingVoClip != null)
                        notificationManager.PlayVoiceOver(scene2ClosingVoClip);
                    break;
            }
        }

        private void OnDayCompleted()
        {
            SetBreathing(tiredBreathing, 0.10f, 0.08f, 10f, 16f);
        }

        private void OnHallwayLockdownActivated()
        {
            if (lockdownPlayed) return;
            lockdownPlayed = true;

            if (hallwayLockdownSource != null && doorSlamClip != null)
                StartCoroutine(PlayHallwayLockdownRoutine());

            SetTargetVolume(hallwayAmbienceSource, 0.05f, 0.15f);
        }

        private void OnBathroomStallClosed(SwingDoor door)
        {
            if (!scene4Active || sitImpactPlayed) return;
            TriggerToiletSitImpact();
        }

        private void TriggerToiletSitImpact()
        {
            if (sitImpactPlayed) return;
            sitImpactPlayed = true;
            if (sitFallbackRoutine != null)
            {
                StopCoroutine(sitFallbackRoutine);
                sitFallbackRoutine = null;
            }
            if (oneShot2DSource != null && sitClothesImpactClip != null)
                oneShot2DSource.PlayOneShot(sitClothesImpactClip, 0.55f);
            TransitionSnapshot(toiletIsolationSnapshot, 1.5f);
        }

        private void OnMessageStarted(NotificationData data)
        {
            if (data == null) return;
            if (data.name == "5_Antwoord_Eerlijk")
                SetTargetVolume(heartbeatSource, 0.30f, 0.12f);
        }

        private void OnMessageCommitted(NotificationData data)
        {
            if (data == null) return;
            if (data.name == "5_Antwoord_Eerlijk")
            {
                // Speler drukt op Send bij het eerlijke bericht (5.7): overgang naar Relief.
                TransitionSnapshot(reliefSnapshot, 5.0f);
                SetBreathing(heavyBreathing, 0f, 0.15f, heavyPauseRange.x, heavyPauseRange.y);
                SetTargetVolume(heartbeatSource, 0f, 0.15f);
                SetBreathing(tiredBreathing, 0.14f, 0.10f, 8f, 14f);
                SetTargetVolume(hallwayAmbienceSource, 0.14f, 0.10f);
            }
        }

        private void OnMessageCompleted(NotificationData data)
        {
            if (data == null) return;
            if (data.name == "3_Lucas_KomZitten" && cafeteriaFriendsSource != null && friendsComingClip != null)
                cafeteriaFriendsSource.PlayOneShot(friendsComingClip, 0.85f);
            else if (data.name == "3_Lucas_WeetOnsTeVinden" && cafeteriaFriendsSource != null && friendsLeaveHimClip != null)
                cafeteriaFriendsSource.PlayOneShot(friendsLeaveHimClip, 0.85f);
        }

        // ------------------------------------------------------------------ Coroutines

        private IEnumerator Scene2DissociationArc()
        {
            yield return new WaitForSeconds(6f);
            TransitionSnapshot(dissociationSnapshot, 10f);
            SetTargetVolume(classroomTeacherSource, 0.30f, 0.05f);
            SetTargetVolume(classroomChalkSource, 0.12f, 0.04f);
            SetTargetVolume(bookPagesSource, 0.05f, 0.03f);
            SetTargetVolume(classroomClockSource, 0.78f, 0.07f);
            if (tinnitusRoutine != null) StopCoroutine(tinnitusRoutine);
            tinnitusRoutine = StartCoroutine(PlayTinnitusOnce());
            scene2ArcRoutine = null;
        }

        private IEnumerator PlayTinnitusOnce()
        {
            if (tinnitusSource == null || tinnitusSource.clip == null) yield break;

            tinnitusSource.Stop();
            tinnitusSource.loop = false;
            tinnitusSource.volume = 0f;
            float startTime = tinnitusSource.clip.length > 5f ? 2.5f : 0f;
            tinnitusSource.time = startTime;
            tinnitusSource.Play();

            float available = Mathf.Max(2f, tinnitusSource.clip.length - startTime - 0.15f);
            float fadeIn = Mathf.Min(5.0f, available * 0.52f);
            float fadeOut = Mathf.Min(2.0f, available * 0.24f);
            float hold = Mathf.Max(0.5f, available - fadeIn - fadeOut);
            const float peakVol = 0.11f;

            for (float t = 0f; t < fadeIn; t += Time.deltaTime)
            {
                tinnitusSource.volume = Mathf.Lerp(0f, peakVol, t / fadeIn);
                yield return null;
            }
            tinnitusSource.volume = peakVol;

            if (hold > 0f)
                yield return new WaitForSeconds(hold);

            for (float t = 0f; t < fadeOut; t += Time.deltaTime)
            {
                tinnitusSource.volume = Mathf.Lerp(peakVol, 0f, t / fadeOut);
                yield return null;
            }
            tinnitusSource.volume = 0f;
            tinnitusSource.Stop();
            tinnitusRoutine = null;
        }

        private void StopScene2Arc()
        {
            if (scene2ArcRoutine != null)
            {
                StopCoroutine(scene2ArcRoutine);
                scene2ArcRoutine = null;
            }
            if (tinnitusRoutine != null)
            {
                StopCoroutine(tinnitusRoutine);
                tinnitusRoutine = null;
            }
            if (tinnitusSource != null && tinnitusSource.isPlaying)
                StartCoroutine(FadeOutAndStop(tinnitusSource, 1.0f));
        }

        private static IEnumerator FadeOutAndStop(AudioSource src, float duration)
        {
            float startVol = src.volume;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (src == null) yield break;
                src.volume = Mathf.Lerp(startVol, 0f, t / duration);
                yield return null;
            }
            if (src != null)
            {
                src.volume = 0f;
                src.Stop();
            }
        }

        private IEnumerator ToiletSitFallbackRoutine()
        {
            yield return new WaitForSeconds(4.5f);
            TriggerToiletSitImpact();
            sitFallbackRoutine = null;
        }

        private IEnumerator PlayHallwayLockdownRoutine()
        {
            yield return PlaySlamStep(0f, 0.90f, 0.82f);
            yield return PlaySlamStep(0.28f, 0.72f, 0.78f);
            yield return PlaySlamStep(0.34f, 0.55f, 0.74f);
        }

        private IEnumerator PlaySlamStep(float delay, float volume, float pitch)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            if (hallwayLockdownSource == null) yield break;
            hallwayLockdownSource.pitch = pitch;
            if (doorSlamClip != null)
                hallwayLockdownSource.PlayOneShot(doorSlamClip, volume);
            if (doorLockClip != null)
                StartCoroutine(PlayDelayedOneShot(hallwayLockdownSource, doorLockClip, 0.22f, pitch + 0.05f, volume * 0.75f));
        }

        private IEnumerator PlayFriendsCueDelayed(AudioClip clip, float delay, float volume)
        {
            if (clip == null || cafeteriaFriendsSource == null) yield break;
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            cafeteriaFriendsSource.PlayOneShot(clip, volume);
        }

        private static IEnumerator PlayDelayedOneShot(AudioSource source, AudioClip clip, float delay, float pitch, float volume)
        {
            if (source == null || clip == null) yield break;
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }

        // ------------------------------------------------------------------ Hulpen

        private void PlaySchoolBell()
        {
            if (schoolBellSource == null) return;
            var clip = schoolBellClip != null ? schoolBellClip : SynthesizeSchoolBell();
            schoolBellSource.PlayOneShot(clip, 0.42f);
        }

        /// <summary>Zachte metalen schoolbel in de verte (~3,2 s) als er geen extern belgeluid is gekoppeld.</summary>
        private static AudioClip SynthesizeSchoolBell()
        {
            const int rate = 44100;
            const float duration = 3.2f;
            const float ringEnd = 2.4f;
            int count = (int)(rate * duration);
            var samples = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / rate;
                float strikeRate = 18f;
                float strikeMod = t < ringEnd ? 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Mathf.PI * strikeRate * t)) : 1f;
                float env = t < 0.03f
                    ? t / 0.03f
                    : t < ringEnd
                        ? 1f
                        : Mathf.Exp(-(t - ringEnd) * 4.5f);

                float bell =
                    0.50f * Mathf.Sin(2f * Mathf.PI * 1046f * t) +
                    0.32f * Mathf.Sin(2f * Mathf.PI * 1568f * t) +
                    0.18f * Mathf.Sin(2f * Mathf.PI * 2349f * t);

                samples[i] = Mathf.Clamp(bell * strikeMod * env * 0.35f, -1f, 1f);
            }
            var clip = AudioClip.Create("SchoolBell_Synth", count, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void TransitionSnapshot(AudioMixerSnapshot snapshot, float seconds)
        {
            if (snapshot != null)
                snapshot.TransitionTo(seconds);
        }

        private void RegisterLoop(AudioSource src, bool keepPlayingWhenZero = false)
        {
            if (src == null) return;
            src.loop = true;
            src.playOnAwake = false;
            src.volume = 0f;
            fadeTargets.Add(new FadeTarget
            {
                source = src,
                targetVolume = 0f,
                fadeRate = 0.25f,
                keepPlayingWhenZero = keepPlayingWhenZero
            });
        }

        private void SetTargetVolume(AudioSource src, float targetVolume, float fadeRate)
        {
            if (src == null) return;
            for (int i = 0; i < fadeTargets.Count; i++)
            {
                if (fadeTargets[i].source == src)
                {
                    fadeTargets[i].targetVolume = Mathf.Clamp01(targetVolume);
                    fadeTargets[i].fadeRate = Mathf.Max(0.01f, fadeRate);
                    return;
                }
            }
        }

        private static BreathingChannel InitBreathingChannel(AudioSource src, AudioClip[] clips, Vector2 defaultPauseRange)
        {
            if (src == null)
                return null;
            src.loop = false;
            src.playOnAwake = false;
            src.volume = 0f;
            src.Stop();
            return new BreathingChannel
            {
                source = src,
                clips = clips,
                minPause = Mathf.Max(0.2f, defaultPauseRange.x),
                maxPause = Mathf.Max(defaultPauseRange.x, defaultPauseRange.y),
            };
        }

        private static void SetBreathing(BreathingChannel channel, float targetVolume, float fadeRate, float minPause, float maxPause)
        {
            if (channel == null || channel.source == null)
                return;
            bool wasOff = channel.targetVolume <= 0.001f;
            channel.targetVolume = Mathf.Clamp01(targetVolume);
            channel.fadeRate = Mathf.Max(0.01f, fadeRate);
            channel.minPause = Mathf.Max(0.2f, minPause);
            channel.maxPause = Mathf.Max(channel.minPause, maxPause);

            if (wasOff && channel.targetVolume > 0.001f && !channel.source.isPlaying)
                channel.pauseRemaining = Random.Range(0.8f, Mathf.Min(2.4f, channel.maxPause));
        }

        private void UpdateBreathingChannel(BreathingChannel ch, float dt)
        {
            if (ch == null || ch.source == null)
                return;

            ch.currentVolume = Mathf.MoveTowards(ch.currentVolume, ch.targetVolume, ch.fadeRate * dt);

            if (ch.source.isPlaying)
            {
                ch.source.volume = ch.currentVolume;
                if (ch.targetVolume <= 0.0001f && ch.currentVolume <= 0.0005f)
                    ch.source.Stop();
                return;
            }

            if (ch.targetVolume <= 0.001f)
                return;

            ch.pauseRemaining -= dt;
            if (ch.pauseRemaining > 0f)
                return;

            var clip = PickBreathingClip(ch);
            if (clip != null)
            {
                ch.source.clip = clip;
                ch.source.loop = false;
                ch.source.pitch = Random.Range(breathingPitchRange.x, breathingPitchRange.y);
                ch.source.volume = ch.currentVolume;
                ch.source.Play();
            }
            ch.pauseRemaining = Random.Range(ch.minPause, ch.maxPause);
        }

        private static AudioClip PickBreathingClip(BreathingChannel ch)
        {
            if (ch.clips != null && ch.clips.Length > 0)
            {
                int validCount = 0;
                for (int i = 0; i < ch.clips.Length; i++)
                    if (ch.clips[i] != null) validCount++;

                if (validCount > 0)
                {
                    int pick = Random.Range(0, validCount);
                    if (validCount > 1 && pick == ch.lastClipIndex)
                        pick = (pick + 1) % validCount;

                    int seen = 0;
                    for (int i = 0; i < ch.clips.Length; i++)
                    {
                        if (ch.clips[i] == null) continue;
                        if (seen == pick)
                        {
                            ch.lastClipIndex = seen;
                            return ch.clips[i];
                        }
                        seen++;
                    }
                }
            }
            return ch.source.clip;
        }
    }
}
