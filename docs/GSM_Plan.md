# GSM-notificatiesysteem: plan en status

Doel: een mooie, realistische 3D-gsm (Blender) die de speler met **X** (linker controller) kan tonen of verbergen,
met een chat-UI op het scherm. In `Main.unity` komen de berichten van de schooldag (`SchoolDay`).

## Wat is er verbeterd? (voor / na)

![Preview van het nieuwe gsm-model](img/gsm_model_preview.png)

*Render van `SM_Prop_Gsm` in Blender (achterkant met cameramodule, titanium frame, USB-C en luidsprekergaatjes).*

| Onderdeel | Eerste versie | Nieuwe versie |
|---|---|---|
| Uiterlijk | Plat canvas + paneel zonder gsm | Realistisch 3D-model (7,15 x 14,95 x 0,78 cm, ca. 3,3k tris) met frame, glazen achterkant, 3 lenzen, flits, zijknoppen, USB-C |
| Materialen | Geen | 4 PBR-materialen: `M_Gsm_Metal` (titanium), `M_Gsm_Back` (mat glas), `M_Gsm_Screen`, `M_Gsm_Lens` |
| Scherm-UI | Eenvoudig paneel | World Space Canvas (360x810 px) met statusbalk, eiland, titel, chatbubbels, lege staat, home-indicator |
| Berichten | Alleen banner | Banner (afgeronde hoeken, accentstreepje) **en** chatbubbels per afzender met kleur en tijd (max. 6) |
| Bediening | Altijd zichtbaar | **X** (linker controller) of toets F in de editor toont/verbergt de gsm met een schaal-animatie van 0,28 s |
| Positie | Vast op het HUD | Lazy follow: 45 cm voor je, iets lager en rechts, schaal 1,6x voor leesbare tekst |
| Licht | Geen | Zacht schermlicht (point light) zodat de gsm in een donkere gang zichtbaar blijft |
| Klok | Geen | Systeemtijd, elke seconde bijgewerkt zolang de gsm zichtbaar is |

Zo controleer je het verschil zelf: speel `Main.unity` en wacht op een bericht. Zonder X zie je alleen de banner;
met X komt de gsm in beeld met de volledige chatgeschiedenis. Maak hiervan een screenshot (voor) en een tweede na het
uitvoeren van het menu (na) en plak ze in `docs/img/`.

## Status

### Klaar
- [x] Scripts (`Assets/Scripts/Notifications/`): `NotificationManager`, `NotificationData`, `NotificationHUDView`,
      `NotificationTrigger`, `LazyFollowHUD` (bestonden al).
- [x] `NotificationManager.NotificationShown` event (nieuw).
- [x] `GsmToggleController` (herschreven): X op de linker controller (`primaryButton`) of toets F in de editor toont/verbergt (X opent in de editor het menu "Controller Actions" van de XR-simulator)
      de 3D-gsm met een schaal-animatie; berichten komen als chatbubbels op het scherm; klok toont de systeemtijd.
- [x] Eerste versie in `Main.unity`: `GSM_HUD`, World Space Canvas met VR-camera als Event Camera,
      trigger-collider op de VR-camera. De tijdelijke test-triggers zijn intussen verwijderd.
- [x] **Blender-model** `SM_Prop_Gsm` (7,15 x 14,95 x 0,78 cm, ca. 3,3k driehoeken, 1 mesh, 4 materialen:
      `M_Gsm_Metal`, `M_Gsm_Back`, `M_Gsm_Screen`, `M_Gsm_Lens`; met cameramodule, zijknoppen, USB-C en luidsprekergaatjes;
      empty `ScreenAnchor` in het midden van het scherm).
  - Bron: `blender/tools/build_gsm.py` -> `blender/models/props/SM_Prop_Gsm.blend`
  - Export: `mixed_reality/Assets/Art/Props/SM_Prop_Gsm.fbx`
- [x] Nieuwe `Assets/Scripts/Editor/VRSchoolGsmSetup.cs` geschreven (nog niet in Unity uitgevoerd, dus nog niet gecompileerd):
  - genereert sprites `UI_Rounded.png` (9-slice) en `UI_Wallpaper.png` in `Assets/_Project/UI/`
  - bouwt `GSM_HUD` opnieuw op: 3D-gsm onder een lazy-follow object (45 cm voor je, iets lager en rechts, schaal 1,6x
    zodat tekst leesbaar is in VR), schermlicht (point light), URP/Lit-materialen met de Blender-waarden,
    World Space Canvas (360x810 px) op het scherm met statusbalk, eiland, titel, chatbubbels, lege staat en home-indicator
  - de banner voor nieuwe notificaties is opnieuw gestijld (afgeronde hoeken, accentstreepje)

### Nog te doen (jij, in Unity)
1. Open `Main.unity` en wacht tot het compileren klaar is. Staan er rode fouten in de Console, stuur ze naar mij.
2. Kies **VR School -> GSM Notificaties in scene zetten**. De Console meldt dan o.a. dat de 3D-gsm is aangemaakt.
3. Controleer in de Hierarchy: `Systems/GSM_HUD/GSM_Phone/PhoneVisual/SM_Prop_Gsm/ScreenAnchor/ScreenCanvas`.
4. Druk op Play (headset of XR Device Simulator), test met `NotificationManager` -> contextmenu **Test Notificatie Afspelen** (in Play-modus) en druk op **X**.
5. Nakijken (zie checklist), daarna scene opslaan (Ctrl+S).

## Checklist visuele controle
- [ ] Scherm wijst naar de speler en de gsm staat rechtop (anders: rotatie van `SM_Prop_Gsm` onder `PhoneVisual`;
      verwacht `-90, 0, 0`).
- [ ] UI ligt op het scherm, niet erdoorheen of er ver boven. Bijsturen via `ScreenCanvas` -> Pos Y (nu 0,0002).
- [ ] Hoeken van de UI sluiten aan op het scherm (zo niet: `ScreenWidthM` of de PPU-multiplier op `Screen` aanpassen).
- [ ] Metaal, glas en lenzen zien er realistisch uit. Zo niet: materialen in `Assets/_Project/UI/Materials/` tweaken
      (Smoothness/Metallic) en zorg voor een Reflection Probe of lichtomgeving in de gang.
- [ ] Tekst is leesbaar in de headset. Zo niet: `PhoneScale` (nu 1,6) of afstand/hoogte op `GSM_Phone` (`LazyFollowHUD`).
- [ ] X toont/verbergt de gsm; een bericht toont de banner en voegt een bubbel toe.

## Feedback bij een nieuw bericht (gebouwd, nog niet getest in Unity)
- Banner (`NotificationHUDView`, bestond al): `notificationSound` en trilling op **beide** controllers (`triggerHaptics`,
  amplitude/duur uit de `NotificationData`).
- Gsm zelf (`GsmToggleController`, nieuw): 3D-zoemgeluid `ui_phone_vibrate.wav` vanaf de gsm (AudioSource op `GSM_Phone`);
  is de gsm zichtbaar, dan schudt hij 0,4 s zijwaarts.
- Ongelezen-badge (nieuw): rood, pulserend bolletje (4 cm, `GSM_Phone/UnreadBadge`) met aantal (9+), zichtbaar zolang de
  gsm **verborgen** is en er ongelezen berichten zijn. Verdwijnt zodra je X indrukt.
- Setup (`VRSchoolGsmSetup`) maakt en koppelt dit allemaal; opnieuw uitvoeren van het menu volstaat.
- Testen: gsm verborgen -> testbericht sturen via `NotificationManager` -> contextmenu **Test Notificatie Afspelen** (in Play-modus) -> badge verschijnt met "1" -> X -> badge weg, bubbel zichtbaar.
  Gsm zichtbaar -> testbericht -> gsm schudt en zoemt.

## Gedrag en aandacht (gebouwd, nog niet getest in Unity)
- **Gsm bij de linkerhand**: bij tonen zweeft de gsm 11 cm boven de linker controller, scherm naar je toe gericht
  (`holdInLeftHand`). De controller wordt op naam gezocht (Left + Controller/Hand); lukt dat niet, dan volgt een waarschuwing in de
  Console en blijft de gsm vrij zweven (lazy follow). Sleep dan de controller in **Hand Anchor** op `GsmToggleController`.
  Dit is een zwevende gsm, geen echte XR-grab.
- **Gelezen/ongelezen per bubbel**: nieuwe bubbels zijn lichter blauw (`newBubbleColor`) en vervagen naar de gewone kleur nadat je er
  2,5 s naar gekeken hebt.
- **Dimmen**: kijk je meer dan 40 graden naast de gsm, dan dimt het scherm (en het schermlicht); een nieuw bericht of openen licht het op.
- **Auto-verbergen**: 15 s niet kijken -> de gsm klapt weg (`autoHideSeconds`, 0 = uit). Berichten blijven in de lijst staan.
- **Menu's**: *GSM Notificaties in scene zetten* laat een bestaande nieuwe `GSM_HUD` ongemoeid (jouw handmatige aanpassingen blijven);
  *GSM_HUD opnieuw opbouwen (overschrijft)* bouwt alles opnieuw. Een oude eenvoudige versie wordt altijd vervangen.

## Volgende iteratie (prioriteit)
1. **Compileren, setup draaien en testen in de headset** (hand-offset, `lookAngle`, `autoHideSeconds`, leesbaarheid op 45 cm).
2. **Screenshots voor/na** in `docs/img/` (zie hierboven) voor de documentatie en presentatie.
3. **Berichten per fase** met meerdere afzenders en toon (past bij het depressie-thema) en eventueel opslaan tussen scenes. Dit hangt af van jouw scenario.
4. Textures: roughness/normal-map voor het frame, vingerafdrukken op het scherm en een reflection probe in de gang.
5. Echte XR-grab (XRI 3.4.1 staat in het project) als zweven boven de hand niet overtuigend genoeg voelt.

## Mogelijke vervolgstappen
- Echte textures (roughness/normal-map voor het frame, subtiele vingerafdrukken op het scherm).
- Schermreflectie/glans via een extra transparante quad of een reflection probe.
- Gsm in de hand van de speler (XR Interaction Toolkit grab) in plaats van lazy follow.
- Verschillende kleuren/afzenders per fase.

## Terugvallen
- Het model opnieuw genereren: Blender -> `blender/tools/build_gsm.py` uitvoeren, daarna de `export()`-functie
  (schrijft `.blend` en `.fbx`).
- De eerste, eenvoudige versie van de UI (alleen canvas + paneel) bestond al in `Main.unity` en wordt bij het opnieuw
  uitvoeren van het menu vervangen door de nieuwe versie.
