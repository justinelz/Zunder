# Zunder Werkbank (Windows)

Vollbild-Programm für den Werkbank-PC im Lager. Ersetzt Chrome im Kiosk-Modus und die `.reg`-Datei.

- Zeigt das Zunder-Werkbank-Terminal im Vollbild (eingebauter Browser auf Edge-Basis, Anmeldungen bleiben gespeichert).
- Programm-Knöpfe aus Zunder (z. B. RDNet) starten ohne Nachfrage. Läuft das Programm schon, wird sein Fenster maximiert nach vorne geholt.
- Programme mit „Im Hintergrund“ starten beim Hochfahren minimiert und werden nach einem Absturz neu gestartet.
- Über anderen Programmen liegt ein „← Zunder“-Knopf (antippen = zurück, ziehen = verschieben).
- Webseiten-Knöpfe aus Zunder (Rentman, Zunder-Dateien …) öffnen im eingebauten Browser mit „← Werkbank“-Leiste.
- Optional: Taskleiste ausblenden, damit maximierte Programme wie Vollbild wirken. Beim Beenden kommt sie wieder.

## Download

Release **„werkbank“** im Repo → `ZunderWerkbank.exe`. Gebaut wird automatisch durch GitHub Actions („Werkbank-App (Windows)“), sobald sich etwas in `werkbank-app/` ändert.

## Einrichtung

1. `ZunderWerkbank.exe` z. B. nach `C:\Zunder\` legen und starten.
2. Werkbank-Link aus Zunder einfügen (Team-Zeiten → Einrichtung → Werkbank-PC → Link kopieren).
3. „Programme aus Zunder holen“ → bei RDNet „Wählen …“ und die exe auswählen, „Im Hintergrund“ anhaken, „Testen“.
4. Speichern. Die Werkbank trägt sich selbst in den Windows-Autostart ein (abschaltbar).

Einstellungen später: oben links 5× tippen oder `Strg+Alt+W`. Dort auch „Werkbank beenden“.

Daten: `%LOCALAPPDATA%\ZunderWerkbank\` (config.json, Browser-Profil).

Voraussetzung: Microsoft Edge WebView2 Runtime (auf Windows 10/11 normalerweise schon da).
