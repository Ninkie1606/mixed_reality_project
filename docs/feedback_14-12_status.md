# Feedback 14-12: status

Overzicht van de feedback van 14-12 (`Feedback14-12-2026.md`, `FeedbackUitgebreid14-12-2026.txt`) en de taakverdeling (`Taakverdeling14-12-2026.txt`): wat er gedaan is, en waar. Laatst nagekeken op 27-12-2026 in de editor met de XR-simulator. Op de Quest 3S moet alles nog één keer getest worden.

## Feedbackpunten

| Feedback | Wie | Status | Waar |
|---|---|---|---|
| Verhaalflow van begin tot einde | Laurens | klaar | scène 0-5 (#21, #23, #30), eindscherm (#45) |
| Main menu (speler kan op Start klikken) | Laurens, Sam | klaar | #44, #45, #46 |
| Duidelijker doel / waar je naartoe moet | Robbe, Nick | klaar | wegwijs met richting + herinnering (#48), visuele routing (#50) |
| Duidelijkere tutorial, verder van de deur spawnen | Nick, Robbe | klaar | startpositie (#47), deurhint (#48, #54) |
| Knop voor deuren in de tutorial/graffiti | Nick, Robbe | klaar | graffiti zegt "squeeze grip" (#48) |
| Minder luide ademhaling, pauzes | Nathan, Sam | klaar | ademhaling met natuurlijke pauzes (#44) |
| Tragere tekst, betere leesbaarheid | Sam, Robbe | klaar | #44, #51 (experience ~8 min) |
| Wazigheid tekst weg | Sam | klaar | scherpere tekst, geen DoF op de HUD (#44) |
| Hand collision met de gsm | Nathan | klaar | gsm schuift naar de camera, hand steekt er niet meer door (#43) |
| Audio in de headset | Nathan | klaar in de editor, **Quest-test nodig** | alle geluiden (#37, #38, #49); korte clips worden nu vooraf geladen, zodat ze op de Quest niet haperen of te laat komen (`fix/audio-quest-preload`) |
| Minder zeeziekte, graduele movement, minder snappy draaien | Nathan | klaar | `ComfortLocomotion`: lopen en draaien versnellen geleidelijk (#50) |
| Vignette bij wandelen weg | Nathan | klaar | #53 |
| Teleporting | Nathan | klaar | tot max. 10 m (#53) |
| Springen weg | Sam | klaar | #44 |
| Zitten (op stoel) | Nathan | klaar | `ChairSit` met A (#50); X opende ook de gsm en liet je tegelijk zitten, nu alleen A (`fix/zitten-knop-a`) |
| Meer interactie met de wereld | Nathan | klaar | deuren, kasten, lockers, schermen, projectiedoek, laptops, kranen, zeep, handdroger, automaat, 446 grijpbare voorwerpen, stoelen verschuiven en zitten, gedachtenboeken in de bib (zie `Interaction_Audit.md`) |
| Bepaalde events | Laurens | klaar | voordeur slaat dicht en de school wordt donker (#19), tinnitus in de klas (#38), gangen op slot + mist in scène 5 (#28), gedachtenboeken (#42), spiegelmoment (`feature/spiegel-reflectie`) |
| Reflectie in de spiegel | Laurens, Nick | klaar | je ziet jezelf in de toiletspiegels, ook spiegel-in-spiegel, met gedachte 4.7 (`feature/spiegel-reflectie`) |
| Posters van Hind | Nick, Robbe | klaar | 10 posters langs de route (#55) |
| WC-deuren tekst herbekijken | Robbe, Nick | klaar | VACANT/OCCUPIED (#50), antwoorden onder de vraag (#55) |
| Kleuren en atmosfeer zijn goed | - | behouden | geen ingrijpende wijzigingen aan licht of kleuren |

## Taakverdeling

| Wie | Taak | Status |
|---|---|---|
| Nathan | [Kritiek] Hand collision met gsm | klaar (#43) |
| Nathan | [Hoog] Audio in de headset checken | voorbereid (preload); volume en 3D-balans op de Quest zelf beluisteren |
| Nathan | [Hoog] VR-comfort: graduele movement, vignette, teleport | klaar (#50, #53) |
| Nathan | [Optioneel] Meer interactie, zitten op stoel | klaar (#50, zitknop gefixt) |
| Laurens | [Kritiek] Verhaalflow + main menu + triggers | klaar (#44, #45) |
| Laurens | [Hoog] Script-timing, Quest-specifieke issues | timing (#51); audio-laden op Android (`fix/audio-quest-preload`); verder pas na een test op de Quest |
| Laurens | [Optioneel] Events + check spiegel-reflectie | klaar (`feature/spiegel-reflectie`) |
| Robbe | [Kritiek] Doel + deurtutorial | klaar (#48) |
| Robbe | [Hoog] Leesbaarheid/tempo | klaar (#51) |
| Robbe | [Medium] WC-deuren + posters | klaar (#55) |
| Nick | [Kritiek] Spawn, routing, graffiti | klaar (#47, #48, #50) |
| Nick | [Medium] Posters plaatsen + WC-deur visuals | klaar (#50, #55) |
| Nick | [Optioneel] Spiegel-opstelling + props | klaar: spiegels in de toiletten (#29), reflectie (`feature/spiegel-reflectie`) |

## Nog te doen op de Quest 3S

1. Volledige dag doorspelen: menu, scène 0-5, eindscherm.
2. Audio: volume, 3D-richting, ademhaling niet te luid, voice-overs gelijk met de tekst.
3. Comfort: lopen, draaien en teleporten zonder misselijkheid.
4. Leesbaarheid van gsm, gedachten, posters en deurhint in de headset.
5. Toiletten: reflectie in de spiegel en framerate daar.
