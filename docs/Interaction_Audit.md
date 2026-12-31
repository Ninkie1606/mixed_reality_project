# Interactie-audit

Status per object. Interactie zit in de prefabs (`VRSchoolBuildCore.Configure`), niet in de scenes; na een wijziging de builder (VR School/Build Phase N) en daarna **Build Main Scene** opnieuw draaien.

| Object | Kind | Interactie | Status |
|---|---|---|---|
| Deuren, dubbele deur, nooddeur | Door/DoubleDoor | SwingDoor (+ haptiek) | bestaand |
| Lockers, stall, microwave, poort, ingang | HingedCabinet | SwingDoor per `_Door*` | bestaand |
| Klok | Clock | WallClock | bestaand |
| Grab-props (boeken, pennen, tassen, ...) | Grab/GrabRound | XRGrabInteractable | bestaand |
| Doelen per kamer | (runtime) | `SchoolDay` + `ObjectiveGuide`: locker, laptop (grip + trigger), pen, computer, boek, automaat, kraan, rekenmachine, briefje; zie `verhaal/verhaal_en_berichten.md` sectie 3b | **nieuw** (31-12), getest |
| Alle grijpbare voorwerpen | (runtime) | `GrabRules`: alleen binnen handbereik (25 cm), Velocity Tracking (niet door muren), geen botsing met het eigen lichaam | **nieuw** (30-12) |
| LightSwitch | Switch | schakelt LightFixtures in de ruimte (`LightSwitch`) | **nieuw**, ongetest |
| Light_TL | Light | `LightFixture` (emissie + Light) | **nieuw**, ongetest |
| InfoScreen, SmartBoard, PC_Monitor | ToggleScreen | `ScreenToggle` (emissie M_Screen) | **nieuw**, ongetest |
| ProjectorScreen | ProjectorScreen | `ProjectorScreenPull` (doek op/af) | **nieuw**, ongetest |
| Class_Chair_A, Cafe_Chair, OfficeChair | Chair | grab + `PushableChair` | **nieuw**, ongetest |
| Laptop-deksel | LaptopOpen/Closed | `HingeLid`, trigger tijdens vasthouden klapt het deksel | **nieuw**, ongetest |
| Toilet (`_Lid`, `_FlushButton`), Sink (`_Tap`), SoapDispenser (`_Button`), HandDryer | Fixture | HingeLid / ButtonFx (water, zeep, lucht) | **nieuw** (Blender + Unity), ongetest |
| VendingMachine (`_Button`, `_Flap`), WaterFountain (`_Button`) | Fixture | ButtonFx + VendingDispenser: het flesje valt in de uitgiftebak achter de klep; botsvormen (UCX) laten de bak open | getest 30-12 |
| TrophyCase (`_Door_L`, `_Door_R`) | HingedCabinet | SwingDoor per deurtje | **nieuw**, ongetest |
| Cabinet (`_Door_L`, `_Door_R`, nu hol met tussenschap) | HingedCabinet | SwingDoor per deur | **nieuw**, ongetest |
| Bookshelf | - | open rek, geen deuren nodig | n.v.t. |
| Window_Glass (raamvleugel met kader en greep) | Door | SwingDoor 80°, scharnier links | **nieuw**, ongetest |
| Lamppost | StreetLight | nog geen schakelaar | open |

Bekende beperking: `Light_TL` gebruikt een baked Light; uitzetten schakelt de emissie en het Light-component, maar niet het al gebakken licht in de lightmap.
