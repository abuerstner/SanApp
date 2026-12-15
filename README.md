# SanApp

## Datenbankmigrationen

Der AppHost stellt lokal getrennte PostgreSQL-Datenbanken für Anwendung und Migrations-Gate bereit. Beide Verbindungen müssen konfiguriert sein (`ConnectionStrings:sanapp` und `ConnectionStrings:sanapp-migration-gate`); in produktiven Umgebungen muss das Gate unabhängig von der Zieldatenbank dauerhaft und gemeinsam für alle Hosts und Migratoren bereitgestellt werden.

Development-Migrationen laufen beim Start durch ein PostgreSQL-Advisory-Lock. Vor der Migration wird der dauerhafte Gate-Zustand auf ausstehend gesetzt; nur bestätigter Migrationserfolg hebt ihn auf. Fehler, Prozessabbruch, unklarer Commit oder Gate-Ausfall blockieren den Start und weitere Migrationen. Es gibt keinen automatischen Wiederholungsversuch.

Produktionsmigrationen sind ein kontrollierter Deployment-Schritt. Hosts vor der Migration stoppen oder leeren und erst nach erfolgreicher Migration wieder starten:

```powershell
dotnet run --project SanApp\SanApp\SanApp.csproj -- --migrate-database
```

Bei ausstehendem Gate müssen Administratoren zuerst beide Datenbanken und den tatsächlichen Schemazustand prüfen und erforderliche Reparaturen abschließen. Erst danach darf ein Operator die ausdrückliche Freigabe erteilen; der Befehl löscht ausschließlich den Gate-Marker und führt keine Migration aus:

```powershell
dotnet run --project SanApp\SanApp\SanApp.csproj -- --authorize-migration-recovery
```

Anschließend Migration erneut als separaten kontrollierten Schritt ausführen. Niemals Gate- oder Anwendungsdaten automatisch löschen. Befehle und Zugangsdaten ausschließlich über geschützte Deployment-Konfiguration bereitstellen.

## Bootstrap, E-Mail und sichere Protokolle

Vor dem ersten Start Bootstrap-Werte als User Secrets oder über einen geschützten Secret Store konfigurieren: `Bootstrap:AdminEmail` und `Bootstrap:AdminPassword`. Die E-Mail-Zustellung benötigt eine vertrauenswürdige HTTPS-Basisadresse (`Identity:PublicBaseUrl`) und die SMTP-Einstellungen `Email:Smtp:Host`, `Email:Smtp:Port`, `Email:Smtp:From` sowie `Email:Smtp:EnableSsl=true`. `Email:Smtp:SenderName` ist optional; Relay-Benutzername und -Passwort müssen gemeinsam gesetzt werden. `Identity:Invitation:Lifetime` ist standardmäßig 72 Stunden und `Identity:PasswordRecovery:Lifetime` eine Stunde. Zugangsdaten für authentifizierte Relays und `Identity:PasswordRecovery:RateLimitKey` sind ausschließlich als Geheimnisse bereitzustellen. Für Entwicklung und Abnahmetests ausschließlich einen kontrollierten E-Mail-Testdienst mit zugänglichem Testpostfach verwenden und die Postfachzustellung vor den Tests prüfen. Niemals Kennwörter, E-Mail-Adressen, Einladungs-/Reset-Links oder Konfigurationswerte in Repository-Dateien, Client-Assets oder Logs aufnehmen.

Für Geräte-Fälligkeitshinweise werden Versandaufträge dauerhaft gespeichert und bei SMTP-Fehlern erneut versucht. Ein dauerhafter SMTP-Ausfall verhindert die Zustellung; stürzt der Prozess nach erfolgreicher SMTP-Übergabe, aber vor dem Speichern der Bestätigung ab, kann bei der Wiederholung eine doppelte E-Mail entstehen. SMTP bietet keine Exactly-once-Garantie.

Der gemeinsame PostgreSQL-Speicher für den Wiederherstellungs-Missbrauchsschutz muss über Instanzen verfügbar sein. Die Anwendung begrenzt gültige Anforderungen auf drei pro normalisierter Kontoadresse und zehn pro direkter Client-IP in einem rollierenden 60-Minuten-Fenster. Ungeprüfte Forwarded-For-Header werden nicht als Client-IP vertraut. Ist der gemeinsame Zählspeicher nicht verfügbar, wird keine E-Mail ausgelöst und die neutrale Bestätigung bleibt kontounabhängig. Betriebsüberwachung muss SMTP- und Zählspeicherfehler, begrenzte Zustellwiederholungen und überfällige Bereinigung erkennen, ohne Kontodaten oder Geheimnisse zu protokollieren. Aufbewahrung und datenschutzkonforme Bereinigung des inhaltsfreien Entwurfs-Ablaufvermerks müssen vor Freigabe ausdrücklich festgelegt werden.

## Backup und Wiederherstellung

Vor der Bereitstellung PostgreSQL-Backups und kontinuierliche WAL-/Point-in-Time-Recovery oder eine gleichwertige verwaltete Wiederherstellung konfigurieren und überwachen. Das verbindliche Recovery-Point-Ziel beträgt höchstens eine Stunde Datenverlust; eine Wiederherstellungszeit oder Backup-Aufbewahrungsfrist ist nicht festgelegt. Die Backup-Infrastruktur muss unabhängig vom Anwendungs- und Migrations-Gate-Datenbankzustand wiederherstellbar sein.

Vor Freigabe und danach regelmäßig in einer isolierten Zielumgebung einen Restore-Drill durchführen: zeitgestempelte Testtransaktionen bis zum simulierten Ausfall schreiben, UTC-Zeitpunkte protokollieren, den jüngsten verfügbaren Backup-/WAL-Stand wiederherstellen und den letzten wiederhergestellten Commit mit dem Ausfallzeitpunkt vergleichen. Nur wenn der Abstand höchstens eine Stunde beträgt, ist das Datenverlustziel nachgewiesen. Den tatsächlich erreichten Wiederherstellungspunkt und die eingesetzte Plattform dokumentieren; keine nicht spezifizierte RTO- oder Aufbewahrungsgarantie ableiten. Ein Drill wurde durch diese Dokumentation nicht ausgeführt.

## API-Sitzungsschutz

Die REST-API verwendet das sichere ASP.NET-Core-Identity-Cookie. Nach Anmeldung ruft der Client `GET /api/antiforgery` ab und sendet den zurückgegebenen `requestToken` bei authentifizierten `POST`-, `PUT`-, `PATCH`- und `DELETE`-Anfragen im Header `X-CSRF-TOKEN` zusammen mit dem Cookie. Cookie und Antiforgery-Token sind ausschließlich über HTTPS verfügbar; fehlende oder ungültige Tokens werden als `400 application/problem+json` abgewiesen. API-Authentifizierungsfehler liefern `401` bzw. `403` ProblemDetails statt HTML-Redirects.

## Lokale Entwicklung und Tests

Die Solution verwendet .NET 11, Aspire, xUnit v3, Moq und bUnit. Vor dem Start die oben beschriebenen Secrets und den kontrollierten E-Mail-Testdienst konfigurieren. Der Aspire AppHost startet die lokale Web-App und die benötigten Entwicklungsressourcen; Gesundheitsstatus, Logs und Traces sind im Aspire-Dashboard zu prüfen:

```powershell
dotnet run --project SanApp.AppHost\SanApp.AppHost.csproj
```

Für die automatisierte Prüfung der Solution:

```powershell
dotnet restore SanApp.slnx
dotnet build SanApp.slnx --no-restore
dotnet test SanApp.slnx --no-build
```

Der PostgreSQL-Bootstrap-Integrationstest verwendet `SANAPP_TEST_POSTGRES_CONNECTION`. Er legt darin eine eigene temporäre Datenbank an und entfernt diese nach dem Test; der Wert darf deshalb ausschließlich auf einen eigens bereitgestellten, entbehrlichen Testserver mit Datenbank-Erstellungsrechten zeigen. Ohne diese Einstellung wird der Test übersprungen. Für vollständige manuelle Abnahmeszenarien zusätzlich separate Testkonten und ein kontrolliertes E-Mail-Testpostfach verwenden. Eine erfolgreiche automatisierte Testsuite ersetzt keine Abnahme gegen diese Live-Dienste.
