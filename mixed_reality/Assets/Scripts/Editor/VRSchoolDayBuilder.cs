using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using VRSchool.Gameplay;
using VRSchool.Notifications;

namespace VRSchool.Editor
{
    /// <summary>
    /// Zet de schooldag in Main: SchoolDay met de proloog (scène 0) en 10 stappen langs alle lokalen van de school
    /// (gang → kantoor → klas A → computerlokaal → bibliotheek → eetzaal → toilet → klas B → leraarskamer → gang)
    /// en alle teksten als NotificationData.
    /// Bron van waarheid voor teksten en volgorde: docs/verhaal/verhaal_en_berichten.md (nummers in de commentaren).
    /// De meldingen zelf (NotificationManager, banner, ondertitel en 3D-gsm) komen uit VRSchoolGsmSetup.
    /// Berichten in Assets/_Project/Data/SchoolDay worden alleen aangemaakt als ze nog niet bestaan:
    /// tekst die het team in de Inspector aanpast, blijft bij een rebuild staan.
    /// Een tekst hier wijzigen past een bestaande asset dus niet aan, behalve de wegwijzers in <see cref="Retexts"/>.
    /// Menu "VR School/Schooldag bijwerken in de open scene" past een bestaande SchoolDay aan zonder Main opnieuw te bouwen.
    /// </summary>
    public static class VRSchoolDayBuilder
    {
        const string Folder = "Assets/_Project/Data/SchoolDay";
        const string VoDir = "Assets/Audio/edit/vo";
        const string FinalStep = "Gang_Einde";   // bij aankomst in deze stap gaat de gang op slot (HallwayEndSequence)

        static readonly Color Mom = new(1f, 0.55f, 0.7f);
        static readonly Color Friend = new(0.4f, 0.9f, 0.5f);
        static readonly Color Classmate = new(1f, 0.8f, 0.35f);
        static readonly Color ClassGroup = new(1f, 0.6f, 0.4f);
        static readonly Color Calendar = new(0.7f, 0.7f, 0.75f);
        static readonly Color School = new(0.55f, 0.82f, 0.85f);
        static readonly Color Teacher = new(0.78f, 0.68f, 1f);
        static readonly Color Thinking = new(0.6f, 0.75f, 0.95f);
        // De speler: naam en naamkleur op de eigen bubbels (warm lichtgeel, goed leesbaar op het blauw).
        const string PlayerName = "Noah";
        static readonly Color Noah = new(1f, 0.93f, 0.6f);

        /// <summary>Wegwijzers waarvan de tekst veranderde toen alle lokalen in de route kwamen (bestaande assets).</summary>
        static readonly (string file, string text)[] Retexts =
        {
            ("1_Agenda_Les", "08:30 · Class in Room A, next to the office"),
            ("1b_Agenda_Kantoor", "08:27 · Report yesterday's absence at the office first: turn left, the last door on the left"),
            ("1b_Gedachte_Afwezig", "Absent again yesterday. I told them I was sick."),
            ("2c_Gedachte_Zin", "The words just slide past me."),   // het boek zelf zegt al "I've read this line four times"
            ("3_Agenda_Middag", "12:05 · Lunch break. Get a drink at the vending machine, next to the cafeteria"),
            ("5_Agenda_Einde", "15:40 · School's out. Walk to the end of the hallway, on the right"),
        };

        public static void Add(Transform systems, StringBuilder log)
        {
            EnsureFolder();

            var go = new GameObject("SchoolDay");
            go.transform.SetParent(systems, false);
            var areas = new GameObject("Areas").transform;
            areas.SetParent(go.transform, false);
            var day = go.AddComponent<SchoolDay>();

            ConfigureDay(day, areas);

            // De eerste stap mag zodra de voordeur achter de speler dichtslaat.
            var transition = systems.GetComponentInChildren<Phase2Transition>();
            if (transition != null)
                UnityEventTools.AddPersistentListener(transition.onTriggered, day.Begin);
            log.AppendLine($"Schooldag: proloog + {day.StepCount} stappen, berichten in {Folder}, eerste stap {(transition != null ? "gekoppeld aan de Fase 2-overgang" : "NIET gekoppeld")}");
        }

        /// <summary>Werkt de schooldag in de open scene bij (stappen, gebieden, teksten), zonder Main opnieuw te bouwen.</summary>
        [MenuItem("VR School/Schooldag bijwerken in de open scene")]
        public static void UpdateOpenScene()
        {
            var day = Object.FindAnyObjectByType<SchoolDay>();
            if (day == null)
            {
                Debug.LogError("Geen SchoolDay in de open scene");
                return;
            }
            EnsureFolder();
            var areas = day.transform.Find("Areas");
            if (areas == null)
            {
                areas = new GameObject("Areas").transform;
                areas.SetParent(day.transform, false);
            }
            ConfigureDay(day, areas);
            var locked = ConnectHallwayLockdown(day, Object.FindAnyObjectByType<HallwayEndSequence>());
            EditorUtility.SetDirty(day);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(day.gameObject.scene);
            Debug.Log($"Schooldag bijgewerkt: {day.StepCount} stappen, vergrendeling van de gang {(locked ? "gekoppeld" : "NIET gekoppeld")}");
        }

        /// <summary>Proloog, stappen en gebieden. Gebieden met dezelfde naam onder 'areas' worden hergebruikt.</summary>
        public static void ConfigureDay(SchoolDay day, Transform areas)
        {
            foreach (var (file, text) in Retexts)
            {
                var data = AssetDatabase.LoadAssetAtPath<NotificationData>($"{Folder}/{file}.asset");
                if (data == null || data.message == text)
                    continue;
                data.message = text;
                EditorUtility.SetDirty(data);
            }

            var so = new SerializedObject(day);

            // Scène 0: de schoolpoort, op het plein. 0.1 (stilstaan, schoolbel) is voorlopig een stille pauze.
            SetArray(so.FindProperty("prologue"), new Object[]
            {
                Thought("0_Gedachte_DaarGaanWe", "Here we go again.", 4f),                                    // 0.2
                Thought("0_Gedachte_DoenAlsof", "Another whole day of pretending everything's okay."),         // 0.3
                Thought("0_Gedachte_NietHier", "I don't want to be here."),                                   // 0.4
                Thought("0_Gedachte_Bed", "I wish I could just crawl back into bed."),                        // 0.5
                Msg("0_Klasgroep_Zin", "Class group", ClassGroup, "Who else is sooo excited for today? \U0001F602",
                    pauseBefore: 2f),                                                                         // 0.6 + 0.7
                Deleted("0_Gewist_IkNiet", "Class group", "not me"),                                          // 0.8
                Reply("0_Antwoord_Emoji", "Class group", "\U0001F602"),                                       // 0.9
            });
            SetArray(so.FindProperty("prologueGoal"), new Object[]
            {
                Goal("0_Agenda_Binnen", "08:25 · School starts soon. Go in through the front doors"),                      // 0.10
            });

            var steps = so.FindProperty("steps");
            steps.arraySize = 10;
            var i = 0;

            // Scène 1: de lege schoolgang. Start zodra de voordeur dichtslaat: geen wegwijs en geen gebied.
            SetStep(steps.GetArrayElementAtIndex(i++), "Gang_Ochtend",
                new Object[0],
                null,
                new Object[]
                {
                    Thought("1_Gedachte_Moe", "I'm already tired and the day has only just started.",
                        voPath: $"{VoDir}/s01_vo_01_already_tired.wav"),                                       // 1.1
                    Msg("1_Mama_Ochtend", "Mom", Mom, "Did you get up okay? Don't forget to eat something ❤️"), // 1.2
                    Deleted("1_Gewist_Geslapen", "Mom", "I barely slept"),                                    // 1.3
                    Reply("1_Antwoord_Mama", "Mom", "Yes mom, I'll be fine."),                                // 1.4
                    Msg("1_Lucas_WaarBlijfJe", "Lucas", Friend, "Bro, where are you? We're already at school."), // 1.5
                });

            // Scène 1b: het kantoor. Noah was gisteren weer thuis; hij geeft mama's briefje af. De school biedt hulp aan.
            SetStep(steps.GetArrayElementAtIndex(i++), "Kantoor",
                new Object[] { Goal("1b_Agenda_Kantoor", "08:27 · Report yesterday's absence at the office first: turn left, the last door on the left") }, // 1b.1
                // heel het kantoor (x -16..-10,3; z 16..26)
                Area(areas, "Area_Kantoor", new Vector3(-13.15f, 0f, 21f), new Vector2(5.5f, 9.6f)),
                new Object[]
                {
                    Thought("1b_Gedachte_Afwezig", "Absent again yesterday. I told them I was sick."),       // 1b.2
                    Thought("1b_Gedachte_NietZiek", "I wasn't really sick. I just couldn't get out of bed."), // 1b.3
                    Msg("1b_School_Hulp", "Student support", School,
                        "Feeling stuck lately? You can always drop by the office or send us a message. Our door is open."), // 1b.4
                    Deleted("1b_Gewist_Langskomen", "Student support", "Can I come by sometime?"),            // 1b.5
                    Thought("1b_Gedachte_NietVandaag", "Not today."),                                         // 1b.6
                });

            // Scène 2: het klaslokaal
            SetStep(steps.GetArrayElementAtIndex(i++), "Klas",
                new Object[] { Goal("1_Agenda_Les", "08:30 · Class in Room A, next to the office") },                              // 1.6
                // heel lokaal A
                Area(areas, "Area_Klas", new Vector3(-6.1f, 0f, 20.9f), new Vector2(7.4f, 9.4f)),
                new Object[]
                {
                    Msg("2_Klasgenoot_Opdracht", "Classmate", Classmate, "Did you get the assignment?"),      // 2.1
                    Reply("2_Antwoord_Ongeveer", "Classmate", "Yeah, more or less."),                         // 2.2
                    Msg("2_Klasgenoot_Blad", "Classmate", Classmate, "You sure? Your page is still completely blank \U0001F605"), // 2.3
                    Reply("2_Antwoord_KomtGoed", "Classmate", "It'll be fine."),                              // 2.4
                    Thought("2_Gedachte_Uitleg", "I heard the explanation, but I can't remember what was said.",
                        voPath: $"{VoDir}/s02_vo_01_cant_focus.wav"),                                         // 2.5
                });

            // Scène 2b: het computerlokaal. De groep verdeelde het werk zonder hem.
            SetStep(steps.GetArrayElementAtIndex(i++), "Computerlokaal",
                new Object[] { Goal("2b_Agenda_Informatica", "10:15 · IT class in the computer lab: turn right in the hallway, the last door on the left") }, // 2b.1
                // heel het computerlokaal (x 8,2..16; z 30,2..42,2)
                Area(areas, "Area_Computerlokaal", new Vector3(12.1f, 0f, 36.2f), new Vector2(7.8f, 12f)),
                new Object[]
                {
                    Msg("2b_Groep_Taken", "Group project", ClassGroup,
                        "We split up the tasks this morning. Noah, can you do the last slide?"),              // 2b.2
                    Reply("2b_Antwoord_Prima", "Group project", "Sure, no problem."),                         // 2b.3
                    Msg("2b_Groep_Vrijdag", "Group project", ClassGroup, "Great, thanks! Deadline is Friday."), // 2b.4
                    Thought("2b_Gedachte_NietGewacht", "They didn't even wait for me."),                      // 2b.5
                    Thought("2b_Gedachte_Makkelijker", "Maybe it's easier for everyone without me."),         // 2b.6
                });

            // Scène 2c: de bibliotheek. Studie-uur; zijn hoofd zit te vol om te lezen. Hier liggen ook de gedachtenboeken.
            SetStep(steps.GetArrayElementAtIndex(i++), "Bibliotheek",
                new Object[] { Goal("2c_Agenda_Studie", "11:20 · Free period. Study in the library, next to the computer lab") }, // 2c.1
                // heel de bibliotheek (x 0..8; z 30,2..42,2)
                Area(areas, "Area_Bibliotheek", new Vector3(4f, 0f, 36.2f), new Vector2(7.8f, 12f)),
                new Object[]
                {
                    Thought("2c_Gedachte_Zin", "The words just slide past me."),                // 2c.2
                    Thought("2c_Gedachte_Gefocust", "Everyone here seems so focused. Why can't I be?"),       // 2c.3
                    Thought("2c_Gedachte_Hoofd", "My head is too full of things I can't even name."),         // 2c.4
                });

            // Scène 3: middagpauze in de refter
            SetStep(steps.GetArrayElementAtIndex(i++), "Eetzaal",
                new Object[] { Goal("3_Agenda_Middag", "12:05 · Lunch break. Get a drink at the vending machine, next to the cafeteria") },                    // 3.1
                // de hele eetzaal
                Area(areas, "Area_Eetzaal", new Vector3(-10.9f, 0f, 36.3f), new Vector2(9.6f, 11.4f)),
                new Object[]
                {
                    Msg("3_Lucas_KomZitten", "Lucas", Friend, "Come sit with us?"),                           // 3.2
                    Msg("3_Lucas_Anders", "Lucas", Friend, "You've been kind of different lately. Is something up?"), // 3.3
                    Reply("3_Antwoord_Moe", "Lucas", "Nah, just tired.",
                        voPath: $"{VoDir}/s03_vo_01_no_energy.wav"),                                          // 3.4
                    Msg("3_Lucas_WeetOnsTeVinden", "Lucas", Friend, "Okay... you know where to find us."),    // 3.5
                    Reply("3_Antwoord_AndereKeer", "Lucas", "Yeah, thanks. Another time."),                   // 3.6
                    Thought("3_Gedachte_Alleen", "Even when I'm surrounded by people, I feel alone.",
                        voPath: $"{VoDir}/s03_vo_02_alone_in_crowd.wav"),                                     // 3.7
                });

            // Scène 4: de toiletten
            SetStep(steps.GetArrayElementAtIndex(i++), "Toilet",
                new Object[] { Thought("4_Gedachte_Weg", "I need to get away for a bit. The restrooms, next to the cafeteria.") }, // 4.1
                // het hele toiletlokaal
                Area(areas, "Area_Toiletten", new Vector3(-3.0f, 0f, 36.3f), new Vector2(5.2f, 11.4f)),
                new Object[]
                {
                    Msg("4_Mama_HoeGaatHet", "Mom", Mom, "How's school going, sweetie?"),                     // 4.2
                    Reply("4_Antwoord_LangeDag", "Mom", "It's okay. Just a long day."),                       // 4.3
                    Msg("4_Mama_Stil", "Mom", Mom, "You've been so quiet lately. Is something bothering you?"), // 4.4
                    Deleted("4_Gewist_NietWeten", "Mom", "I don't know what's wrong with me. I'm just tired of everything.",
                        voPath: $"{VoDir}/s04_vo_01_whats_wrong.wav"),                                        // 4.5
                    Thought("4_Gedachte_Aanstellen", "Maybe I'm just being dramatic.",
                        voPath: $"{VoDir}/s04_vo_02_making_it_up.wav"),                                       // 4.6
                });

            // Scène 4b: lokaal B. Een toets; zijn hoofd is leeg terwijl de anderen al schrijven.
            SetStep(steps.GetArrayElementAtIndex(i++), "Klas_B",
                new Object[] { Goal("4b_Agenda_Toets", "13:15 · Math test in Room B, across from the library") },                  // 4b.1
                // heel lokaal B (gespiegeld aan lokaal A: x 2,4..9,8)
                Area(areas, "Area_Klas_B", new Vector3(6.1f, 0f, 20.9f), new Vector2(7.4f, 9.4f)),
                new Object[]
                {
                    Msg("4b_Klasgenoot_Succes", "Classmate", Classmate, "Good luck on the test! Did you study?"), // 4b.2
                    Reply("4b_Antwoord_Beetje", "Classmate", "A bit."),                                       // 4b.3
                    Deleted("4b_Gewist_Staren", "Classmate", "I tried. I just stared at the pages for hours."), // 4b.4
                    Thought("4b_Gedachte_Leeg", "My mind just goes blank."),                                  // 4b.5
                    Thought("4b_Gedachte_Schrijven", "Everyone else is already writing."),                    // 4b.6
                });

            // Scène 4c: de leraarskamer. De leerkracht wilde hem spreken, maar is er niet; daarna zijn bericht.
            SetStep(steps.GetArrayElementAtIndex(i++), "Leraarskamer",
                new Object[] { Goal("4c_Agenda_Leerkracht", "15:05 · Your teacher wants to see you in the staff room, next to Room B") }, // 4c.1
                // heel de leraarskamer (x 10,3..16; z 16..26)
                Area(areas, "Area_Leraarskamer", new Vector3(13.15f, 0f, 21f), new Vector2(5.5f, 9.6f)),
                new Object[]
                {
                    Msg("4c_Leerkracht_Punten", "Teacher", Teacher,
                        "Sorry Noah, I had to leave early. Your grades have dropped a lot lately. Is everything okay?"), // 4c.3
                    Reply("4c_Antwoord_Beter", "Teacher", "Yes, everything's fine. I'll try harder."),    // 4c.4
                    Deleted("4c_Gewist_Proberen", "Teacher", "I am trying. It's just never enough."),     // 4c.5
                    Msg("4c_Leerkracht_Deur", "Teacher", Teacher, "If you ever want to talk, my door is open. Really."), // 4c.6
                    Thought("4c_Gedachte_Vragen", "Why does everyone keep asking? And why can't I just answer?"), // 4c.7
                });

            // Scène 5: de gang zonder uitgang; de speler loopt de eindeloze gang in. Bij 5.7 drukt de speler zelf op Send
            SetStep(steps.GetArrayElementAtIndex(i++), FinalStep,
                new Object[] { Goal("5_Agenda_Einde", "15:40 · School's out. Walk to the end of the hallway, on the right") },    // 5.1
                // ingang van de eindeloze gang (x 16..32)
                Area(areas, "Area_Gang", new Vector3(24.0f, 0f, 28.1f), new Vector2(16.0f, 4.2f)),
                new Object[]
                {
                    Msg("5_Lucas_Voetbal", "Lucas", Friend, "Are you coming to play football later?"),        // 5.2
                    Reply("5_Antwoord_GeenZin", "Lucas", "Nah, sorry man, I'm not really up for it right now.",
                        voPath: $"{VoDir}/s05_vo_01_used_to_look_forward.wav"),                               // 5.3
                    Msg("5_Lucas_Missen", "Lucas", Friend, "You always say no these days. We miss you, man."), // 5.4
                    Deleted("5_Gewist_MetRust", "Lucas", "Just leave me alone"),                              // 5.5
                    Thought("5_Gedachte_NietAlleen", "Maybe I don't have to carry this alone.",
                        voPath: $"{VoDir}/s05_vo_03_not_alone.wav"),                                          // 5.6
                    Reply("5_Antwoord_Eerlijk", "Lucas",
                        "Honestly? I'm not doing too well. I don't really know how to explain it.", true,
                        voPath: $"{VoDir}/s05_vo_02_honest_text.wav"),                                        // 5.7
                    Msg("6_Lucas_ErVoorJe", "Lucas", Friend, "You don't have to explain it all. I'm here for you."), // 5.8
                    Msg("6_Lucas_Praten", "Lucas", Friend, "Want to talk for a bit?"),                        // 5.9
                    Reply("6_Antwoord_NietVeel", "Lucas", "I don't know if I'll be able to say much."),       // 5.10
                    Msg("6_Lucas_SamenZitten", "Lucas", Friend, "That's okay. We can also just sit together for a while."), // 5.11
                });

            ConfigureObjectives(so, areas);

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ doelen per kamer

        const string Grip = "<b>GRIP</b>";

        /// <summary>
        /// Een doel in elke kamer, verweven met het verhaal, zodat elk mechanic gebruikt wordt: kijken (tutorialmuur),
        /// een kleine deur (locker), grijpen + trekker (laptop), grijpen (pen, boek, rekenmachine, briefje), een scherm
        /// aanzetten, een knop (automaat, kraan). De voorwerpen worden in de scene gezocht: van de juiste soort, in de
        /// juiste kamer, het dichtst bij de deur (zo vindt de speler ze snel).
        /// </summary>
        static void ConfigureObjectives(SerializedObject so, Transform areas)
        {
            var steps = so.FindProperty("steps");
            var day = (SchoolDay)so.targetObject;

            // Proloog: de tutorialmuur naast de voordeur
            SetObjective(so.FindProperty("prologueObjective"), SchoolDay.ObjectiveTiming.AfterArrival, new Object[0],
                new[] { Stage(Find("SM_Deco_Graffiti_Controls", null, Vector3.zero), SchoolDay.ObjectiveKind.Look,
                    "Look at the <b>CONTROLS</b> on the wall next to the front door") },
                new Object[0]);

            for (var i = 0; i < steps.arraySize; i++)
            {
                var step = steps.GetArrayElementAtIndex(i);
                var name = step.FindPropertyRelative("name").stringValue;
                var area = step.FindPropertyRelative("area").objectReferenceValue as BoxCollider;
                Bounds? room = area != null ? new Bounds(area.transform.position, area.size) : null;
                var door = DoorOf(room);
                var objective = step.FindPropertyRelative("objective");
                switch (name)
                {
                    case "Gang_Ochtend":   // na het gesprek: de locker (vlak bij het kantoor) is leeg
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterConversation,
                            new Object[] { Thought("1_Gedachte_Locker", "My books are still in my locker.") },
                            new[] { Stage(Find("SM_Hall_Locker_Row_5_Door", new Bounds(new Vector3(-14f, 1f, 27f), new Vector3(6f, 3f, 2.5f)), new Vector3(-11.5f, 1f, 26.6f)),
                                SchoolDay.ObjectiveKind.Open, $"Open your locker: squeeze {Grip} on the locker door") },
                            new Object[] { Thought("1_Gedachte_LockerLeeg", "Empty. I forgot them at home again.") });
                        break;
                    case "Kantoor":
                        var laptop = Find("SM_Class_Laptop_Closed", room, door);
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[] { Thought("1b_Gedachte_Laptop", "I have to report it on the school laptop.") },
                            new[]
                            {
                                Stage(laptop, SchoolDay.ObjectiveKind.Grab, $"Pick up the laptop: squeeze and hold {Grip}"),
                                Stage(laptop, SchoolDay.ObjectiveKind.Open, "Keep holding it and pull the <b>TRIGGER</b> to open it"),
                            },
                            new Object[0]);
                        break;
                    case "Klas":
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[] { Thought("2_Gedachte_Pen", "I should at least try to take some notes.") },
                            new[] { Stage(Find("SM_Prop_Pen", room, door), SchoolDay.ObjectiveKind.Grab, $"Take a pen: squeeze {Grip}") },
                            new Object[0]);
                        break;
                    case "Computerlokaal":
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[] { Thought("2b_Gedachte_Computer", "Let's see what the group has done so far.") },
                            new[] { Stage(Find("SM_Class_PC_Monitor", room, door), SchoolDay.ObjectiveKind.Use, $"Turn on a computer: squeeze {Grip} on the screen") },
                            new Object[0]);
                        break;
                    case "Bibliotheek":
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[] { Thought("2c_Gedachte_Boek", "Maybe reading something will help me focus.") },
                            new[] { Stage(Find("SM_Prop_Book_A_Thought", room, door), SchoolDay.ObjectiveKind.Grab, $"Pick up the book: squeeze {Grip}") },
                            new Object[0]);
                        break;
                    case "Eetzaal":   // onderweg: de automaat in de gang naast de refter
                        var vending = Find("SM_Hall_VendingMachine", null, Vector3.zero);
                        SetObjective(objective, SchoolDay.ObjectiveTiming.BeforeArrival,
                            new Object[] { Thought("3_Gedachte_Automaat", "Mom said to eat something. A drink will have to do.") },
                            new[]
                            {
                                Stage(vending != null ? vending.transform.Find("SM_Hall_VendingMachine_Button")?.gameObject : null,
                                    SchoolDay.ObjectiveKind.Use, $"Press the yellow button: squeeze {Grip}"),
                                Stage(vending, SchoolDay.ObjectiveKind.TakeProduct, $"Take the bottle from the tray: squeeze {Grip}"),
                            },
                            new Object[] { Thought("3_Gedachte_Refter", "Now find a seat in the cafeteria.") });
                        break;
                    case "Toilet":
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[] { Thought("4_Gedachte_Water", "Some cold water on my face. Just breathe.") },
                            new[] { Stage(Find("SM_WC_Sink_Tap", null, new Vector3(-0.5f, 1f, 32f)), SchoolDay.ObjectiveKind.Use, $"Turn on the tap: squeeze {Grip}") },
                            new Object[0]);
                        break;
                    case "Klas_B":
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[] { Thought("4b_Gedachte_Rekenmachine", "I'll need a calculator for this.") },
                            new[] { Stage(Find("SM_Prop_Calculator", room, door), SchoolDay.ObjectiveKind.Grab, $"Take a calculator: squeeze {Grip}") },
                            new Object[0]);
                        break;
                    case "Leraarskamer":
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival,
                            new Object[]
                            {
                                Thought("4c_Gedachte_Niemand", "Nobody here."),                                       // 4c.2
                                Thought("4c_Gedachte_Briefje", "There's a note on the table. It has my name on it."),
                            },
                            new[] { Stage(StaffNote(areas, room), SchoolDay.ObjectiveKind.Grab, $"Pick up the note: squeeze {Grip}") },
                            new Object[0]);
                        break;
                    default:
                        SetObjective(objective, SchoolDay.ObjectiveTiming.AfterArrival, new Object[0],
                            new (GameObject, SchoolDay.ObjectiveKind, string)[0], new Object[0]);
                        break;
                }
            }
        }

        static (GameObject, SchoolDay.ObjectiveKind, string) Stage(GameObject target, SchoolDay.ObjectiveKind kind, string hint)
        {
            if (target == null)
                Debug.LogWarning($"Schooldag: geen voorwerp gevonden voor het doel \"{hint}\"");
            return (target, kind, hint);
        }

        static void SetObjective(SerializedProperty objective, SchoolDay.ObjectiveTiming timing, Object[] prompt,
            (GameObject target, SchoolDay.ObjectiveKind kind, string hint)[] stages, Object[] onDone)
        {
            objective.FindPropertyRelative("timing").enumValueIndex = (int)timing;
            SetArray(objective.FindPropertyRelative("prompt"), prompt);
            SetArray(objective.FindPropertyRelative("onDone"), onDone);
            var list = objective.FindPropertyRelative("stages");
            var valid = stages.Where(st => st.target != null).ToArray();
            list.arraySize = valid.Length;
            for (var k = 0; k < valid.Length; k++)
            {
                var e = list.GetArrayElementAtIndex(k);
                e.FindPropertyRelative("target").objectReferenceValue = valid[k].target;
                e.FindPropertyRelative("kind").enumValueIndex = (int)valid[k].kind;
                e.FindPropertyRelative("hint").stringValue = valid[k].hint;
            }
        }

        /// <summary>Midden van de deur van een kamer (een echte deur aan de gang), of het midden van de kamer.</summary>
        static Vector3 DoorOf(Bounds? room)
        {
            if (!room.HasValue)
                return Vector3.zero;
            var b = room.Value;
            var best = b.center;
            var bestD = float.MaxValue;
            foreach (var d in Object.FindObjectsByType<VRSchool.Interaction.SwingDoor>(FindObjectsSortMode.None))
            {
                var r = d.GetComponentInChildren<Renderer>();
                if (r == null || r.bounds.size.y < 1.9f)
                    continue;
                var c = r.bounds.center;
                var dist = Vector3.Distance(b.ClosestPoint(c), c);
                if (dist < 0.8f && dist < bestD)
                {
                    bestD = dist;
                    best = c;
                }
            }
            return best;
        }

        /// <summary>Het object met deze naam(start), in de kamer (of overal), het dichtst bij 'near'.</summary>
        static GameObject Find(string prefix, Bounds? room, Vector3 near)
        {
            GameObject best = null;
            var bestD = float.MaxValue;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!Matches(t.name, prefix) || !t.gameObject.activeInHierarchy)
                    continue;
                if (t.GetComponentInParent<VRSchool.Visual.MirrorCopySync>() != null || IsMirrorCopy(t))
                    continue;   // niet de kopie in de spiegelwereld
                if (room.HasValue && !room.Value.Contains(new Vector3(t.position.x, room.Value.center.y, t.position.z)))
                    continue;
                var d = (t.position - near).sqrMagnitude;
                if (d < bestD)
                {
                    bestD = d;
                    best = t.gameObject;
                }
            }
            return best;
        }

        /// <summary>"SM_Prop_Pen", "SM_Prop_Pen (3)" en "SM_Hall_Locker_Row_5_Door_2" passen; "SM_Prop_Pencil" en
        /// "SM_Hall_VendingMachine_Button" niet (bij respectievelijk "SM_Prop_Pen" en "SM_Hall_VendingMachine").</summary>
        static bool Matches(string name, string prefix)
        {
            if (!name.StartsWith(prefix))
                return false;
            var rest = name.Substring(prefix.Length);
            return rest.Length == 0 || rest[0] == ' ' || rest[0] == '(' || (rest.Length > 1 && rest[0] == '_' && char.IsDigit(rest[1]));
        }

        static bool IsMirrorCopy(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name == "MirrorWorld")
                    return true;
            return false;
        }

        /// <summary>Een briefje van de leerkracht op de tafel in de leraarskamer (bestaat het al, dan hergebruiken).</summary>
        static GameObject StaffNote(Transform areas, Bounds? room)
        {
            const string NoteName = "Objective_Note_Leraarskamer";
            var holder = areas.parent.Find("ObjectiveProps");
            if (holder == null)
            {
                holder = new GameObject("ObjectiveProps").transform;
                holder.SetParent(areas.parent, false);
            }
            var existing = holder.Find(NoteName);
            if (existing != null)
                return existing.gameObject;
            if (!room.HasValue)
                return null;
            // de tafel in de leraarskamer: de grootste platte collider op tafelhoogte
            Collider table = null;
            foreach (var c in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                var b = c.bounds;
                if (c.attachedRigidbody != null || !room.Value.Contains(new Vector3(b.center.x, room.Value.center.y, b.center.z)))
                    continue;
                if (b.max.y < 0.65f || b.max.y > 0.85f || b.size.x * b.size.z < 0.5f)
                    continue;
                if (table == null || b.size.x * b.size.z > table.bounds.size.x * table.bounds.size.z)
                    table = c;
            }
            var guid = AssetDatabase.FindAssets("SM_Class_PaperNote t:Prefab").FirstOrDefault();
            if (table == null || guid == null)
                return null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            var note = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
            note.name = NoteName;
            var top = table.bounds;
            // plat op de tafel, iets naar de kant van de deur (noord)
            note.transform.position = new Vector3(top.center.x, top.max.y + 0.003f, top.center.z + top.extents.z * 0.4f);
            note.transform.rotation = Quaternion.Euler(90f, 15f, 0f);
            return note;
        }

        /// <summary>
        /// Koppelt de vergrendeling van de gang (scène 5) aan de aankomst in de laatste stap: de speler staat dan in de
        /// eindeloze gang, voorbij alle lokalen, en kan dus nergens opgesloten raken. De stap wordt op naam gezocht,
        /// zodat de koppeling klopt als er stappen bijkomen. Geeft false terug als de stap ontbreekt.
        /// </summary>
        public static bool ConnectHallwayLockdown(SchoolDay day, HallwayEndSequence sequence)
        {
            if (day == null || sequence == null)
                return false;
            var steps = new SerializedObject(day).FindProperty("steps");
            for (var i = 0; i < steps.arraySize; i++)
            {
                if (steps.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue != FinalStep)
                    continue;
                UnityEventTools.AddPersistentListener(day.GetStepArrivedEvent(i), sequence.ActivateHallwayLockdown);
                EditorUtility.SetDirty(day);
                return true;
            }
            return false;
        }

        static void SetStep(SerializedProperty step, string name, Object[] onStart, BoxCollider area, Object[] onArrive)
        {
            step.FindPropertyRelative("name").stringValue = name;
            SetArray(step.FindPropertyRelative("onStart"), onStart);
            step.FindPropertyRelative("area").objectReferenceValue = area;
            SetArray(step.FindPropertyRelative("onArrive"), onArrive);
            // Gekoppelde events horen bij een stap op naam (de vergrendeling): bij het herschikken leegmaken,
            // ConnectHallwayLockdown koppelt ze daarna opnieuw.
            step.FindPropertyRelative("onArrived.m_PersistentCalls.m_Calls").arraySize = 0;
            step.FindPropertyRelative("onCompleted.m_PersistentCalls.m_Calls").arraySize = 0;
        }

        static void SetArray(SerializedProperty array, Object[] items)
        {
            array.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++)
                array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        static BoxCollider Area(Transform parent, string name, Vector3 floor, Vector2 sizeXZ)
        {
            var existing = parent.Find(name);
            var go = existing != null ? existing.gameObject : new GameObject(name);
            go.transform.SetParent(parent, false);
            // Vloer tot plafond (3 m): ook wie op een stoel of tafel stapt (stapgrootte rig 0,5 m) telt mee.
            go.transform.position = floor + Vector3.up * 1.5f;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var box = go.GetComponent<BoxCollider>();
            if (box == null)
                box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(sizeXZ.x, 3f, sizeXZ.y);
            return box;
        }

        static NotificationData Goal(string file, string text) => Msg(file, "Calendar", Calendar, text);

        static NotificationData Thought(string file, string text, float pauseBefore = 0f, string voPath = null) =>
            Msg(file, "Thought", Thinking, text, MessageKind.Thought, pauseBefore: pauseBefore, voPath: voPath);

        static NotificationData Reply(string file, string contact, string text, bool waitForSend = false, string voPath = null) =>
            Msg(file, PlayerName, Noah, text, MessageKind.Reply, contact, waitForSend, voPath: voPath);

        static NotificationData Deleted(string file, string contact, string text, string voPath = null) =>
            Msg(file, PlayerName, Noah, text, MessageKind.Deleted, contact, voPath: voPath);

        static NotificationData Msg(string file, string sender, Color color, string text,
            MessageKind kind = MessageKind.Incoming, string contact = "", bool waitForSend = false, float pauseBefore = 0f, string voPath = null)
        {
            var path = $"{Folder}/{file}.asset";
            var data = AssetDatabase.LoadAssetAtPath<NotificationData>(path);
            if (data != null)
                return data;
            data = ScriptableObject.CreateInstance<NotificationData>();
            data.sender = sender;
            data.senderColor = color;
            data.message = text;
            data.kind = kind;
            data.contact = contact;
            data.waitForSend = waitForSend;
            data.pauseBefore = pauseBefore;
            data.displayDuration = Mathf.Clamp(2.5f + text.Length * 0.05f, 3.5f, 6.5f);
            if (!string.IsNullOrEmpty(voPath))
                data.voiceOver = AssetDatabase.LoadAssetAtPath<AudioClip>(voPath);
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        static void EnsureFolder()
        {
            var parts = Folder.Split('/');
            var current = parts[0];
            foreach (var part in parts.Skip(1))
            {
                if (!AssetDatabase.IsValidFolder($"{current}/{part}"))
                    AssetDatabase.CreateFolder(current, part);
                current = $"{current}/{part}";
            }
        }
    }
}
