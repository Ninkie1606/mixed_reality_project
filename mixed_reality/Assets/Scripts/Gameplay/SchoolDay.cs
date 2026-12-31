using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using VRSchool.Notifications;
using VRSchool.Visual;

namespace VRSchool.Gameplay
{
    /// <summary>
    /// De schooldag: eerst de proloog op het plein (scène 0), daarna een rij stappen langs alle lokalen
    /// (gang → kantoor → klas A → computerlokaal → bibliotheek → eetzaal → toilet → klas B → leraarskamer → gang).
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
    /// Doelen: een stap (en de proloog) kan een doel hebben: iets oppakken, gebruiken, openen of bekijken. Het doel
    /// begint met een gedachte van Noah; ObjectiveGuide toont een control hint, laat het voorwerp oplichten en
    /// GoalGuide legt de stippenlijn ernaartoe. Pas als het doel gehaald is, gaat de flow verder.
    /// </summary>
    public class SchoolDay : MonoBehaviour
    {
        public enum ObjectiveKind
        {
            Use,        // de interactable vastpakken/indrukken (knop, kraan, scherm, deur)
            Grab,       // een voorwerp oppakken
            Open,       // tot het deksel of de deur open staat (bv. een laptop openklappen met de trekker)
            Look,       // een paar seconden naar het voorwerp kijken (de tutorialmuur)
            TakeProduct // het product dat de automaat net uitgaf, oppakken
        }

        public enum ObjectiveTiming
        {
            AfterArrival,      // in de ruimte, voor het gesprek
            BeforeArrival,     // onderweg, voor de speler de ruimte binnengaat (bv. de automaat in de gang)
            AfterConversation  // na het gesprek, voor de volgende wegwijs
        }

        [Serializable]
        public class ObjectiveStage
        {
            public GameObject target;
            public ObjectiveKind kind;
            [Tooltip("Control hint, bv. \"Squeeze <b>GRIP</b> to pick up the pen\".")]
            [TextArea] public string hint;
        }

        [Serializable]
        public class Objective
        {
            public ObjectiveTiming timing;
            [Tooltip("Wat Noah denkt of wil doen: zegt de speler wat het doel is.")]
            public NotificationData[] prompt;
            public ObjectiveStage[] stages;
            [Tooltip("Na het doel, voor het gesprek (bv. een gedachte bij de lege locker).")]
            public NotificationData[] onDone;
            public bool IsSet => stages != null && stages.Length > 0;
        }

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
            [Tooltip("Iets wat de speler hier moet doen (leeg = geen doel).")]
            public Objective objective;
            [Tooltip("Meteen bij aankomst, voor het gesprek (bijv. de gang vergrendelen).")]
            public UnityEvent onArrived;
            public UnityEvent onCompleted;
        }

        /// <summary>Rustmomenten rond de gesprekken (het tempo binnen een gesprek staat op de NotificationManager).</summary>
        [Serializable]
        public class DayTiming
        {
            [Tooltip("Na de wake-up intro, voor de proloog.")]
            [Min(0f)] public float afterIntro = 1.5f;
            [Tooltip("Na de proloog, voor de wegwijs naar binnen.")]
            [Min(0f)] public float beforePrologueGoal = 2f;
            [Tooltip("Na binnenkomen, voor het gesprek begint: even rondkijken.")]
            [Min(0f)] public float afterArrival = 1.5f;
            [Tooltip("Na een gesprek, voor de volgende wegwijs: tijd om de omgeving te bekijken.")]
            [Min(0f)] public float beforeNextGoal = 3f;
            [Tooltip("Zolang de speler er niet is, komt de wegwijs na zoveel seconden terug als gedachte (een agenda-wegwijs zonder tijdstip). 0 = niet.")]
            [Min(0f)] public float thoughtReminder = 30f;
        }

        [Header("Proloog (scène 0)")]
        [SerializeField] NotificationData[] prologue;
        [Tooltip("Wegwijs na de proloog; vervalt als de speler al binnen is.")]
        [SerializeField] NotificationData[] prologueGoal;
        [Tooltip("Doel op het plein voor de wegwijs naar binnen (de tutorialmuur bekijken).")]
        [SerializeField] Objective prologueObjective;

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

        /// <summary>Er loopt een doel: <see cref="ObjectiveTarget"/> is het voorwerp, <see cref="ObjectiveHint"/> de control hint.</summary>
        public bool ObjectiveActive => ObjectiveTarget != null;
        public Transform ObjectiveTarget { get; private set; }
        public ObjectiveKind ObjectiveStageKind { get; private set; }
        public string ObjectiveHint { get; private set; }
        /// <summary>De stap van het lopende doel (-1 = de proloog).</summary>
        public int ObjectiveStep { get; private set; } = -1;
        public event Action<int> ObjectiveCompleted;
        public int StepCount => steps != null ? steps.Length : 0;
        /// <summary>De naam van een stap (bv. "Klas"): systemen zoals de audio reageren op de naam, niet op het nummer.</summary>
        public string GetStepName(int stepIndex) =>
            steps != null && stepIndex >= 0 && stepIndex < steps.Length ? steps[stepIndex].name : null;
        /// <summary>Er staat een wegwijs open: de speler moet nog naar <see cref="GoalStep"/> (-1 = naar binnen, de voordeur).</summary>
        public bool GoalActive { get; private set; }
        /// <summary>De stap waar de open wegwijs naartoe leidt; -1 = de proloog (naar binnen gaan).</summary>
        public int GoalStep { get; private set; } = -1;
        /// <summary>Het gebied van een stap (null als die stap geen gebied heeft).</summary>
        public BoxCollider GetStepArea(int stepIndex) =>
            steps != null && stepIndex >= 0 && stepIndex < steps.Length ? steps[stepIndex].area : null;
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
            // Eerst de tutorialmuur (meteen na de intro, tegelijk met de eerste gedachten): wie nog nooit VR speelde,
            // leert daar lopen, grijpen en de gsm. Zonder dat doel verschijnt meteen de wegwijzer naar de voordeur.
            var tutorialDone = true;
            if (!begun && prologueObjective != null && prologueObjective.IsSet)
            {
                tutorialDone = false;
                StartCoroutine(Then(RunObjective(prologueObjective, -1, () => begun), () => tutorialDone = true));
            }
            else if (!begun && prologueGoal != null && prologueGoal.Length > 0)
            {
                GoalStep = -1;
                GoalActive = true;
            }
            yield return Pause(timing.afterIntro);

            onPrologueStarted?.Invoke();
            PrologueStarted?.Invoke();
            Send(prologue);
            yield return WaitForConversation();
            while (!tutorialDone && !begun)
                yield return null;
            yield return WaitForConversation();
            if (!begun)
            {
                yield return Pause(timing.beforePrologueGoal);
                if (!begun)
                {
                    Send(prologueGoal);
                    GoalStep = -1;
                    GoalActive = prologueGoal != null && prologueGoal.Length > 0;
                }
            }
            var waitedOutside = 0f;
            while (!begun)
            {
                // ook buiten: wie na de wegwijs blijft rondhangen, krijgt hem terug als gedachte
                waitedOutside += Time.deltaTime;
                if (timing.thoughtReminder > 0f && waitedOutside >= timing.thoughtReminder && !Busy)
                {
                    waitedOutside = 0f;
                    RemindGoal(prologueGoal);
                }
                yield return null;
            }
            GoalActive = false;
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
                var objective = step.objective != null && step.objective.IsSet ? step.objective : null;
                if (objective != null && objective.timing == ObjectiveTiming.BeforeArrival)
                {
                    yield return WaitForConversation();
                    yield return RunObjective(objective, index, null);
                }
                if (step.area != null)
                {
                    GoalStep = index;
                    GoalActive = step.onStart != null && step.onStart.Length > 0;
                    yield return WaitForArrival(index);   // meteen klaar als de speler er al staat
                    GoalActive = false;
                }
                step.onArrived?.Invoke();
                StepArrived?.Invoke(index);
                yield return Pause(timing.afterArrival);
                if (objective != null && objective.timing == ObjectiveTiming.AfterArrival)
                    yield return RunObjective(objective, index, null);
                Send(step.onArrive);
                yield return WaitForConversation();
                if (objective != null && objective.timing == ObjectiveTiming.AfterConversation)
                    yield return RunObjective(objective, index, null);
                step.onCompleted?.Invoke();
                StepCompleted?.Invoke(index);
            }

            onDayCompleted?.Invoke();
            DayCompleted?.Invoke();
        }

        // ------------------------------------------------------------------ doelen

        IEnumerator RunObjective(Objective objective, int stepIndex, Func<bool> cancel)
        {
            ObjectiveStep = stepIndex;
            Send(objective.prompt);
            foreach (var stage in objective.stages)
            {
                if (stage == null || stage.target == null)
                    continue;
                var done = false;
                var current = stage.target.transform;
                Action finish = () => done = true;
                var unhook = Hook(stage, finish);
                ObjectiveStageKind = stage.kind;
                ObjectiveHint = stage.hint;
                ObjectiveTarget = current;
                var looked = 0f;
                while (!done)
                {
                    if (cancel != null && cancel())
                        break;
                    switch (stage.kind)
                    {
                        case ObjectiveKind.Open:
                            done = IsOpen(stage.target);
                            break;
                        case ObjectiveKind.Look:
                            looked = LookingAt(current) ? looked + Time.deltaTime : Mathf.Max(0f, looked - Time.deltaTime);
                            done = looked >= LookSeconds;
                            break;
                        case ObjectiveKind.TakeProduct:
                            // eerst het product uit de automaat (VendingDispenser), daarna oppakken
                            var dispenser = stage.target.GetComponentInParent<VRSchool.Interaction.VendingDispenser>();
                            var product = dispenser != null ? dispenser.LastSpawned : null;
                            if (product != null && ObjectiveTarget != product.transform)
                            {
                                unhook?.Invoke();
                                ObjectiveTarget = product.transform;
                                var grab = product.GetComponent<XRGrabInteractable>();
                                if (grab != null)
                                {
                                    UnityEngine.Events.UnityAction<SelectEnterEventArgs> onGrab = _ => done = true;
                                    grab.selectEntered.AddListener(onGrab);
                                    unhook = () => { if (grab != null) grab.selectEntered.RemoveListener(onGrab); };
                                }
                            }
                            break;
                    }
                    yield return null;
                }
                unhook?.Invoke();
                ObjectiveTarget = null;
                ObjectiveHint = null;
                if (cancel != null && cancel())
                    break;
            }
            ObjectiveTarget = null;
            ObjectiveHint = null;
            ObjectiveCompleted?.Invoke(stepIndex);
            Send(objective.onDone);
            yield return WaitForConversation();
        }

        static IEnumerator Then(IEnumerator routine, Action after)
        {
            yield return routine;
            after();
        }

        const float LookSeconds = 2.5f;
        const float LookAngle = 22f;
        const float LookDistance = 4.5f;   // dichtbij genoeg om de tekst op de muur te lezen

        /// <summary>Luistert naar de interactable van het doel; geeft een functie terug die het luisteren stopt.</summary>
        static Action Hook(ObjectiveStage stage, Action finish)
        {
            if (stage.kind != ObjectiveKind.Use && stage.kind != ObjectiveKind.Grab)
                return null;
            var interactable = stage.target.GetComponentInChildren<XRBaseInteractable>();
            if (interactable == null)
                interactable = stage.target.GetComponentInParent<XRBaseInteractable>();
            if (interactable == null)
                return null;
            UnityEngine.Events.UnityAction<SelectEnterEventArgs> onSelect = _ => finish();
            interactable.selectEntered.AddListener(onSelect);
            // knoppen (kraan, automaat): ook een druk met ButtonFx telt
            var button = stage.target.GetComponentInParent<VRSchool.Interaction.ButtonFx>();
            UnityEngine.Events.UnityAction onPressed = () => finish();
            if (button != null)
                button.Pressed.AddListener(onPressed);
            return () =>
            {
                if (interactable != null)
                    interactable.selectEntered.RemoveListener(onSelect);
                if (button != null)
                    button.Pressed.RemoveListener(onPressed);
            };
        }

        static bool IsOpen(GameObject target)
        {
            var lid = target.GetComponentInChildren<VRSchool.Interaction.HingeLid>();
            if (lid != null)
                return lid.IsOpen;
            var door = target.GetComponentInChildren<VRSchool.Interaction.SwingDoor>();
            if (door == null)
                door = target.GetComponentInParent<VRSchool.Interaction.SwingDoor>();
            return door != null && door.IsOpen;
        }

        bool LookingAt(Transform target)
        {
            if (cam == null || !cam.isActiveAndEnabled)
                cam = Camera.main;
            if (cam == null)
                return false;
            var renderer = target.GetComponentInChildren<Renderer>();
            var center = renderer != null ? renderer.bounds.center : target.position;
            var to = center - cam.transform.position;
            return to.magnitude <= LookDistance && Vector3.Angle(cam.transform.forward, to) <= LookAngle;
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
                    RemindGoal(steps[stepIndex].onStart);
                }
                yield return null;
            }
        }

        // Herinnering zolang de speler er niet is: een gedachte komt gewoon terug; een agenda-wegwijs komt terug als
        // gedachte zonder tijdstip (geen extra bubbel in de chat, maar wel zichtbaar wie de gsm niet open heeft).
        static void RemindGoal(NotificationData[] goal)
        {
            if (goal == null)
                return;
            foreach (var message in goal)
            {
                if (message == null)
                    continue;
                NotificationManager.Show(message.kind == MessageKind.Thought ? message : AsThought(message));
            }
        }

        static readonly System.Collections.Generic.Dictionary<NotificationData, NotificationData> reminders = new();
        static readonly Color ReminderColor = new(0.6f, 0.75f, 0.95f);   // zelfde kleur als de gedachten

        static NotificationData AsThought(NotificationData goal)
        {
            if (reminders.TryGetValue(goal, out var cached) && cached != null)
                return cached;
            var text = goal.message ?? "";
            var dot = text.IndexOf('·');                  // "08:30 · Class in Room A..." -> "Class in Room A..."
            if (dot >= 0 && dot < 8)
                text = text.Substring(dot + 1).Trim();
            var thought = ScriptableObject.CreateInstance<NotificationData>();
            thought.name = goal.name + "_Herinnering";
            thought.kind = MessageKind.Thought;
            thought.sender = "Thought";
            thought.senderColor = ReminderColor;
            thought.message = text;
            thought.displayDuration = Mathf.Clamp(2.5f + text.Length * 0.05f, 3.5f, 6.5f);
            thought.triggerHaptics = false;
            return reminders[goal] = thought;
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
