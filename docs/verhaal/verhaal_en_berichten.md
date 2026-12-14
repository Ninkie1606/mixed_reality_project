# Verhaal en berichten

Dit is het **centrale document** voor het verhaal van de schooldag en alle teksten in het spel. Pas teksten eerst hier aan.

Alle teksten die de speler ziet zijn in het **Engels**; de uitleg in dit document blijft Nederlands.

Samengevoegd uit:
- het scenario [Mixed Reality - Ideeën](<Mixed Reality - Ideeën.md>) (vooral de versie met gesprekken),
- de nieuwe keuzes voor scène 0 en de extra antwoorden,
- de berichten die nu in het spel zitten (`mixed_reality/Assets/_Project/Data/SchoolDay/`, opgezet door `VRSchoolDayBuilder.cs`).

> Dit document aanpassen verandert **niets vanzelf in het spel**. Teksten staan in `mixed_reality/Assets/_Project/Data/SchoolDay/`. `VRSchoolDayBuilder.cs` maakt een asset alleen aan als die nog niet bestaat: pas een bestaande tekst dus ook in de asset aan (Inspector).

---

## 1. Legende

| Type | Betekenis |
|---|---|
| **Bericht** | Bericht van iemand anders op de gsm |
| **Antwoord** | Bericht dat Noah verstuurt |
| **Gewist** | Noah typt dit en wist het weer |
| **Gedachte** | Wat Noah denkt; zwevende ondertitel, los van de gsm |
| **Wegwijs** | Vertelt de speler waar die naartoe moet |
| **Actie** | Wat er gebeurt of wat Noah doet |

| Kolom "In spel" | Betekenis |
|---|---|
| **Ja** | Zit in het spel |
| **Deels** | Gedeeltelijk in het spel |
| **Nee** | Nog toe te voegen |

**De speler is Noah**, de jongen uit het verhaal. Op de gsm staat zijn naam boven zijn eigen berichten.

**Lucas** is de vriend. Zo heet hij in het spel; in het scenario staat "Vriend". In het spel heten de andere afzenders **Mom** (mama), **Classmate** (klasgenoot), **Class group** (klasgroep) en **Calendar** (agenda).

---

## 2. Overzicht van de dag

| Scène | Plaats | Wat willen we tonen | Wegwijs |
|---|---|---|---|
| 0 | Schoolpoort | Opzien tegen de schooldag | 08:25 · School starts soon. Go in through the front doors |
| 1 | Schoolgang | Vermoeidheid, gebrek aan energie | 08:30 · Class in Room A: turn left in the hallway (na het gesprek) |
| 2 | Klaslokaal A | Concentratieproblemen, minder zelfvertrouwen | geen (zie scène 1) |
| 3 | Eetzaal (refter) | Sociale terugtrekking, eenzaamheid | 12:05 · Lunch in the cafeteria, across the hallway |
| 4 | Toilet | Somberheid, moeite om gevoelens te uiten | "I need to get away for a bit. The restrooms, next to the cafeteria." |
| 5 | Schoolgang | Verlies van interesse; eerste stap naar steun | 15:40 · School's out. Walk past the library to the end of the hallway |

---

## 3. Verhaal en berichten per scène

De volgorde in de tabellen is de volgorde in het verhaal.

---

### Scène 0: De schoolpoort

**Verhaal:** De jongen staat 's morgens stil voor de poort. Hij ziet op tegen de schooldag. De schoolbel klinkt in de verte.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 0.1 | Actie | | De jongen staat stil voor de poort. De schoolbel klinkt. (nu een stille pauze, nog geen belgeluid) | Deels |
| 0.2 | Gedachte | Noah | Here we go again. | Ja |
| 0.3 | Gedachte | Noah | Another whole day of pretending everything's okay. | Ja |
| 0.4 | Gedachte | Noah | I don't want to be here. | Ja |
| 0.5 | Gedachte | Noah | I wish I could just crawl back into bed. | Ja |
| 0.6 | Actie | | Zijn gsm trilt. | Ja |
| 0.7 | Bericht | Class group | Who else is sooo excited for today? 😂 | Ja |
| 0.8 | Gewist | Noah | not me | Ja |
| 0.9 | Antwoord | Noah | 😂 | Ja |
| 0.10 | Actie | | Hij haalt diep adem en wandelt door de poort. (de speler loopt zelf naar binnen) | Ja |
| 0.11 | **Wegwijs** | Calendar | 08:25 · School starts soon. Go in through the front doors | Ja |

---

### Scène 1: De lege schoolgang

**Verhaal:** Normaal is de gang druk, maar nu lijkt ze bijna leeg. Het licht is koud, de muren zijn grijs en de gang lijkt langer dan normaal. Zijn voetstappen weerklinken. In de verte staan enkele leerlingen; hun stemmen klinken gedempt.

**Liminal space:** Hij is alleen op een plaats waar normaal veel mensen zijn. De ruimte is herkenbaar, maar voelt afstandelijk en onwerkelijk.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 1.1 | Gedachte | Noah | I'm already tired and the day has only just started. | Ja |
| 1.2 | Bericht | Mom | Did you get up okay? Don't forget to eat something ❤️ | Ja |
| 1.3 | Gewist | Noah | I barely slept | Ja |
| 1.4 | Antwoord | Noah | Yes mom, I'll be fine. | Ja |
| 1.5 | Bericht | Lucas | Bro, where are you? We're already at school. | Ja |
| 1.6 | **Wegwijs** | Calendar | 08:30 · Class in Room A: turn left in the hallway | Ja |

---

### Scène 2: Het klaslokaal waar de tijd lijkt stil te staan

**Verhaal:** De jongen zit aan zijn bank. De stem van de leerkracht klinkt steeds verder weg en het lokaal wordt stiller. Hij heeft bijna niets opgeschreven en kan zich niet concentreren. De klok tikt opvallend luid. De klas voelt bijna bevroren, alsof hij er niet echt deel van uitmaakt.

**Liminal space:** De tijd lijkt stil te staan. Het contrast tussen de gewone les en zijn stilte maakt zijn onzekerheid zichtbaar.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 2.1 | Bericht | Classmate | Did you get the assignment? | Ja |
| 2.2 | Antwoord | Noah | Yeah, more or less. | Ja |
| 2.3 | Bericht | Classmate | You sure? Your page is still completely blank 😅 | Ja |
| 2.4 | Antwoord | Noah | It'll be fine. | Ja |
| 2.5 | Gedachte | Noah | I heard the explanation, but I can't remember what was said. | Ja |

---

### Scène 3: De eindeloze eetzaal

**Verhaal:** Groepjes leerlingen praten, lachen en eten samen. Toch voelt de zaal leeg: de tafels lijken ver uit elkaar te staan en het gelach klinkt van ver. De jongen kijkt naar de vrienden die hem normaal uitnodigen, blijft even staan en gaat aan een lege tafel zitten. Hij heeft weinig zin om te eten.

**Liminal space:** De eetzaal draait om sociaal contact. Hier zie je het verschil tussen tussen mensen zijn en je toch alleen voelen.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 3.1 | **Wegwijs** | Calendar | 12:05 · Lunch in the cafeteria, across the hallway | Ja |
| 3.2 | Bericht | Lucas | Come sit with us? | Ja |
| 3.3 | Bericht | Lucas | You've been kind of different lately. Is something up? | Ja |
| 3.4 | Antwoord | Noah | Nah, just tired. | Ja |
| 3.5 | Bericht | Lucas | Okay... you know where to find us. | Ja |
| 3.6 | Antwoord | Noah | Yeah, thanks. Another time. | Ja |
| 3.7 | Gedachte | Noah | Even when I'm surrounded by people, I feel alone. | Ja |

---

### Scène 4: Het toilet als een plek om te verdwijnen

**Verhaal:** De jongen sluit de deur van een toilethokje en gaat zitten. Het wordt stiller. Het licht zoemt zacht en de tegels en deuren lijken zich eindeloos te herhalen. Je hoort vooral zijn ademhaling en zijn gsm.

**Liminal space:** Het toilet is een tussenruimte: hij komt er niet tot rust en is er ook niet verbonden met anderen. Hij zit vast in zijn gedachten.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 4.1 | **Wegwijs** | Noah (gedachte) | I need to get away for a bit. The restrooms, next to the cafeteria. | Ja |
| 4.2 | Bericht | Mom | How's school going, sweetie? | Ja |
| 4.3 | Antwoord | Noah | It's okay. Just a long day. | Ja |
| 4.4 | Bericht | Mom | You've been so quiet lately. Is something bothering you? | Ja |
| 4.5 | Gewist | Noah | I don't know what's wrong with me. I'm just tired of everything. | Ja |
| 4.6 | Gedachte | Noah | Maybe I'm just being dramatic. | Ja |

---

### Scène 5: De gang zonder uitgang

**Verhaal:** Na de laatste les komt hij weer in de gang van scène 1. Ze lijkt nog leger. De deuren zijn dicht, de geluiden verdwijnen en de uitgang lijkt ver weg. Lucas begint over voetbal, iets waar de jongen vroeger naar uitkeek. De gang blijft grijs en stil, maar het bericht van zijn vriend klinkt duidelijker dan de andere geluiden van de dag.

**Liminal space:** De gang staat voor vastzitten en niet weten hoe je verder moet. Het eerlijke bericht vormt een kleine opening. Zijn problemen zijn niet weg, maar hij zet een eerste stap naar steun.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 5.1 | **Wegwijs** | Calendar | 15:40 · School's out. Walk past the library to the end of the hallway | Ja |
| 5.2 | Bericht | Lucas | Are you coming to play football later? | Ja |
| 5.3 | Antwoord | Noah | Nah, sorry man, I'm not really up for it right now. | Ja |
| 5.4 | Bericht | Lucas | You always say no these days. We miss you, man. | Ja |
| 5.5 | Gewist | Noah | Just leave me alone | Ja |
| 5.6 | Gedachte | Noah | Maybe I don't have to carry this alone. | Ja |
| 5.7 | Antwoord (**speler drukt op Verzenden**) | Noah | Honestly? I'm not doing too well. I don't really know how to explain it. | Ja |
| 5.8 | Bericht | Lucas | You don't have to explain it all. I'm here for you. | Ja |
| 5.9 | Bericht | Lucas | Want to talk for a bit? | Ja |
| 5.10 | Antwoord | Noah | I don't know if I'll be able to say much. | Ja |
| 5.11 | Bericht | Lucas | That's okay. We can also just sit together for a while. | Ja |

---

## 4. Werking van de berichten

| Onderdeel | Werking in het spel |
|---|---|
| **Eén chat** | Alle berichten staan in één chat met de titel "Messages", in de volgorde waarin ze gebeuren. De speler hoeft niet te wisselen of te bladeren. |
| **Namen** | Elke bubbel toont de naam van de afzender: Mom, Lucas, Classmate, Class group, Calendar en Noah. |
| **Oudere berichten** | Er passen ongeveer 5 tot 7 bubbels op het scherm. Oudere schuiven bovenaan uit beeld; scrollen kan niet. |
| **Typen** | Onderaan de gsm staat een invoerveld waarin de tekst letter voor letter verschijnt, met zachte tikgeluiden. |
| **Wissen** | Korte pauze (twijfel), daarna verdwijnt de tekst letter voor letter. |
| **Versturen** | Het bericht van Noah verschijnt als bubbel rechts, met zijn naam; berichten van anderen staan links. |
| **Wachten op antwoord** | Drie bewegende puntjes met de naam erboven tonen wie er typt. Ze verschijnen als het vorige gsm-bericht al bij hetzelfde gesprek hoorde. |
| **Bediening** | Het typen gebeurt automatisch. Is de gsm dicht, dan gaat hij vanzelf open en blijft hij open tot het typen klaar is. |
| **Belangrijke keuze** | Bij het eerlijke bericht (5.7) drukt de speler zelf op Send: de knop aanraken met de rechterhand, of aanwijzen en trigger of grip. Er is geen tijdslimiet. In de Editor werkt ook de Enter-toets. |
| **Gedachten** | Zwevende ondertitel, los van de gsm (ook 4.1). |
| **Tempo** | Afgesteld op een experience van ongeveer **8 minuten** (14-12). Leestijd = 1,5 s + 0,05 s per teken (minstens 3 s), 1 s rust tussen teksten, sneller typen en wissen; korte pauzes tussen de scènes (3 s voor een wegwijs, 1,5 s na aankomst) en een kortere intro. Gesprekken duren ongeveer: scène 0 0,8 min, scène 1 0,5 min, scène 2 0,6 min, scène 3 0,7 min, scène 4 0,7 min, scène 5 1,3 min; samen met wandelen, menu, intro en eindscherm ~8 min. Voice-overs bepalen de ondergrens van hun tekst. Instelbaar in de Inspector: `Systems/GSM_HUD` > Notification Manager (binnen een gesprek) en `Systems/SchoolDay` (pauzes tussen de scènes). |
| **Emoji** | Het lettertype heeft geen emoji; ❤️, 😂 en 😅 komen uit Twemoji (CC-BY 4.0, vermelding in `README.md`). Een nieuwe emoji moet worden toegevoegd in `VRSchoolEmojiSetup.cs` en `EmojiText.cs`. |

De kern van het verhaal: de jongen verstopt zich achter korte antwoorden en wist wat hij echt wil zeggen, tot hij in scène 5 eerlijk is.

---

## 5. Sfeer

De effecten veranderen **geleidelijk**. Het mag geen horrorervaring worden: het doel is de innerlijke beleving van de jongen tonen, niet de speler bang maken.

- **Kleur en licht:** grijs, blauwachtig en weinig verzadigd; koude tl-verlichting; weinig warme of gezellige details; de omgeving wordt steeds leger en afstandelijker.
- **Ruimte:** lange gangen die eindeloos lijken, lege lokalen, herhalende deuren, tafels ver uit elkaar, bekende plaatsen die onwerkelijk aanvoelen.
- **Geluid:** weerklinkende voetstappen, een luid tikkende klok, stemmen die gedempt worden, gelach ver weg, zoemende lampen, het trillen van de gsm.

---

## 6. Interactie

De speler beleeft de dag vanuit de jongen. Mogelijke interacties:

- de gsm openen en berichten lezen,
- zien hoe de jongen een bericht typt en weer wist,
- proberen de aandacht bij de les te houden,
- in de eetzaal alleen gaan zitten,
- op het einde zelf het eerlijke bericht versturen.

**Nu in het spel:**

- Scène 0 start vanzelf na de zwarte intro (met de Engelse quotes). De voordeur blijft vrij.
- Scène 1 start wanneer de voordeur achter de speler dichtslaat. Wie vroeg binnengaat, krijgt eerst de rest van scène 0; de wegwijs 0.11 vervalt dan.
- Scène 2 tot 5 starten bij het **binnenkomen** van de ruimte (lokaal A, refter, toiletten en voor scène 5 de **ingang van de eindeloze gang**, oostwaarts voorbij het einde van de hoofdgang). Er zijn geen vaste verblijfstijden meer.
- Zodra de speler in scène 5 de eindeloze gang binnenkomt, gaan de deuren langs de hoofdgang dicht en op slot (ook de toiletdeur en de dubbele deur naar de ingang) en komt de mist in de gang dichterbij. De speler is dan voorbij alle lokalen en kan niet opgesloten raken. Staat de speler daar al wanneer scène 5 aan de beurt is, dan gebeurt dit meteen na de wegwijs.
- Weggaan is geen trigger: een begonnen gesprek loopt gewoon af.
- Na het gesprek en een rustige pauze verschijnt de volgende wegwijs.
- Alleen de ruimte van de huidige scène telt. Een volgende ruimte te vroeg binnengaan slaat niets over. Staat de speler er al wanneer die scène aan de beurt is, dan begint ze daar na de wegwijs.
- Elke wegwijs komt na 30 s terug als gedachte zolang de speler er nog niet is (ook 0.11 buiten). Een agenda-wegwijs komt terug zonder tijdstip, bv. "Class in Room A: turn left in the hallway"; er komt geen extra bubbel in de chat. Instelbaar met `thoughtReminder` op `Systems/SchoolDay`.
- **Deur-tutorial:** zolang de speler nog geen deur geopend heeft, verschijnt bij een gesloten deur waar hij even voor blijft staan: "Squeeze the GRIP button to open the door" (`DoorHint`, zet zichzelf in de scene). Na de eerste geopende deur verdwijnt de hint voorgoed. Deuren en voorwerpen werken met de **grip**-knop (XRI select), niet met de trigger; de graffiti met de besturing zegt nu ook "squeeze grip: open doors + grab".
- Gaan zitten en de aandacht bij de les houden zijn nog niet gebouwd.

---

## 7. Affiches

Affiche 1 en affiche 5 hangen in de gang, in het Engels. De andere zijn nog niet in het spel. Hieronder staat de oorspronkelijke Nederlandse tekst.

### Affiche 1: De lege schoolgang
*Thema: vermoeidheid en een gebrek aan energie*

**VERMOEIDHEID IS MEER DAN GEWOON MOE ZIJN**
Bij depressie voel je je vaak uitgeput, zelfs na een goede nacht.

- Je hebt minder energie, zelfs voor kleine dingen.
- Je hoofd voelt zwaar en je motivatie is laag.
- Zelfs leuke dingen kosten veel moeite.

*Het is niet luiheid. Het is een symptoom.*
**Kijk verder dan wat je ziet.**

### Affiche 2: Het klaslokaal
*Thema: concentratieproblemen en onzekerheid*

**HET IS OKÉ ALS JE JE NIET KUNT CONCENTREREN**
Bij een depressie is het moeilijker om je aandacht erbij te houden, zelfs als je het echt probeert.

- Je gedachten dwalen af, zelfs in een stille omgeving.
- De woorden blijven niet hangen, ook al luister je.
- Het is geen luiheid, maar een symptoom.

*Je doet je best. En dat is genoeg.*

### Affiche 3: De eetzaal
*Thema: sociale terugtrekking en eenzaamheid*

**JE KUNT TUSSEN MENSEN ZITTEN EN TOCH ALLEEN ZIJN**
Bij depressie voel je je vaak niet verbonden, zelfs als je omringd bent door anderen.

- Je trekt je terug, ook al wil je misschien wel contact.
- Je voelt je anders, alsof je er niet echt meer bij bent.
- Het is geen keuze, maar een symptoom.

*Eenzaamheid voelt anders dan alleen zijn.*
**Je bent niet de enige.**

### Affiche 4: Het toilet
*Thema: negatieve gedachten en somberheid*

**NEGATIEVE GEDACHTEN ZIJN NIET DE WAARHEID**
Bij een depressie kunnen je gedachten donker en overweldigend zijn. Het voelt alsof er geen uitweg is, maar dat is niet zo.

- Je twijfelt aan jezelf, ook als er geen reden is.
- Je piekert veel en ziet snel het negatieve.
- Het is niet jouw schuld.

*Je gedachten zijn geen feiten. Je bent meer dan je denkt.*
**Praat erover.**

### Affiche 5: De gang zonder uitgang
*Thema: verlies van interesse en motivatie*

**JE HEBT NERGENS MEER ZIN IN**
Bij depressie verlies je vaak interesse in dingen die je vroeger leuk vond, zelfs in school, vrienden of hobby's.

- Dingen die je vroeger leuk vond, voelen nu leeg.
- Je hebt moeite om motivatie te vinden.
- Dat betekent niet dat je zwak bent.

*Het is oké om het moeilijk te hebben. Hulp zoeken is een teken van kracht.*

---

## 8. Reservegedachten

Uit de twee scenarioversies. Ze staan niet in de tabellen hierboven, maar zijn bewaard om later te kiezen.

| Scène | Gedachten |
|---|---|
| 1 | Hoe ga ik deze hele dag volhouden? / Waarom kost alles mij tegenwoordig zoveel moeite? / Ik wou dat ik gewoon even kon verdwijnen. |
| 2 | Waarom lukt het mij niet om mij gewoon te concentreren? / Straks merkt iedereen dat ik niet mee ben. / Wat heeft de leerkracht net gezegd? / Ik probeer het echt, maar het lukt gewoon niet. / Iedereen lijkt vooruit te gaan, behalve ik. / Wat als ik alles verpest? |
| 3 | Ik wil eigenlijk bij hen zitten, maar ik heb geen energie om te praten. / Wat moet ik zeggen als ze vragen wat er met mij is? / Ik wil niet alleen zijn, maar ik heb ook geen energie om met iemand te praten. / Waarom voelt alles zo ver weg? / Misschien merkt niemand dat het niet goed met mij gaat. / Ik mis hoe ik vroeger was. |
| 4 | Iedereen denkt dat alles goed gaat. / Ik weet zelf niet eens hoe ik moet uitleggen wat ik voel. / Ik weet zelf niet wat er met mij aan de hand is. / Waarom voel ik mij zo, terwijl er eigenlijk niets bijzonders gebeurd is? / Ik ben het beu om te doen alsof alles goed gaat. |
| 5 | Vroeger keek ik hiernaar uit. / Nu heb ik nergens zin in. / Ik herken mezelf soms niet meer. / Hoelang ga ik mij nog zo voelen? / Ik wil dat iemand begrijpt dat het niet goed gaat, maar ik weet niet hoe ik het moet uitleggen. |

---

## 9. Open punten

- [x] **Gedachten:** zwevende ondertitel, los van de gsm. Voice-over is niet toegevoegd.
- [x] **Emoji:** een kleine TMP sprite-asset uit Twemoji (`Assets/_Project/UI/Emoji/`).
- [x] **Wegwijs:** scène 0 heeft er nu een (0.11). De volgende aanwijzing komt na het gesprek en een rustige pauze.
- [x] **Naambordjes:** de bordjes boven de deuren zijn vertaald (Office, Room A, Room B, Staff room, Cafeteria, Restrooms, Library, Computer lab).
- [x] **Toiletdeur op slot:** de gang gaat pas op slot wanneer de speler in scène 5 de eindeloze gang binnenkomt, niet meer na de toiletstap.
- [x] **Wegwijs 5.1:** aangepast naar "School's out. Walk past the library to the end of the hallway".
- [x] **Wegwijs met richting:** alle wegwijzers zeggen nu waar de ruimte ligt (feedback 14-12: "duidelijker waar je naartoe moet").
- [x] **Deurknop:** de graffiti noemde de trigger, maar deuren werken met de grip-knop; graffiti aangepast + deur-hint (feedback 14-12).
- [x] **Nederlandse tekst in de omgeving:** nagekeken op 14-12: het infoscherm ("Room A", "Cafeteria"), affiche 1 en 5 en de krabbels in de toiletten zijn Engels, net als de berichten en de naambordjes.
- [x] **Leesbaarheid en tempo (feedback 14-12):** tekst scherper, geen wazigheid door scherptediepte, trager leestempo (Sam). Nagekeken in de simulator: gedachten, gsm-bubbels, naambordjes en infoscherm zijn leesbaar; de teksten zijn kort genoeg, inkorten is niet nodig. Daarna is het tempo versneld naar een experience van ~8 minuten (zie Tempo in sectie 4).
- [ ] **Schoolbel (0.1):** er is nog geen geluid; nu een stille pauze.
- [ ] **Projectconcept:** [projectconcept_vr_experience_depressie.md](projectconcept_vr_experience_depressie.md) beschrijft een ander verloop (veranderend doolhof, zwarte ruimte, lichtpunten, eindquote). Dat is hier niet samengevoegd. Beslissen of en hoe het bij deze schooldag past.
