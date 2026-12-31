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

**Lucas** is de vriend. Zo heet hij in het spel; in het scenario staat "Vriend". In het spel heten de andere afzenders **Mom** (mama), **Classmate** (klasgenoot), **Class group** (klasgroep), **Group project** (groepswerk), **Student support** (leerlingenbegeleiding), **Teacher** (de leerkracht, bewust zonder naam: geen verwijzing naar echte personen) en **Calendar** (agenda).

---

## 2. Overzicht van de dag

Sinds 31-12 loopt de dag langs **alle lokalen** van de school (feedback na de test: sommige kamers werden niet gebruikt). De nieuwe scènes (1b, 2b, 2c, 4b, 4c) zijn kort en tonen elk één symptoom. Telkens probeert iemand anders tot Noah door te dringen (de school, de groep, de leerkracht), en telkens houdt hij af, tot het eerlijke bericht aan Lucas in scène 5.

| Scène | Plaats | Wat willen we tonen | Wegwijs |
|---|---|---|---|
| 0 | Schoolpoort | Opzien tegen de schooldag | 08:25 · School starts soon. Go in through the front doors |
| 1 | Schoolgang | Vermoeidheid, gebrek aan energie | geen (start als de voordeur dichtslaat) |
| 1b | Kantoor (Office) | Schoolverzuim; hulp vermijden | 08:27 · Report yesterday's absence at the office first: turn left, the last door on the left |
| 2 | Klaslokaal A | Concentratieproblemen, minder zelfvertrouwen | 08:30 · Class in Room A, next to the office |
| 2b | Computerlokaal | Zich een last voelen, zich terugtrekken | 10:15 · IT class in the computer lab: turn right in the hallway, the last door on the left |
| 2c | Bibliotheek | Piekeren, zich vergelijken met anderen | 11:20 · Free period. Study in the library, next to the computer lab |
| 3 | Eetzaal (refter) | Sociale terugtrekking, eenzaamheid | 12:05 · Lunch break. Get a drink at the vending machine, next to the cafeteria |
| 4 | Toilet | Somberheid, moeite om gevoelens te uiten | "I need to get away for a bit. The restrooms, next to the cafeteria." |
| 4b | Klaslokaal B | Faalangst, een leeg hoofd | 13:15 · Math test in Room B, across from the library |
| 4c | Leraarskamer (Staff room) | Schuld, waardeloosheid; ook bij volwassenen doen alsof | 15:05 · Your teacher wants to see you in the staff room, next to Room B |
| 5 | Schoolgang | Verlies van interesse; eerste stap naar steun | 15:40 · School's out. Walk to the end of the hallway, on the right |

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

---

### Scène 1b: Het kantoor

**Verhaal:** Noah was gisteren weer thuis. Hij moet zijn afwezigheid eerst melden op het kantoor, op de schoollaptop. Het kantoor is leeg. Op zijn gsm komt een bericht van de leerlingenbegeleiding: de deur staat altijd open. Hij typt een vraag en wist die weer.

**Liminal space:** Het kantoor is de plek waar hulp zit, maar er is niemand. De drempel om te vragen is groter dan de deur.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 1b.1 | **Wegwijs** | Calendar | 08:27 · Report yesterday's absence at the office first: turn left, the last door on the left | Ja |
| 1b.2 | Gedachte | Noah | Absent again yesterday. I told them I was sick. | Ja |
| 1b.3 | Gedachte | Noah | I wasn't really sick. I just couldn't get out of bed. | Ja |
| 1b.4 | Bericht | Student support | Feeling stuck lately? You can always drop by the office or send us a message. Our door is open. | Ja |
| 1b.5 | Gewist | Noah | Can I come by sometime? | Ja |
| 1b.6 | Gedachte | Noah | Not today. | Ja |

### Scène 2: Het klaslokaal waar de tijd lijkt stil te staan

Wegwijs (1.6, Calendar): **08:30 · Class in Room A, next to the office**. Lokaal A ligt naast het kantoor.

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

### Scène 2b: Het computerlokaal

**Verhaal:** Informatica. De anderen werken aan een groepswerk. Ze hebben de taken die ochtend al verdeeld, zonder hem. Hij krijgt de laatste slide. Hij zegt dat het geen probleem is.

**Liminal space:** Een lokaal vol schermen en stoelen, maar Noah hoort er niet echt bij: de groep loopt gewoon door zonder hem.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 2b.1 | **Wegwijs** | Calendar | 10:15 · IT class in the computer lab: turn right in the hallway, the last door on the left | Ja |
| 2b.2 | Bericht | Group project | We split up the tasks this morning. Noah, can you do the last slide? | Ja |
| 2b.3 | Antwoord | Noah | Sure, no problem. | Ja |
| 2b.4 | Bericht | Group project | Great, thanks! Deadline is Friday. | Ja |
| 2b.5 | Gedachte | Noah | They didn't even wait for me. | Ja |
| 2b.6 | Gedachte | Noah | Maybe it's easier for everyone without me. | Ja |

---

### Scène 2c: De bibliotheek

**Verhaal:** Een studie-uur in de bibliotheek. Iedereen lijkt geconcentreerd, Noah leest dezelfde zin keer op keer. Hier liggen ook de gedachtenboeken: wie er een vastpakt, leest een gedachte (`LibraryBookThought`). Daar is geen gesprek voor nodig, de scène bestaat uit gedachten.

**Liminal space:** Een stille ruimte waar je je hoofd niet stil krijgt.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 2c.1 | **Wegwijs** | Calendar | 11:20 · Free period. Study in the library, next to the computer lab | Ja |
| 2c.2 | Gedachte | Noah | The words just slide past me. | Ja |
| 2c.3 | Gedachte | Noah | Everyone here seems so focused. Why can't I be? | Ja |
| 2c.4 | Gedachte | Noah | My head is too full of things I can't even name. | Ja |

---

### Scène 3: De eindeloze eetzaal

**Verhaal:** Groepjes leerlingen praten, lachen en eten samen. Toch voelt de zaal leeg: de tafels lijken ver uit elkaar te staan en het gelach klinkt van ver. De jongen kijkt naar de vrienden die hem normaal uitnodigen, blijft even staan en gaat aan een lege tafel zitten. Hij heeft weinig zin om te eten.

**Liminal space:** De eetzaal draait om sociaal contact. Hier zie je het verschil tussen tussen mensen zijn en je toch alleen voelen.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 3.1 | **Wegwijs** | Calendar | 12:05 · Lunch break. Get a drink at the vending machine, next to the cafeteria | Ja |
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
| 4.7 | Gedachte (spiegel) | Noah | Sometimes I don't even recognize myself anymore. | Ja |

**Spiegelmoment (4.7):** in de spiegels boven de lavabo's zie je jezelf: de jongen met de kap, met dezelfde houding en bewegingen als jij (`PlayerMirrorReflection`). Kijk je van dichtbij een paar seconden in de spiegel, dan komt één keer de gedachte 4.7 (`MirrorMoment`). Die wacht tot er geen gesprek loopt, en ze hoort niet bij een vaste stap: wie de spiegel overslaat, mist niets van de flow. De tekst komt uit de reservegedachten (sectie 8).

---

### Scène 4b: Klaslokaal B, de toets

**Verhaal:** Na de middag een wiskundetoets in lokaal B. Een klasgenoot wenst hem succes. Hij heeft wel geprobeerd te studeren, maar keek alleen naar de bladzijden. Nu is zijn hoofd leeg, terwijl de anderen al schrijven. De klok tikt luid.

**Liminal space:** Hetzelfde soort lokaal als die ochtend, maar nu staat de tijd niet stil: ze loopt weg.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 4b.1 | **Wegwijs** | Calendar | 13:15 · Math test in Room B, across from the library | Ja |
| 4b.2 | Bericht | Classmate | Good luck on the test! Did you study? | Ja |
| 4b.3 | Antwoord | Noah | A bit. | Ja |
| 4b.4 | Gewist | Noah | I tried. I just stared at the pages for hours. | Ja |
| 4b.5 | Gedachte | Noah | My mind just goes blank. | Ja |
| 4b.6 | Gedachte | Noah | Everyone else is already writing. | Ja |

---

### Scène 4c: De leraarskamer

**Verhaal:** Zijn leerkracht wil hem na de les spreken. In de leraarskamer is niemand. Even later stuurt de leerkracht een bericht: zijn punten zijn sterk gedaald, is alles oké? Noah belooft beter zijn best te doen en wist wat hij echt denkt.

**Liminal space:** Een kamer voor volwassenen, leeg. Ook tegen wie hem wil helpen, doet hij alsof.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 4c.1 | **Wegwijs** | Calendar | 15:05 · Your teacher wants to see you in the staff room, next to Room B | Ja |
| 4c.2 | Gedachte | Noah | Nobody here. | Ja |
| 4c.3 | Bericht | Teacher | Sorry Noah, I had to leave early. Your grades have dropped a lot lately. Is everything okay? | Ja |
| 4c.4 | Antwoord | Noah | Yes, everything's fine. I'll try harder. | Ja |
| 4c.5 | Gewist | Noah | I am trying. It's just never enough. | Ja |
| 4c.6 | Bericht | Teacher | If you ever want to talk, my door is open. Really. | Ja |
| 4c.7 | Gedachte | Noah | Why does everyone keep asking? And why can't I just answer? | Ja |

---

### Scène 5: De gang zonder uitgang

**Verhaal:** Na de laatste les komt hij weer in de gang van scène 1. Ze lijkt nog leger. De deuren zijn dicht, de geluiden verdwijnen en de uitgang lijkt ver weg. Lucas begint over voetbal, iets waar de jongen vroeger naar uitkeek. De gang blijft grijs en stil, maar het bericht van zijn vriend klinkt duidelijker dan de andere geluiden van de dag.

**Liminal space:** De gang staat voor vastzitten en niet weten hoe je verder moet. Het eerlijke bericht vormt een kleine opening. Zijn problemen zijn niet weg, maar hij zet een eerste stap naar steun.

| # | Type | Van | Tekst | In spel |
|---|---|---|---|---|
| 5.1 | **Wegwijs** | Calendar | 15:40 · School's out. Walk to the end of the hallway, on the right | Ja |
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

## 3b. Een doel in elke kamer

Sinds 31-12 heeft elke plek een doel: iets oppakken of gebruiken. Zo weet de speler in elke kamer wat hij moet doen, en wordt elk mechanic van de game gebruikt in het verhaal. Elk doel begint met een gedachte van Noah (wat hij wil doen). Daarna volgen:
- een **control hint** op leesafstand, bv. "Take a pen: squeeze **GRIP**";
- de **stippenlijn** naar het voorwerp (eerst naar de deur van de kamer, dan tot bij het voorwerp);
- een **marker**: het voorwerp licht zacht pulserend op en erboven zweeft een klein ruitje met een zwak licht (`ObjectiveGuide`).

Pas als het doel gehaald is, gaat het verhaal verder. Ingesteld door `VRSchoolDayBuilder` (menu "Schooldag bijwerken in de open scene"): het voorwerp van de juiste soort, in de juiste kamer, het dichtst bij de deur.

| Plek | Gedachte (doel) | Wat de speler doet | Mechanic | Daarna |
|---|---|---|---|---|
| Schoolpoort | (hint) Look at the CONTROLS on the wall next to the front door | 2,5 s naar de tutorialmuur kijken, van dichtbij (max. 4,5 m) | kijken | de wegwijs naar de voordeur |
| Gang (na het gesprek) | My books are still in my locker. | de locker openen | kleine deur (grip) | "Empty. I forgot them at home again." |
| Kantoor | I have to report it on the school laptop. | de laptop vastpakken en openklappen met de **trigger** | grijpen + trigger | de gedachten en het bericht van Student support |
| Lokaal A | I should at least try to take some notes. | een pen pakken | grijpen | "Your page is still completely blank" |
| Computerlokaal | Let's see what the group has done so far. | een computer aanzetten | scherm (grip) | het groepswerk zonder hem |
| Bibliotheek | Maybe reading something will help me focus. | een boek pakken | gedachtenboek | het boek toont een gedachte |
| Automaat (voor de eetzaal) | Mom said to eat something. A drink will have to do. | op de gele knop drukken en het flesje uit de bak pakken | knop + klep + grijpen | "Now find a seat in the cafeteria." |
| Toiletten | Some cold water on my face. Just breathe. | de kraan openzetten | knop (grip) | het gesprek met mama, daarna de spiegel |
| Lokaal B | I'll need a calculator for this. | een rekenmachine pakken | grijpen | de toets |
| Leraarskamer | Nobody here. / There's a note on the table. It has my name on it. | het briefje van de leerkracht pakken | grijpen | het bericht van de leerkracht |
| Eindeloze gang | (bestaand) | op **Send** drukken | gsm-knop | het einde |

De rest van de interacties (zeep, handdroger, doortrekken, drinkfontein, kasten, microgolf, vitrine, stoelen ...) blijft vrij om te proberen, maar is geen doel.

---

## 4. Werking van de berichten

| Onderdeel | Werking in het spel |
|---|---|
| **Eén chat** | Alle berichten staan in één chat met de titel "Messages", in de volgorde waarin ze gebeuren. De speler hoeft niet te wisselen of te bladeren. |
| **Namen** | Elke bubbel toont de naam van de afzender: Mom, Lucas, Classmate, Class group, Group project, Student support, Teacher, Calendar en Noah. |
| **Oudere berichten** | Er passen ongeveer 5 tot 7 bubbels op het scherm. Oudere schuiven bovenaan uit beeld; scrollen kan niet. |
| **Typen** | Onderaan de gsm staat een invoerveld waarin de tekst letter voor letter verschijnt, met zachte tikgeluiden. |
| **Wissen** | Korte pauze (twijfel), daarna verdwijnt de tekst letter voor letter. |
| **Versturen** | Het bericht van Noah verschijnt als bubbel rechts, met zijn naam; berichten van anderen staan links. |
| **Wachten op antwoord** | Drie bewegende puntjes met de naam erboven tonen wie er typt. Ze verschijnen als het vorige gsm-bericht al bij hetzelfde gesprek hoorde. |
| **Bediening** | Het typen gebeurt automatisch. Is de gsm dicht, dan gaat hij vanzelf open en blijft hij open tot het typen klaar is. |
| **Belangrijke keuze** | Bij het eerlijke bericht (5.7) drukt de speler zelf op Send: de knop aanraken met de rechterhand, of aanwijzen en trigger of grip. Er is geen tijdslimiet. In de Editor werkt ook de Enter-toets. |
| **Gedachten** | Zwevende ondertitel, los van de gsm (ook 4.1). |
| **Tempo** | Sinds 31-12, met alle lokalen in de route en een doel in elke kamer, duurt een volledige run ongeveer **13 minuten** (de vijf nieuwe scènes zijn kort: samen ~2 minuten gesprek en ~1,5 minuut wandelen). Daarvoor was het afgesteld op een experience van ongeveer **8 minuten** (14-12). Leestijd = 1,5 s + 0,05 s per teken (minstens 3 s), 1 s rust tussen teksten, sneller typen en wissen; korte pauzes tussen de scènes (3 s voor een wegwijs, 1,5 s na aankomst) en een kortere intro. Gesprekken duren ongeveer: scène 0 0,8 min, scène 1 0,5 min, scène 2 0,6 min, scène 3 0,7 min, scène 4 0,7 min, scène 5 1,3 min; samen met wandelen, menu, intro en eindscherm ~8 min. Voice-overs bepalen de ondergrens van hun tekst. Instelbaar in de Inspector: `Systems/GSM_HUD` > Notification Manager (binnen een gesprek) en `Systems/SchoolDay` (pauzes tussen de scènes). |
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
- Scène 1b tot 5 starten bij het **binnenkomen** van de ruimte (kantoor, lokaal A, computerlokaal, bibliotheek, refter, toiletten, lokaal B, leraarskamer en voor scène 5 de **ingang van de eindeloze gang**, oostwaarts voorbij het einde van de hoofdgang). Er zijn geen vaste verblijfstijden meer. Elke ruimte heeft een gebied `Area_*` onder `Systems/SchoolDay/Areas`; het menu **VR School/Schooldag bijwerken in de open scene** zet de stappen en gebieden in Main.
- Zodra de speler in scène 5 de eindeloze gang binnenkomt, gaan de deuren langs de hoofdgang dicht en op slot (ook de toiletdeur en de dubbele deur naar de ingang) en komt de mist in de gang dichterbij. De speler is dan voorbij alle lokalen en kan niet opgesloten raken. Staat de speler daar al wanneer scène 5 aan de beurt is, dan gebeurt dit meteen na de wegwijs.
- Weggaan is geen trigger: een begonnen gesprek loopt gewoon af.
- Na het gesprek en een rustige pauze verschijnt de volgende wegwijs.
- Alleen de ruimte van de huidige scène telt. Een volgende ruimte te vroeg binnengaan slaat niets over. Staat de speler er al wanneer die scène aan de beurt is, dan begint ze daar na de wegwijs.
- Elke wegwijs komt na 30 s terug als gedachte zolang de speler er nog niet is (ook 0.11 buiten). Een agenda-wegwijs komt terug zonder tijdstip, bv. "Class in Room A: turn left in the hallway"; er komt geen extra bubbel in de chat. Instelbaar met `thoughtReminder` op `Systems/SchoolDay`.
- **Tutorial aan de schoolpoort (sinds 31-12 in de flow):** meteen na de intro is de tutorialmuur het eerste doel: de stippenlijn en een marker leiden ernaartoe en de speler moet er van dichtbij naar kijken; pas daarna komt de wegwijs naar de voordeur. De muur zegt nu welke stick en welke knop: "LEFT stick: walk", "RIGHT stick: turn / teleport", "squeeze GRIP: open doors + grab", "pull TRIGGER: use what you hold", "press X for your phone". De eerste keer dat de gsm opengaat, verschijnt "Press X to open or close your phone".
- **Pauzemenu (31-12):** de Menu-knop van de linkercontroller (Escape in de Editor) opent op elk moment Resume, Restart en Quit. Restart brengt je terug naar het startscherm voor een nieuwe speler; tijd, geluid en lopen staan stil zolang het menu open is. Het eindscherm heeft Play again en Quit. Lopen en draaien staan pas aan als het zwarte intro na Start voorbij is.
- **Leesafstand (31-12):** alle zwevende tekst (de tekst na Start, de gedachten, de meldingen, de hints) staat minstens 1,8 m ver en schaalt mee, zodat ze even groot in beeld blijft maar de ogen niet op 0,5 tot 1,1 m hoeven scherp te stellen (`ReadingComfort`). De gsm in de hand valt hier niet onder.
- **Tutorial aan de schoolpoort (oorspronkelijke volgorde):** de knophints van de XR-template op de controllers staan uit: ze wezen naar verborgen controllermodellen achter de handen van het personage en hadden labels die niet bij dit spel passen. De uitleg zit nu in de wereld en op het moment zelf: (1) blijft de speler na de intro 6 s staan, dan verschijnt "Push the LEFT STICK to walk" (`MoveHint`), weg zodra hij 1,2 m gelopen of geteleporteerd is; (2) de graffiti naast de voordeur legt lopen, grijpen en de gsm (X) uit; (3) de deurhint bij de eerste gesloten deur; daarna "Your turn: press Send" op de gsm. Beide hints gebruiken hetzelfde bord als de gedachte-ondertitel (`HintPanel`).
- **Deur-tutorial:** zolang de speler nog geen deur geopend heeft, verschijnt bij een gesloten deur waar hij even voor blijft staan: "Squeeze the GRIP button to open the door" (`DoorHint`, zet zichzelf in de scene). Na de eerste geopende deur verdwijnt de hint voorgoed. Deuren en voorwerpen werken met de **grip**-knop (XRI select), niet met de trigger; de graffiti met de besturing zegt nu ook "squeeze grip: open doors + grab".
- **Zitten:** weggehaald op 30-12 (`ChairSit`). De experience speel je rechtop.

---

## 7. Posters van Hind

Sinds 27-12 hangen de 10 posters van Hind in de school. Ze vervangen de vijf oude affiches. De ontwerpen zitten in `docs/posters/`. `blender/tools/prepare_posters.py` maakt er textures op A1-formaat van, met een smalle papieren rand in plaats van uitrekken. `VRSchoolPosters` hangt ze in de posterkaders.

**Waarom posters:** Noah zegt de hele dag niet hoe het met hem gaat. De posters zeggen het wel, tegen hem en tegen de speler. Ze praten de speler niets aan. Ze staan in de school zoals een preventiecampagne, en elke poster hangt waar zijn boodschap past bij wat Noah op dat moment meemaakt. De gsm en de gedachten tonen wat hij voelt. De posters tonen wat iemand hem zou willen zeggen.

| Poster | Titel | Waar | Scène | Waarom daar |
|---|---|---|---|---|
| 1 | Even small steps move you forward | Instapgang, links | 1 | Noah is net binnen. Opstaan en naar school gaan kostte hem al veel energie, en dat is ook een stap. |
| 3 | You don't have to be strong every day | Instapgang, rechts | 1 | Tegenover poster 1. Hij doet sterk tegen zijn moeder en vrienden, maar dat hoeft niet elke dag. |
| 7 | It's okay to ask for help | Hoofdgang, links van de vitrine | 1 tot 5 | Recht voor je als je de hoofdgang inkomt, en je loopt er de hele dag langs. De kern van de ervaring: praten met een vriend, ouder, leerkracht of hulpverlener. |
| 9 | Support can make a difference | Hoofdgang, rechts van de vitrine | 1 tot 5 | Hoort bij poster 7: steun van anderen helpt. Lucas en mama proberen dat, Noah houdt hen af. |
| 2 | Everyone moves at their own pace | Klaslokaal, achterwand | 2 | Noah kan zich niet concentreren en voelt zich achter op de anderen. |
| 10 | It's okay to take things slow | Klaslokaal, achterwand | 2 | Naast poster 2: herstel gaat traag, en dat mag. |
| 5 | You don't have to hide your sadness behind a smile | Refter | 3 | Tegen Lucas zegt Noah "Nah, just tired." Hij verbergt hoe hij zich voelt, ook tussen vrienden. |
| 4 | You are not what you feel | Toiletten, naast de deur | 4 | Na "Maybe I'm just being dramatic." Je ziet hem bij het buitengaan: zijn gevoelens bepalen niet wie hij is. |
| 8 | Progress doesn't always look big | Bibliotheek, zuidmuur | 2c | Bij de gedachtenboeken, tijdens het studie-uur: ook kleine dingen zijn vooruitgang. |
| 6 | Recovery is not a straight line | Einde van de hoofdgang | 5 | De laatste poster voor de eindeloze gang: herstel gaat met ups en downs, en een slechte dag is geen terugval naar af. |

**WC-deuren:** de gewone schoolkrabbels blijven ("J + E", "4B was here", "pls flush" ...). In één vrij hokje staat "how are you really doing?" met daaronder twee antwoorden in een ander handschrift: "honestly? not great" en "same. talk to someone, it helps <3". Wie er zit, ziet dat andere leerlingen hetzelfde voelen en dat praten helpt. Dat sluit aan bij poster 4 naast de deur en bij poster 7 in de gang. De teksten staan in `VRSchoolToiletsBuilder` (Scribbles, Question, Replies).

De oude affiches (vermoeidheid, concentratie, eenzaamheid, negatieve gedachten, motivatie) staan nog in [Mixed Reality - Ideeën](<Mixed Reality - Ideeën.md>).

---

## 8. Reservegedachten

Uit de twee scenarioversies. Ze staan niet in de tabellen hierboven, maar zijn bewaard om later te kiezen.

| Scène | Gedachten |
|---|---|
| 1 | Hoe ga ik deze hele dag volhouden? / Waarom kost alles mij tegenwoordig zoveel moeite? / Ik wou dat ik gewoon even kon verdwijnen. |
| 2 | Waarom lukt het mij niet om mij gewoon te concentreren? / Straks merkt iedereen dat ik niet mee ben. / Wat heeft de leerkracht net gezegd? / Ik probeer het echt, maar het lukt gewoon niet. / Iedereen lijkt vooruit te gaan, behalve ik. / Wat als ik alles verpest? |
| 3 | Ik wil eigenlijk bij hen zitten, maar ik heb geen energie om te praten. / Wat moet ik zeggen als ze vragen wat er met mij is? / Ik wil niet alleen zijn, maar ik heb ook geen energie om met iemand te praten. / Waarom voelt alles zo ver weg? / Misschien merkt niemand dat het niet goed met mij gaat. / Ik mis hoe ik vroeger was. |
| 4 | Iedereen denkt dat alles goed gaat. / Ik weet zelf niet eens hoe ik moet uitleggen wat ik voel. / Ik weet zelf niet wat er met mij aan de hand is. / Waarom voel ik mij zo, terwijl er eigenlijk niets bijzonders gebeurd is? / Ik ben het beu om te doen alsof alles goed gaat. |
| 5 | Vroeger keek ik hiernaar uit. / Nu heb ik nergens zin in. / Ik herken mezelf soms niet meer. *(gebruikt als 4.7, spiegel)* / Hoelang ga ik mij nog zo voelen? / Ik wil dat iemand begrijpt dat het niet goed gaat, maar ik weet niet hoe ik het moet uitleggen. |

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
- [x] **Posters van Hind (feedback 14-12):** de 10 nieuwe posters hangen in de school, de oude affiches zijn weg. Plaats en verhaalcontext staan in sectie 7.
- [x] **WC-deuren (feedback 14-12):** teksten herbekeken. De krabbels blijven gewone schoolkrabbels, en de vraag in één hokje heeft nu twee antwoorden (sectie 7).
- [x] **Spiegelmoment (feedback 14-12):** je reflectie in de toiletspiegels en gedachte 4.7 (scène 4).
- [x] **Alle lokalen in het verhaal (31-12):** kantoor (1b), computerlokaal (2b), bibliotheek (2c), lokaal B (4b) en leraarskamer (4c) zijn scènes met een wegwijs op de gsm, de stippenlijn en een kort gesprek. Wegwijzers 1.6, 3.1 en 5.1 volgen de nieuwe route. De audio reageert op de naam van de stap, niet meer op het nummer.
- [x] **Schoolbel (0.1):** zit in `SchoolAudioDirector` (opgenomen of gesynthetiseerde bel).
- [x] **Een doel in elke kamer (31-12):** zie sectie 3b; elk mechanic wordt gebruikt.
- [x] **Projectconcept:** het oorspronkelijke verloop (veranderend doolhof, zwarte ruimte, lichtpunten, eindquote) is vervangen door deze schooldag. De kern blijft: een lege school als liminal space, de omslag aan de voordeur, en een hoopvol einde, met de steun van anderen als lichtpunt en de boodschap op het eindscherm.
