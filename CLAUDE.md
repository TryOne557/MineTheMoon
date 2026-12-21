# Mine the Mars – Projektkontext für Claude Code

Indie-Spiel für Steam (Ziel: ca. 5 € Preis, 2–3 Stunden Spielzeit). Solo-Entwickler: Ilias (Ideen, Tests),
Claude schreibt den Code. Kommunikation auf **Deutsch** (Schweizer Schreibweise, kein ß).

## Spielidee
Man baut den Mars komplett ab. Start auf einer Raumstation über dem Planeten, mit Jetpack runterfliegen,
mit Spitzhacke → Bohrer → Orbital-Laser abbauen, Rucksack an der Station (oder am Verkaufsportal) verkaufen,
im Shop upgraden. Später automatisieren mit Bohrrobotern. Ziel: Planet ganz abbauen.
Vorbilder: Drink the Ocean, Trees Hate You (absurde Grundidee, sichtbarer Fortschritt, clip-tauglich).

## Technik
- Unity **6.7 LTS** (6000.7.1f1), **URP**, neues **Input System** (`Keyboard.current`, `Mouse.current`)
- Projektordner: `D:\MineTheMoon\Mine the Moon` (Ordner- und Klassennamen tragen teils noch "Moon"
  aus der Zeit vor der Umbenennung – absichtlich so gelassen, Spieler sehen das nicht)
- GitHub: `TryOne557/MineTheMoon` (privat)
- UI ist noch **IMGUI** (`OnGUI`) als Prototyp – später durch richtiges UI ersetzen
- Pakete: Recorder (Trailer), ProBuilder, MCP for Unity (`com.coplaydev.unity-mcp`, Einrichtung über Window → MCP for Unity)

## Scripts (Assets/Scripts)
| Datei | Aufgabe |
|---|---|
| `MoonVoxels.cs` | Planet als Dichte-Gitter (Surface Nets), Chunks 16³, ein Submesh/Material pro Mineral. `Dig` (Kugel abtragen), `Plane` (eben abhobeln, für Roboter), Terrain mit Hügeln/Graten/Felsbrocken, Erz-Verteilung nach Tiefe. Dichte ist auf -1..1 begrenzt (sonst wird Graben mit der Tiefe langsamer). |
| `PlanetPlayer.cs` | Rigidbody-Spieler mit radialer Schwerkraft (nimmt mit r² ab), Third/First Person (V), Kamera folgt im LateUpdate, Jetpack (Shift, fliegt in Blickrichtung, Sturzflug-Bonus), Neigung der Figur, Stirnlampe (L), Kamera-Shake, `SetFrozen` für den Shop. Kamera rutscht bei Enge automatisch in Ich-Perspektive. |
| `Miner.cs` | Werkzeuge: Spitzhacke (1, Schwung-Animation), Bohrer (2, drei Stufen: Bohrer/Schwerlast/Plasma), Orbital-Laser (3, Strahl von der Station, Hitze, verkauft direkt). Rucksack, Splitter-Partikel, HUD. |
| `Station.cs` | Raumstation: Verkauf in der Zone oder an Portalen, Shop (Tab) mit Item-Liste (Upgrade/Unlock/Machine, Voraussetzungen, Sichtbarkeit), Stations-Markierung im HUD, **F9-Dev-Cheat**. |
| `Placer.cs` | Maschinen aufstellen: P = Verkaufsportal (aufstellen/aufheben), R = Bohrroboter. Hilfsfunktionen `Mat`, `Part`. |
| `Portal.cs` | Verkaufsportal (verkauft Rucksack in der Nähe). |
| `MiningRig.cs` | Klasse heisst MiningRig, ist aber der **Bohrroboter**: fährt ums Portal, hobelt Schicht für Schicht ab (`Plane`), liefert ans Portal. Globale Upgrades als statische Felder (Reset in `Station.Awake`). |
| `Starfield.cs` | Sternenhimmel (Partikel). |
| `Editor/SceneSetup.cs` | Menü **Mine the Mars → Szene aufbauen**: baut Planet, Station, Spieler, Werkzeuge, Licht, Atmosphäre, Sterne neu und verknüpft alle Felder. |
| `Assets/Shaders/Atmosphere.shader` | Fresnel-Rand um den Planeten (additiv). |
| `Assets/Textures/Mars/` | Sand-Struktur + Normal-Map (Poly Haven, CC0, umgewandelt in Graustufen). Fels-Textur fehlt noch → Fels nutzt Sand. |

## Arbeitsweise / Regeln
- **Nach Änderungen an SceneSetup oder an Default-Werten von [SerializeField]-Feldern:** Szene neu aufbauen
  (Menü Mine the Mars → Szene aufbauen, dann Ctrl+S). Gespeicherte Szenenwerte überschreiben sonst neue Defaults.
- Code-Kommentare auf Deutsch, kurz, nur das "Warum".
- **Git-Commit-Messages auf Englisch.**
- Kleine, vollständige Änderungen; bekannte Abkürzungen im Code als `// shortcut: ...` markieren.
- Ilias testet im Editor und schickt Screenshots; Balancing-Zahlen sind Startwerte und werden nach Tests angepasst.

## Aktueller Stand (Dez. 2026)
- Spielbar: Planet (Radius 70) mit Erzen Marsstaub, Basalt, Hämatit, Wassereis, Titan, Gold, Marskristall (leuchtet)
- Station 75 m über der Oberfläche, Atmosphäre, Sterne, Sonne, dunkle Höhlen + Stirnlampe
- Shop-Kette: Spitzhacke (10) → Bohrmaschine (ab Hacke 8) → Bohrmotor/Bohrkopf → Schwerlastbohrer → Plasmabohrer → Orbital-Laser (+ Leistung/Fokus/Kühlung)
- Fortschritt läuft bewusst mehr über **Radius** als über Stärke (sonst reisst ein Klick riesige Löcher)
- Gerade frisch umgebaut, noch zu testen: Roboter-Planieren, Laser, neues Balancing

## Offene Ideen (noch nicht entschieden)
Taschendimension/Teleport-Rucksack (Auto-Verkauf mit Gebühr), Sprengladungen, Erz-Scanner,
Aufträge an der Station, Raffinerie, Hitzezonen/Hitzeschutz-Anzug zum Kern, Ereignisse (Staubsturm, Meteoriten),
richtige Fels-Textur (Empfehlung: Poly Haven "rock_boulder_cracked"), richtiges UI statt IMGUI,
Sounds (Hacke, Bohrer, Laser, Verkauf).

## Vor dem Release erledigen
- **F9-Dev-Cheat in `Station.cs` komplett löschen** (Block `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, markiert mit DEV-CHEAT)
- Alle `// shortcut:` prüfen, v. a. `Shader.Find` zur Laufzeit → Material-Assets verwenden, sonst fehlen Shader im Build
- IMGUI durch richtiges UI ersetzen
- Steam: Steamworks.NET, Store-Seite früh für Wunschlisten aufschalten
