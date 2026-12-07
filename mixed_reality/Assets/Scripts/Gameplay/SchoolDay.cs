using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using VRSchool.Notifications;
using VRSchool.Visual;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// De schooldag: eerst de proloog op het plein (scène 0), daarna een rij stappen
    /// (gang → klas → eetzaal → toilet → gang).
    /// De proloog start vanzelf na de wake-up intro. De eerste stap mag pas na Begin() (in Main: de voordeur
    /// slaat achter de speler dicht); wie vroeg binnengaat, krijgt eerst de rest van de proloog.
    /// Elke stap: de wegwijs (onStart) → wachten tot de speler de ruimte binnenkomt → het gesprek (onArrive)
    /// → pas als dat klaar is en na een rustige pauze volgt de volgende wegwijs.
    /// Binnenkomen is de enige trigger: weggaan doet niets en een begonnen gesprek loopt gewoon af.
    /// Alleen het gebied van de huidige stap telt, dus een ruimte te vroeg binnengaan slaat niets over;
    /// staat de speler er al wanneer de stap aan de beurt is, dan start het gesprek daar meteen na de wegwijs.
    /// Een stap zonder gebied start zonder te wachten.
    /// Een gebied kan uit meerdere BoxColliders op hetzelfde object bestaan: de speler is in het gebied
    /// zodra de camera in één ervan staat.
    /// </summary>
    public class SchoolDay : MonoBehaviour
    {
        [Serializable]
        public class Step
        {
            public string name;
            [Tooltip("Bij de start van de stap: zegt waar de speler naartoe moet.")]
            public NotificationData[] onStart;
            [Tooltip("Waar de stap gebeurt (BoxCollider; extra boxen op hetzelfde object horen er ook bij). Worden als trigger gezet. Leeg = niet wachten.")]
            public BoxCollider area;
            [Tooltip("Het gesprek zodra de speler in het gebied aankomt, in verhaalvolgorde.")]
            public NotificationData[] onArrive;
            [Tooltip("Meteen bij aankomst, voor het gesprek (bijv. de gang vergrendelen).")]
            public UnityEvent onArrived;
            public UnityEvent onCompleted;
        }

        /// <summary>Rustmomenten rond de gesprekken (het tempo binnen een gesprek staat op de NotificationManager).</summary>
        [Serializable]
        public class DayTiming
        {
            [Tooltip("Na de wake-up intro, voor de proloog.")]
            [Min(0f)] public float afterIntro = 3f;
            [Tooltip("Na de proloog, voor de wegwijs naar binnen.")]
            [Min(0f)] public float beforePrologueGoal = 4f;
            [Tooltip("Na binnenkomen, voor het gesprek begint: even rondkijken.")]
            [Min(0f)] public float afterArrival = 4f;
            [Tooltip("Na een gesprek, voor de volgende wegwijs: tijd om de omgeving te bekijken.")]
            [Min(0f)] public float beforeNextGoal = 10f;
            [Tooltip("Een wegwijs die als gedachte verschijnt, wordt herhaald zolang de speler er niet is. 0 = niet.")]
            [Min(0f)] public float thoughtReminder = 45f;
        }

        [Header("Proloog (scène 0)")]
        [SerializeField] NotificationData[] prologue;
        [Tooltip("Wegwijs na de proloog; vervalt als de speler al binnen is.")]
        [SerializeField] NotificationData[] prologueGoal;

        [Header("Stappen")]
        [SerializeField] Step[] steps;
        [Tooltip("Start de eerste stap zonder op Begin() te wachten.")]
        [SerializeField] bool beginOnStart;

        [Header("Tempo")]
        [SerializeField] DayTiming timing = new DayTiming();

        public UnityEvent onPrologueStarted;
        public UnityEvent onDayCompleted;

        public event Action PrologueStarted;
        public event Action<int> StepStarted;
        public event Action<int> StepArrived;
        public event Action<int> StepCompleted;
        public event Action DayCompleted;

        int index = -1;
        bool begun;
        Camera cam;
        BoxCollider[][] areaBoxes;   // per stap alle boxen op het gebiedsobject (parallel aan steps)

        public int CurrentIndex => index;
        public Step Current => index >= 0 && index < steps.Length ? steps[index] : null;
        public bool IsRunning => Current != null;
        public bool IsFinished => index >= steps.Length;
        public DayTiming Timing => timing;
        public UnityEvent GetStepCompletedEvent(int stepIndex) =>
            steps != null && stepIndex >= 0 && stepIndex < steps.Length ? steps[stepIndex].onCompleted : null;
        public UnityEvent GetStepArrivedEvent(int stepIndex) =>
            steps != null && stepIndex >= 0 && stepIndex < steps.Length ? steps[stepIndex].onArrived : null;

        void Awake()
        {
            areaBoxes = new BoxCollider[steps.Length][];
            for (var i = 0; i < steps.Length; i++)
            {
                if (steps[i].area == null)
                    continue;
                areaBoxes[i] = steps[i].area.GetComponents<BoxCollider>();
                foreach (var box in areaBoxes[i])
                    box.isTrigger = true;
            }
        }

        void Start() => StartCoroutine(Run());

        /// <summary>De speler is binnen: de dag mag na de proloog beginnen.</summary>
        public void Begin() => begun = true;

        IEnumerator Run()
        {
            if (beginOnStart)
                begun = true;

            // De proloog begint pas als de wake-up intro (zwart beeld) weg is.
            yield return null;
            while (FindAnyObjectByType<WakeUpIntro>() != null)
                yield return null;
            yield return Pause(timing.afterIntro);

            onPrologueStarted?.Invoke();
            PrologueStarted?.Invoke();
            Send(prologue);
            yield return WaitForConversation();
            if (!begun)
            {
                yield return Pause(timing.beforePrologueGoal);
                if (!begun)
                    Send(prologueGoal);
            }
            while (!begun)
                yield return null;
            yield return WaitForConversation();

            for (index = 0; index < steps.Length; index++)
            {
                var step = steps[index];
                StepStarted?.Invoke(index);
                if (step.onStart != null && step.onStart.Length > 0)
                {
                    yield return Pause(timing.beforeNextGoal);
                    Send(step.onStart);
                }
                if (step.area != null)
                    yield return WaitForArrival(index);   // meteen klaar als de speler er al staat
                step.onArrived?.Invoke();
                StepArrived?.Invoke(index);
                yield return Pause(timing.afterArrival);
                Send(step.onArrive);
                yield return WaitForConversation();
                step.onCompleted?.Invoke();
                StepCompleted?.Invoke(index);
            }

            onDayCompleted?.Invoke();
            DayCompleted?.Invoke();
        }

        IEnumerator WaitForArrival(int stepIndex)
        {
            var waited = 0f;
            while (!PlayerInArea(stepIndex))
            {
                waited += Time.deltaTime;
                if (timing.thoughtReminder > 0f && waited >= timing.thoughtReminder && !Busy)
                {
                    waited = 0f;
                    RemindThoughtGoal(steps[stepIndex]);
                }
                yield return null;
            }
        }

        // Een wegwijs op de gsm blijft daar staan; een gedachte is weg en wordt daarom herhaald.
        static void RemindThoughtGoal(Step step)
        {
            if (step.onStart == null)
                return;
            foreach (var message in step.onStart)
                if (message != null && message.kind == MessageKind.Thought)
                    NotificationManager.Show(message);
        }

        bool PlayerInArea(int stepIndex)
        {
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            return cam != null && InArea(stepIndex, cam.transform.position);
        }

        bool InArea(int stepIndex, Vector3 position)
        {
            var boxes = areaBoxes != null && stepIndex < areaBoxes.Length ? areaBoxes[stepIndex] : null;
            if (boxes == null)
                return steps[stepIndex].area.bounds.Contains(position);
            foreach (var box in boxes)
                if (box.bounds.Contains(position))
                    return true;
            return false;
        }

        static bool Busy => NotificationManager.Instance != null && NotificationManager.Instance.IsBusy;

        static IEnumerator WaitForConversation()
        {
            while (Busy)
                yield return null;
        }

        static IEnumerator Pause(float seconds)
        {
            if (seconds > 0f)
                yield return new WaitForSeconds(seconds);
        }

        static void Send(NotificationData[] messages)
        {
            if (messages == null)
                return;
            foreach (var message in messages)
                if (message != null)
                    NotificationManager.Show(message);
        }
    }
}
