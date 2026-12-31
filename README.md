# Another School Day

**Team Liminal** · Project Mixed Reality · VR-experience voor Meta Quest

*Another School Day* laat je één schooldag beleven door de ogen van Noah, een jongen met een depressie. De school is een *liminal space*: herkenbaar, maar leeg, koud en vervreemdend. Wat Noah voelt, zie je op zijn gsm en in zijn gedachten: korte antwoorden, berichten die hij typt en weer wist, en iedereen die probeert tot hem door te dringen. Pas op het einde stuurt hij, met jouw hand op **Send**, één eerlijk bericht.

Doel: begrip en bewustwording. Depressie is vaak onzichtbaar ("moe", "stil", "het gaat wel"). De experience toont hoe het vanbinnen voelt, zonder horror, en eindigt hoopvol: hulp vragen is een teken van kracht.

Alle tekst in de experience is Engels. Een volledige run duurt ongeveer 13 minuten.

---

## Team

| Lid | Rol | Belangrijkste bijdragen |
|---|---|---|
| Hind | Psychologie en medische inhoud | Psychologische basis (cognitieve theorie van Beck), symptomen vertaald naar scènes, de tien bewustwordingsposters, medische controle van de teksten |
| Laurens | Level building en verhaalflow | Hoofdscène met de school en de eindeloze gang, de overgang aan de voordeur, de doelen van de schooldag, toiletten met spiegelgang, bibliotheek, menu- en eindschermflow, controls-graffiti |
| Nathan | Gebruikersinterface en VR-comfort | Meldingssysteem dat de speler volgt, sfeer in de refter, startpositie, wekker, gsm-handcollisie, comfortinstellingen |
| Nick | 3D-omgeving en gsm | Repository en Git LFS, modulaire bouwkit in Blender, klasassets, 3D-gsm met chat, eerste versie van de schooldag, textures, visuele routing, collisies |
| Robbe | Personage, teksten en afwerking | Spelerspersonage (model, rig, wandelanimatie, first-person lichaam), doelteksten en tutorials, leestempo, posters plaatsen, spiegelreflectie, eindintegratie |
| Sam | Audio en visueel ontwerp | Audiobibliotheek, mixer en snapshots, verhaalgeluiden en voice-overs, gangverlichting, roomsynchronisatie, hoofdmenu, scherpe tekst |

---

## De experience

### Verloop

| Plek | Wat er gebeurt | Doel voor de speler | Symptoom |
|---|---|---|---|
| Startscherm | Titel en Start | Op Start drukken | |
| Intro | Zwart beeld, quotes, wekker | | |
| Schoolpoort | Zonnig plein, eerste gedachten en de klasgroep | De CONTROLS-muur bekijken | Opzien tegen de dag |
| Gang | De voordeur slaat dicht, alles wordt donker | De locker openen (leeg) | Vermoeidheid, vergeetachtigheid |
| Kantoor | Afwezigheid melden, de leerlingenbegeleiding biedt hulp | De laptop openklappen (grip + trigger) | Hulp vermijden |
| Lokaal A | Les, het blad blijft leeg | Een pen pakken | Concentratie |
| Computerlokaal | Het groepswerk werd zonder hem verdeeld | Een computer aanzetten | Zich een last voelen |
| Bibliotheek | Studie-uur, het hoofd zit te vol | Een boek pakken | Piekeren |
| Automaat | "Eat something", zei mama | Op de knop drukken en het flesje pakken | |
| Eetzaal | Lucas nodigt hem uit, hij zit alleen | | Eenzaamheid |
| Toiletten | Mama vraagt hoe het gaat; de spiegel | De kraan openzetten | Somberheid, gevoelens niet kunnen uiten |
| Lokaal B | Wiskundetoets, het hoofd is leeg | Een rekenmachine pakken | Faalangst |
| Leraarskamer | De leerkracht is er niet, daarna zijn bericht | Het briefje pakken | Schuld, doen alsof |
| Eindeloze gang | De deuren gaan op slot; het eerlijke bericht aan Lucas | Zelf op **Send** drukken | Eerste stap naar steun |
| Eindscherm | Boodschap en hulplijnen | Play again of Quit | |

Elke plek heeft een wegwijs op de gsm, een stippenlijn op de vloer en een control hint. Het voorwerp van het doel licht op, met een zwevende marker erboven.

### Besturing (Meta Quest Touch)

| Actie | Knop |
|---|---|
| Lopen | Linker stick |
| Draaien / teleporteren | Rechter stick (vooruit duwen = teleporteren, max. 10 m) |
| Deuren openen, voorwerpen pakken | **Grip** (knijpen) |
| Gebruiken wat je vasthoudt (bv. de laptop openklappen) | **Trigger** |
| Gsm openen of sluiten | **X** |
| Pauzemenu (Resume, Restart, Quit) | **Menu**-knop linkercontroller |

De experience speel je rechtop. De lengte van de speler wordt automatisch geijkt bij Start en wanneer de headset wordt afgezet.

### Tijdens een demo

- **Nieuwe speler, vorige nog niet klaar:** druk op de **Menu**-knop van de linkercontroller en kies **Restart**. Je gaat terug naar het startscherm en alles begint opnieuw (verhaal, tutorial, lengte-ijking).
- Op het eindscherm doen **Play again** en **Quit** hetzelfde.
- In de Unity Editor: **Escape** opent het pauzemenu.

---

## Technisch

| Onderdeel | Versie |
|---|---|
| Unity | 6000.4.3f1 (Universal Render Pipeline) |
| XR | OpenXR (Meta Quest-feature, Touch-controllerprofielen), XR Interaction Toolkit 3.4.1 |
| Input | Input System 1.19 |
| Doelplatform | Meta Quest 2 / 3 / 3S (Android, ARM64, IL2CPP, API 32+); in de Editor via Quest Link |
| 3D | Blender 5.2 (procedurele bouwscripts in `blender/tools/`) |
| Opslag | Git LFS voor `.blend`, `.fbx`, textures en audio |

### Aan de slag

1. Installeer [Git LFS](https://git-lfs.com/) en voer eenmalig `git lfs install` uit.
2. Clone de repository. Op Windows best op een kort pad (bv. `C:\mr\`) of via een junction: Unity kan paden langer dan 260 tekens in de package-cache niet lezen.
3. Open `mixed_reality/` in Unity Hub met Unity **6000.4.3f1**. Laat Unity Hub openstaan tijdens het werken (nodig voor de XRI-projectvalidatie).
4. Open de scène **`Assets/Scenes/Main.unity`**.
5. Testen met een Quest: verbind de headset met Quest Link (of Air Link) en druk op Play. Zonder headset start de XR Interaction Simulator.

### Build voor de Quest

1. **File > Build Profiles**: kies **Android** en klik op *Switch Platform*.
2. In de build zit enkel `Assets/Scenes/Main.unity`.
3. Productnaam *Another School Day*, package `com.TeamLiminal.AnotherSchoolDay`.
4. Sluit de Quest aan (ontwikkelaarsmodus aan) en kies **Build And Run**, of installeer de APK met SideQuest of `adb install`.

### Mappenstructuur

```
blender/                  3D-bronbestanden (.blend), textures en Blender-bouwscripts (zie blender/README.md)
docs/                     verhaal, plannen en statusoverzichten (zie hieronder)
mixed_reality/            het Unity-project
  Assets/Scenes/          Main.unity (de experience; enige scène in de build)
                          Classroom_01, Cafeteria_01, Entrance_01, Toilets_01, Hallway_01: bronscènes van de
                          kamers (gesynchroniseerd naar room-prefabs die Main gebruikt)
                          Test_Player.unity: testscène voor het spelerspersonage
  Assets/Scripts/
    Gameplay/             SchoolDay (verhaal en doelen), GoalGuide (stippenlijn), ObjectiveGuide (marker en hints),
                          StoryFlow (eindscherm), MirrorMoment, Phase2Transition, HallwayEndSequence
    Notifications/        gsm, meldingen, gedachte-ondertitel
    Player/               PlayerBody (first-person lichaam, IK), PlayerWalk, ComfortLocomotion
    Interaction/          grijpregels, deuren, knoppen, hints, botsing van de speler
    UI/                   hoofdmenu, pauzemenu, ExperienceControl, ReadingComfort
    Audio/                SchoolAudioDirector (sfeer per stap)
    Visual/               intro, spiegels, mist, verlichting
    Editor/               bouwscripts (menu "VR School"): kits, kamers, Main, schooldag
  Assets/_Project/Data/SchoolDay/   alle berichten en gedachten (NotificationData)
```

Bouwscripts in de Unity Editor staan onder het menu **VR School**. Met **VR School > Schooldag bijwerken in de open scene** zet je de stappen, gebieden en doelen van de schooldag in Main zonder de scène opnieuw te bouwen.

---

## Documentatie

| Document | Inhoud |
|---|---|
| [`docs/verhaal/verhaal_en_berichten.md`](docs/verhaal/verhaal_en_berichten.md) | **Centraal document:** het verhaal per scène, alle berichten en gedachten, de doelen per kamer, sfeer, interactie en posters |
| [`docs/verhaal/projectconcept_vr_experience_depressie.md`](docs/verhaal/projectconcept_vr_experience_depressie.md) | Het oorspronkelijke projectconcept |
| [`docs/verhaal/achtergrondonderzoek_documentatie_depressie.md`](docs/verhaal/achtergrondonderzoek_documentatie_depressie.md) | Achtergrondonderzoek over depressie |
| [`docs/feedback_14-12_status.md`](docs/feedback_14-12_status.md) | De feedback van 14-12 en hoe die verwerkt is |
| [`docs/Interaction_Audit.md`](docs/Interaction_Audit.md) | Alle interacties in de wereld |
| [`docs/GSM_Plan.md`](docs/GSM_Plan.md) | Ontwerp van de gsm |
| [`docs/VR_School_Asset_Plan.md`](docs/VR_School_Asset_Plan.md) | Assetplan van de school |
| [`docs/scrum_backlog_to_do_s_vr_project.md`](docs/scrum_backlog_to_do_s_vr_project.md) | De eerste backlog (historisch: hoort bij het oorspronkelijke concept) |
| [`blender/README.md`](blender/README.md) | Naamgeving, Git LFS-locking en exports uit Blender |

---

## Hulp

De experience eindigt met hulplijnen in België (gratis en anoniem): **102** Awel (voor jongeren), **106** Tele-Onthaal, **1813** Zelfmoordlijn.

## Credits

- Posters: ontwerp van Hind (`docs/posters/`).
- Emoji in de berichten (`mixed_reality/Assets/_Project/UI/Emoji/`): [Twemoji](https://github.com/jdecked/twemoji) ("2764", "1f602", "1f605"), © 2022–present Jason Sofonia & Justine De Caires, © 2014–2021 Twitter, licentie [CC-BY 4.0](https://creativecommons.org/licenses/by/4.0/). Wijziging: de drie afbeeldingen zijn samengevoegd tot één atlas (`Emoji_Atlas.png`) voor TextMesh Pro.
- XR Interaction Toolkit Starter Assets en de VR-template van Unity.
