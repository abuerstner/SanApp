# Quickstart: Validierung der Benutzer- und Rechteverwaltung

## Voraussetzungen

- .NET 11 SDK und die Solution-Projekte aus dem Implementierungsschritt.
- Docker-kompatible lokale Containerlaufzeit für den Aspire AppHost und PostgreSQL.
- Gültige geschützte Entwicklerkonfiguration für `Bootstrap:AdminEmail`, `Bootstrap:AdminPassword`, `Identity:PublicBaseUrl`, SMTP-Relay und `Identity:PasswordRecovery:RateLimitKey`. Keine Werte in Repository-Dateien oder Logs ablegen.
- Ein kontrollierter E-Mail-Testdienst mit zugänglichem Testpostfach.

Die Repository-README dokumentiert `ConnectionStrings:sanapp`, `ConnectionStrings:sanapp-migration-gate`, SMTP-Felder sowie Bootstrap-Konfiguration. Der gemeinsame Passwort-Reset-Missbrauchsschutz muss über Instanzen verfügbar sein. Keine tatsächlichen Geheimnisse in dieses Dokument eintragen.

## Starten und prüfen

1. Konfiguration ausschließlich lokal über User Secrets oder einen Secret Store setzen; HTTPS-Basisadresse für Einladungs-/Reset-Links bereitstellen.
2. Aspire AppHost starten (`dotnet run --project SanApp.AppHost/SanApp.AppHost.csproj`) und prüfen, dass PostgreSQL, Web-App und Observability-Ressourcen gesund sind.
3. Development-Start ausführen; Schemainitialisierung muss nach den dokumentierten Entwicklungsregeln erfolgreich sein. Produktionsmigrationen niemals automatisch beim Hoststart anwenden.
4. Web-App öffnen und sich mit dem konfigurierten Bootstrap-Administrator anmelden; beim ersten Zugang muss ausschließlich der Passwortwechsel erreichbar sein. Nach erfolgreichem Wechsel die übrigen geschützten Seiten prüfen.
5. Die deutschen Seiten für Übersicht, Benutzer, Rollen und Rechte sowie die Berechtigungsfilterung der Navigation prüfen.
6. Im Testpostfach prüfen, dass Einladungslinks nach 72 Stunden und Reset-Links nach einer Stunde (konfigurierbare Standardwerte) ablaufen, erneute Einladungen den vorherigen Link sofort ungültig machen und Links nie in Logs gesucht oder veröffentlicht werden.

## Abnahmeszenarien

- Anonyme Besucher können weder Selbstregistrierung noch geschützte Seiten verwenden.
- Der initiale Administrator muss das konfigurierte Bootstrap-Passwort beim ersten Zugang ändern; andere geschützte Funktionen bleiben bis zum Wechsel blockiert. Eingeladene Benutzer wählen ihr Passwort bei der Aktivierung und müssen es nicht sofort erneut ändern.
- Einladung, Bootstrap-Passwortwechsel und Reset akzeptieren nur mindestens 12 Zeichen mit mindestens einem Großbuchstaben, Kleinbuchstaben, einer Zahl und einem Sonderzeichen; ungültige Passwörter werden deutschsprachig abgewiesen und aktivieren kein Konto.
- Administrator kann Benutzer anlegen; Einladung aktiviert nur mit gültigem, nicht ersetztem Link und ist standardmäßig 72 Stunden gültig.
- Erneute Einladung macht den vorherigen Link sofort ungültig; Versandfehler erscheinen als Fehler und lassen das Konto unaktiviert.
- Gesperrte Benutzer scheitern bei neuer Anmeldung sowie beim nächsten geschützten Zugriff einer bestehenden Verbindung.
- Benutzerrechte sind die Vereinigung der positiven Rechte aller Rollen; es gibt keine Verbotseinträge.
- Rolle mit Benutzerzuweisungen kann nicht gelöscht werden; nach Entfernen aller Zuweisungen darf eine nicht geschützte Rolle gelöscht werden.
- Sperrung, Löschung oder Rollenentzug des letzten aktiven Administrators wird abgewiesen.
- Passwort-Reset liefert unabhängig von Kontobestand eine neutrale Antwort; Reset-Links sind standardmäßig eine Stunde gültig und ungültige, abgelaufene oder wiederverwendete Tokens ändern kein Passwort.
- Nicht geheimer kritischer UI-Zustand übersteht eine Circuit-Unterbrechung, Zugangsdaten/Token werden nicht wiederhergestellt.
- Bestätigte Kontolöschung entfernt Benutzerkonto, Profil, Rollenzuweisungen und Einladungsdaten vollständig; Aufbewahrungsausnahmen werden nicht in der Anwendung verwaltet.

## Automatisierte Validierung

Nach Erstellung der Projekte:

```powershell
dotnet restore SanApp.slnx
dotnet build SanApp.slnx --no-restore
dotnet test SanApp.slnx --no-build
```

Führe zusätzlich Browser-/Komponententests für interaktive Authentifizierung, Rechte-gefilterte Navigation, Einladungsablauf, Sperrung und Reconnect aus. Prüfe strukturierte Logs und Traces auf schichtübergreifende Korrelation und stelle sicher, dass keine E-Mail-Adressen, Kennwörter oder Tokens enthalten sind.

**Erwartetes Ergebnis**: alle automatisierten Tests bestehen; jeder negative Berechtigungs- und Tokenfall wird verweigert; UI-Meldungen sind Deutsch; keine API-/REST-Zwischenschicht wird benötigt.

## Produktionsmigrationen

Nutze ausschließlich den kontrollierten Produktions-Migrationsschritt aus der README. Vorher Hosts stoppen/leeren; erst nach bestätigter Migration wieder starten. Bei ausstehendem Migration-Gate den dokumentierten Recovery-Prozess verwenden; Gate- oder Anwendungsdaten niemals automatisch löschen.
