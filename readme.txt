Games Projekt Titel: Arkanoid 3D
Teammitglieder: Tibet Türkmen (215995)

Unity Version: 6000.0.70f1

Verwendete Assets:
- Keine externen Assets. Das Projekt verwendet Unity-Standard-Primitives und eigenen Code für die Spielmechanik.

Steuerung:
- A / Linke Pfeiltaste: Paddle nach links bewegen
- D / Rechte Pfeiltaste: Paddle nach rechts bewegen
- Leertaste: Ball starten / festgehaltene Bälle erneut starten
- R: Nach Game Over oder You Win neu starten

Beschreibung des Projektes:
Dieses Projekt implementiert einen 3D-Clone von Arkanoid mit scriptgesteuerter Spielmechanik ohne Nutzung der Physics-Engine für das Gameplay. Das Spielfeld, Paddle, Ball, Brick-Reihen und UI werden zur Laufzeit automatisch erzeugt.

Umgesetzte Features:
- Grundlegendes Arkanoid-Gameplay mit Paddle, Ball, Wand- und Brick-Kollision
- Ballverlust mit 3 Leben
- Punktestand
- Verschiedenfarbige Bricks mit 1, 2 und 3 Trefferpunkten
- Power-Ups:
  - Grosses Paddle
  - Sticky Paddle
  - Multi Ball
  - Slow Ball
- Endzustände:
  - YOU WIN, wenn alle Bricks zerstört sind
  - GAME OVER nach dem Verlust aller 3 Leben
  - Neustart mit R

Startup:
- Projekt in Unity 6000.0.70f1 oder kompatibler Unity-6-Version öffnen
- Szene: Assets/Scenes/SampleScene.unity
- Play drücken

Video-Link:
- https://youtu.be/P8cnkRUfxno?is=l1lPSbdcjrBK1Qw0

Cloud-Link (falls ZIP > 100 MB):
- https://github.com/Ttuerkmen/Mein-Projekt.git

Besondere Hinweise:
- Die Gameplay-Objekte werden automatisch erzeugt. In der SampleScene muss daher nichts manuell verdrahtet werden.
