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
            ("3_Agenda_Middag", "12:05 · Lunch in the cafeteria, past the restrooms"),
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
                new Object[] { Goal("1b_Agenda_Kantoor", "08:27 · Hand in Mom's note at the office first: turn left, the last door on the left") }, // 1b.1
                // heel het kantoor (x -16..-10,3; z 16..26)
                Area(areas, "Area_Kantoor", new Vector3(-13.15f, 0f, 21f), new Vector2(5.5f, 9.6f)),
                new Object[]
                {
                    Thought("1b_Gedachte_Afwezig", "Absent again yesterday. \"Sick,\" says the note."),       // 1b.2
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
                    Thought("2c_Gedachte_Zin", "I've read the same sentence five times now."),                // 2c.2
                    Thought("2c_Gedachte_Gefocust", "Everyone here seems so focused. Why can't I be?"),       // 2c.3
                    Thought("2c_Gedachte_Hoofd", "My head is too full of things I can't even name."),         // 2c.4
                });

            // Scène 3: middagpauze in de refter
            SetStep(steps.GetArrayElementAtIndex(i++), "Eetzaal",
                new Object[] { Goal("3_Agenda_Middag", "12:05 · Lunch in the cafeteria, past the restrooms") },                    // 3.1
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
                    Thought("4c_Gedachte_Niemand", "Nobody here."),                                           // 4c.2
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

            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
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
