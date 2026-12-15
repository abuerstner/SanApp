---
sessionId: session-261210-115401-c4pa
---

# Anforderungen

### Umfang
- Medizinische Geräte mit Stammdaten, Standortzuordnung, eindeutigem Inventar, Filtern und Prüfhistorie verwalten; Aktionen und Anzeigen durch fünf getrennte Geräteberechtigungen schützen.
- Gerätekategorien als konfigurierbare Nachschlagwerte verwalten; der zentrale Einstellungsbereich ist für alle angemeldeten Benutzer erreichbar und zeigt einzelne Bereiche abhängig von ihrer Berechtigung. Berechtigte Benutzer pflegen Kategorien unter „Medizinische Geräte“ und wählen sie bei Geräteanlage und -bearbeitung aus.
- Prüfungen automatisch terminieren, Defekte und Ausmusterung berücksichtigen; bei bald fälligen und überfälligen Geräten einen sichtbaren Anwendungshinweis und E-Mails an berechtigte Benutzer bereitstellen. Keine Push-Benachrichtigungen.
- Zentrale Einstellungen: Vorwarnung zunächst zwei Monate; das Geräte-Prüfintervall wird mit zunächst zwölf Monaten vorbelegt und kann pro Gerät geändert werden.

### Fachregeln
- Maßgeblich ist der Kalendertag in `Europe/Berlin`. Priorität: ausgemustert → manuell oder prüfbedingt gesperrt/defekt → ab Fälligkeitstag überfällig → innerhalb der Vorwarnfrist bald fällig → einsatzbereit. Nur die beiden letzten Status sind einsatzbereit.
- Eine nicht bestandene Prüfung erzeugt eine prüfbedingte Sperre. Nur eine spätere Prüfung mit „Bestanden“ oder „Bestanden mit Mängeln“ hebt diese auf; eine unabhängig bestehende manuelle Defektsperre bleibt bestehen. Manuelles Entsperren entfernt nur die manuelle Sperre.
- Prüfungen vor dem Datum der zuletzt erfassten Prüfung werden mit deutscher Meldung abgelehnt; gleiche Prüfdaten sind zulässig und werden in Erfassungsreihenfolge ausgewertet. Jede gespeicherte Prüfung erhält das aus Prüfdatum und aktuellem Geräteintervall berechnete nächste Datum, das auch am Gerät gesetzt wird.
- Ausgemusterte Geräte bleiben ausgemustert und erscheinen nicht in Fälligkeitshinweisen. Ein führender Defektstatus verdrängt den Fälligkeitsstatus; Fälligkeitshinweise enthalten Geräte mit Status „Bald fällig“ oder „Überfällig / Gesperrt“.
- Geräte referenzieren eine persistierte Kategorie statt frei eingegebenen Texts; bestehende Kategorien werden bei der Migration erhalten. Inaktive oder verwendete Kategorien dürfen Gerätebezüge und Historien nicht ungültig machen.
- Geräteübersicht und Prüfhistorie erfordern `MedicalDevices.View`; Verwaltungsaktionen, Prüfungen und Einstellungen erfordern jeweils ihre eigene Berechtigung. Ausschließlich aktive Benutzer mit `MedicalDevices.Notifications` erhalten Anwendungshinweise und E-Mails; Administratoren besitzen das Recht automatisch. Statusangaben in der regulären Geräteliste sind keine separaten Benachrichtigungen.
- Bei Eintritt in den führenden Status „Bald fällig“ oder „Überfällig / Gesperrt“ wird pro berechtigtem Benutzer eine E-Mail ausgelöst, auch bei Anlage oder durch Einstellungsänderung. Bei unverändertem Status gibt es keine periodischen Erinnerungs-E-Mails; nach Verlassen und erneutem Eintritt entsteht eine neue Benachrichtigung. Neu berechtigte Benutzer sehen die aktuellen Hinweise, erhalten aber keine rückwirkenden E-Mails.
- Der Anwendungshinweis zeigt während der angemeldeten Nutzung aktuelle betroffene Geräte an und führt zur Fälligkeitsübersicht. Ohne `MedicalDevices.View` werden keine Gerätedetails oder Detailverlinkungen freigegeben.
- Deutschsprachige, responsive MudBlazor-Oberflächen erhalten Filter und nicht gespeicherte Formulareingaben bei kurzen Circuit-Unterbrechungen.

# Technischer Entwurf

### Bestehende Architektur
- `SanApp.Application/Roles/CreateRoleCommandHandler.cs` und `GetRolesQueryHandler.cs` zeigen Mediator, Handler-Autorisierung, Repository und `OperationResult`; `DependencyInjection.cs` registriert Validatoren und Pipelines. `Roles.razor` und `NavMenu.razor` zeigen Seitenschutz und aktionsbezogene `AuthorizeView`-Prüfungen.
- `AppDbContext`, EF-Konfigurationen und Migrationen speichern Aggregate; `EfUnitOfWork` bietet serialisierbare Transaktionen. `AdministratorInvariantRepository` demonstriert PostgreSQL-Transaktionssperren. `PermissionCatalog` und `IdentitySeeder` aktualisieren den Rechtekatalog und die Administratorrolle.

### Domäne und Verträge
- `MedicalDevice` als Aggregate Root, `DeviceInspection` als enthaltene Entity und `MedicalDeviceCategory` als verwalteter Nachschlagewert mit stabiler ID, eindeutiger Bezeichnung und Aktivkennzeichen; `InspectionInterval` speichert positive ganze Monate und berechnet mit `DateOnly.AddMonths`, einschließlich Monatsende und Schaltjahr. `DeviceLocationAssignment` kapselt Typ und Bezeichnung/Referenz; zunächst ist nur Freitext auswählbar.
- Das Gerät speichert Stammdaten, nächstes Fälligkeitsdatum, manuelle Sperre, prüfbedingte Sperre, Ausmusterung und den Statuscache. Historieneinträge speichern alle Prüfungsangaben und ihr jeweils berechnetes Fälligkeitsdatum unveränderlich. Manueller Fälligkeitstermin kann über Stammdaten geändert werden, ohne alte Historieneinträge zu verändern.
- `MedicalDeviceSettings` ist ein einzelner persistierter Datensatz mit `WarningMonths >= 0` und `DefaultInspectionIntervalMonths > 0`. Ausmusterung ist dauerhaft; Prüfung und sonstige Änderungen an ausgemusterten Geräten werden abgelehnt.
- Commands und jeweilige Handler/FluentValidation-Validatoren: `CreateMedicalDeviceCommand`, `UpdateMedicalDeviceCommand`, `RecordDeviceInspectionCommand`, `LockMedicalDeviceCommand`, `UnlockMedicalDeviceCommand`, `DecommissionMedicalDeviceCommand`, `UpdateMedicalDeviceWarningSettingsCommand` – letzterer aktualisiert beide Einstellungen – sowie Kategorie-Anlegen, -Ändern und -Deaktivieren.
- Queries und Handler: `GetMedicalDevicesQuery`, `GetMedicalDeviceByIdQuery`, `GetDueAndOverdueMedicalDevicesQuery`, `GetMedicalDeviceWarningSettingsQuery` und eine autorisierte Kategorienliste. Listenparameter umfassen Suchtext, Status, Kategorie-ID, Standort, Sortierung und Paging. Specifications: `MedicalDevicesFilterSpecification`, `MedicalDeviceWithInspectionsByIdSpecification`, `DueOrOverdueMedicalDevicesSpecification`; bei Bedarf ergänzende Einzel- und Eindeutigkeitsspezifikationen. Ergebnisse über bestehendes `OperationResult<T>` mit `MedicalDeviceResult`, `DeviceInspectionResult` und `DueDevicesNotificationResult`.

### Statuscache und Nebenläufigkeit
- Eine injizierbare Uhr bestimmt das Berliner Datum. Domänenregeln berechnen den Status aus Sperrgründen, Ausmusterung, Fälligkeit und Vorwarnung; `IsOperational` wird aus dem aktualisierten Status abgeleitet.
- Änderungen an Geräten oder Einstellungen und jede statusabhängige Leseoperation laufen über einen gemeinsamen Anwendungspfad: Transaktionssperre, aktuelles Datum und Einstellungen bestimmen, nötige Statuswerte aktualisieren und erst danach lesen bzw. filtern und paginieren. Ein Datums-/Einstellungsversion-Marker vermeidet vollständige Aktualisierungen bei unveränderten Grundlagen; Geräteänderungen aktualisieren den betroffenen Cache unmittelbar.
- Den Sperrmechanismus im Infrastructure-Adapter nach dem vorhandenen PostgreSQL-Advisory-Lock-Muster implementieren; Schreib- und Lesevorgänge verwenden dieselbe Sperre und Transaktionsgrenze. Serialisierungskonflikte kontrolliert wiederholen oder als verständlichen Konflikt zurückgeben. Keine ungeprüften Direktabfragen auf den Statuscache.
- Einstellungen erhalten einen fest identifizierten, durch Migration initialisierten Einzeldatensatz; neue Inventarnummern werden im Format `MED-000001` fortlaufend und nebenläufigkeitssicher generiert, vorhandene Nummern bleiben unverändert. Inventarnummern werden zusätzlich durch einen eindeutigen Datenbankindex geschützt. Datenbankkonflikte werden in deutsche `OperationResult`-Fehler übersetzt.

### Benachrichtigungen und Zustellung
- Der gemeinsame Status-Synchronisierungspfad erkennt jeden tatsächlichen Übergang in einen benachrichtigungsrelevanten führenden Status, auch bei Anlage, Änderungen, Prüfungen und zentralen Einstellungen. Statuswechsel und persistente Versandaufträge werden in derselben Datenbanktransaktion gespeichert; ein stabiler Übergangsidentifikator und ein eindeutiger Schlüssel `(TransitionId, ProgramUserId)` verhindern doppelte Aufträge. Ein späterer erneuter Eintritt erzeugt einen neuen Identifikator.
- Ein gehosteter Hintergrunddienst in `SanApp.Web` startet die Synchronisierung beim Start und danach regelmäßig, etwa alle fünf Minuten, auch ohne angemeldeten Benutzer. Die bestehende Sperr- und Statuscache-Logik gilt ebenfalls für diesen internen, nicht öffentlich aufrufbaren Systempfad; bei längerer Abschaltung werden beim nächsten Lauf aktuelle Statuswechsel erkannt, nicht zwischenzeitlich bereits wieder verschwundene Zustände nachträglich erfunden.
- Ein zweiter Verarbeitungsschritt beansprucht fällige Aufträge atomar mit ablaufender Lease und eindeutiger Claim-ID, verarbeitet sie außerhalb der Datenbanktransaktion und sendet über `IEmailSender`/`SmtpEmailSender`. Nur der aktuelle Claim darf Ergebnisse speichern; eine Lease-Verlängerung während langer Sendungen reduziert parallele Wiederholungen. SMTP-Erfolg wird gespeichert; Fehler werden protokolliert und mit begrenztem exponentiellem Abstand erneut versucht. Nach Abstürzen werden abgelaufene Leases erneut beanspruchbar.
- Empfänger zum Übergangszeitpunkt anhand aktiver `ProgramUser`, Rollen und `EffectivePermissionCalculator` einschließlich geschützter Administratorrolle bestimmen. Vor jedem Versand Konto, aktuelle `MedicalDevices.Notifications`-Berechtigung, E-Mail-Adresse und weiterhin passenden führenden Status erneut prüfen; veraltete oder nicht mehr berechtigte Aufträge verwerfen. Deutschsprachige E-Mails enthalten Inventarnummer, Status und Fälligkeitsdatum, aber keine von `MedicalDevices.View` geschützte Detailansicht.
- Für weiterhin gültige Aufträge erfolgen wiederholte Zustellversuche; eine garantierte Zustellung ist bei dauerhaftem SMTP-Ausfall nicht möglich. Wird SMTP erfolgreich abgeschlossen und der Prozess vor dem Speichern der Bestätigung beendet, kann beim Wiederholen eine doppelte E-Mail entstehen; eine echte Exactly-once-Garantie bietet SMTP nicht. SMTP-Konfiguration und Fehlerbehandlung folgen der bestehenden Infrastruktur.

### Rechte und Oberfläche
- `PermissionCatalog` um `MedicalDevices.View`, `.Manage`, `.Inspect`, `.Configure` und `.Notifications` ergänzen; bestehendes Seeding erteilt sie automatisch dem Administrator. Handler prüfen unabhängig von UI-Sichtbarkeit das jeweils erforderliche Recht. Der Einstellungsstart ist für angemeldete Benutzer erreichbar; Geräteeinstellungen und Kategoriepflege erfordern `.Configure`, Geräteanlage/-bearbeitung erfordern `.Manage`.
- Komponenten unter `SanApp.Web/Components/Pages/MedicalDevices/` für Liste, Details/Historie, Formular, Prüfung und Fälligkeitshinweise; Geräteeinstellungen und Kategorienpflege sind Bereiche der zentralen Optionen-Seite. Bestehende Navigation um rechtsspezifische Links ergänzen. Jeder routbare interaktive Bereich verwendet `@rendermode InteractiveServer`, MudBlazor und deutsche Texte. Hinweisabfrage benötigt nur `.Notifications` und liefert lediglich für die Übersicht nötige Daten; Detailverlinkungen erfordern zusätzlich `.View`.
- Einen eigenständigen interaktiven MudBlazor-Hinweisbereich in das statisch gerenderte `MainLayout.razor` einbinden; nur mit `.Notifications` laden, aktuelle Anzahl/Status anzeigen und auf die Fälligkeitsübersicht verlinken. Er verwendet die autorisierte Hinweisquery, aktualisiert sich nach eigenen Änderungen sowie regelmäßig und gibt Timer beim Verlassen frei; der bestehende statische Navigationsschalter bleibt funktionsfähig.
- Filter und bearbeitbare DTOs über `[PersistentState]` absichern; bestehenden Circuit-Reconnect und verfügbare Pause-/Wiederaufnahmeunterstützung prüfen und erforderlichenfalls in `Program.cs` konfigurieren. Aktive Hinweis-/Geräteansichten liefern unmittelbar die aktuellen Regeln.

### Dateien und Schichten
- Neu: `SanApp.Domain/MedicalDevices/`, `SanApp.Application/MedicalDevices/`, EF-Konfigurationen und Migration für Kategorien samt Konvertierung bestehender Kategoriebezeichnungen in `SanApp.Infrastructure/Persistence/`, persistente Versandaufträge samt Zustelladapter, gehosteter Hintergrunddienst und interaktive Geräte-/Kategorie-/Hinweiskomponenten in `SanApp.Web`, sowie zugehörige Tests in den vier Testprojekten.
- Anpassen: `AppDbContext.cs`, Infrastruktur-DI, `PermissionCatalog.cs`, `Program.cs`, `Components/Layout/MainLayout.razor`, `Components/Layout/NavMenu.razor` und bestehende Architektur-/Berechtigungstests.

### Zusammenspiel
```mermaid
graph LR
UI[MudBlazor und Hinweis] --> Mediator[Cortex Mediator]
Mediator --> Auth[Berechtigung und Validierung]
Auth --> Handler[Commands und Queries]
Handler --> Sync[Status-Synchronisierung]
Timer[Hintergrunddienst] --> Sync
Sync --> Domain[Geräte und Einstellungen]
Sync --> Outbox[Persistente Versandaufträge]
Domain --> Repo[Repository und Unit of Work]
Repo --> DB[(PostgreSQL)]
Outbox --> DB
Timer --> Outbox
Outbox --> Mail[SMTP-Versand]
```

# Tests

### Automatisierte Validierung
- Domain-xUnit-Tests für sämtliche Statusprioritäten, Sperrursachen, Ausmusterung, Monatsenden, Schaltjahre, Null-Vorwarnung, 45/75 Tage und den Fälligkeitstag; Berechnungszweige vollständig abdecken und Abdeckung messen.
- Handler-/Validator-/Specification-Tests mit Moq für jede Berechtigung, ungültige Werte, alte und gleich datierte Prüfungen, Intervalländerungen, deutsche Fehler, Filter, Sortierung und Paging.
- Kategorie-Domain-/Anwendungstests für eindeutige Bezeichnungen, Berechtigungen, Gerätezuordnung, das Verhindern ungültiger Löschungen und die Migration vorhandener Kategoriebezeichnungen; bUnit-Tests für den geschützten Optionenbereich und die Auswahl im Formular.
- PostgreSQL-Integrationstests für Migration und Initialwerte, eindeutige Inventarnummern bei parallelen Schreibzugriffen, transaktionale Cacheaktualisierung und gleichzeitige Prüfungs-/Einstellungsänderungen; Tests mit injizierter Uhr für Berliner Tageswechsel und sofortige Auswirkungen neuer Einstellungen.
- Benachrichtigungstests für Eintritt in beide Status, Anlage, Änderungen, Tageswechsel, Einstellungen, erneuten Eintritt und unveränderten Status; ausgeschlossene Defekte/Ausmusterungen und veraltete Aufträge prüfen. Empfängerauswahl für aktive Benutzer, Administratoren, mehrfach zugeordnete Rollen und Rechteentzug überprüfen.
- PostgreSQL-Integrationstests für atomare Status-/Auftragsspeicherung, parallele Instanzen, eindeutige Aufträge, Lease-Ablauf und Neustart ergänzen; SMTP-Erfolg, Fehler und Wiederholung mit `IEmailSender`-Mock testen. Die verbleibende SMTP-Duplikatgrenze ausdrücklich prüfen beziehungsweise dokumentieren.
- bUnit-Tests für Navigation, getrennte Berechtigungen, Formulare, Prüfungs- und Ausmusterungsabläufe, globalen Hinweis und `[PersistentState]`; zusätzlich einen echten Interactive-Server-Reconnect beziehungsweise Pause/Wiederaufnahme automatisiert prüfen, da ein Attribut allein keinen Reconnect nachweist.
- Betroffene Testprojekte mit aktivierten Nullable- und Warning-as-error-Einstellungen ausführen; Build und Änderungen prüfen. PostgreSQL-Tests bei fehlender Testverbindung ausdrücklich als nicht ausgeführt melden.
- Erfassungsablauf automatisiert durchspielen; die geforderte Erfassungszeit unter einer Minute ist ohne menschlichen Usability-Test nicht belastbar nachweisbar.

# Delivery Steps

### ✓ Step 1: Gerätedomäne und Prüfregeln modellieren
Das Geräteaggregat bildet Stammdaten, Prüfhistorie und Statusregeln deterministisch ab.
- `MedicalDevice`, `DeviceInspection`, Wertobjekte und zentrale Einstellungen in `SanApp.Domain/MedicalDevices/` implementieren.
- Unabhängige Sperrgründe, irreversible Ausmusterung, chronologische Prüfungserfassung und Fälligkeitsberechnung festlegen.
- Domain-Tests für alle Statusprioritäten und Berechnungszweige einschließlich Monatsende und Schaltjahr ergänzen.

### ✓ Step 2: Speicherung und Geräteverwaltung implementieren
Geräte und Einstellungen werden transaktional und gegen doppelte Inventarnummern geschützt gespeichert.
- EF-Konfigurationen, `AppDbContext`, Singleton-Einstellungen, Migration und eindeutigen normalisierten Inventarnummernindex ergänzen.
- Fünf Permissions in `PermissionCatalog` aufnehmen und Administrator-Seeding prüfen.
- Create-, Update-, Lock-, Unlock- und Decommission-Commands mit Validatoren, Handler-Autorisierung und deutschen Fehlern implementieren.
- Handler- und PostgreSQL-Tests für Validierung, Rechte, Sperren, Ausmusterung und parallele Duplikate ergänzen.

### ✓ Step 3: Prüfungen und konsistente Statusabfragen umsetzen
Prüfungen aktualisieren Historie und Fristen; alle Geräteabfragen verwenden einen tagesaktuellen Statuscache.
- `RecordDeviceInspectionCommand` samt Validierung, Berechnung und prüfbedingter Sperrlogik implementieren.
- Berliner Uhr, transaktionale Statussynchronisierung und gemeinsamen PostgreSQL-Sperrpfad für alle relevanten Lese- und Schreibvorgänge ergänzen.
- Geräte- und Detailqueries mit Filter-, Paging- und Historien-Specifications sowie Results implementieren.
- Domain-, Handler-, Specification- und Integrationstests für Tageswechsel, Prüfreihenfolge, Statusgrenzen und Nebenläufigkeit ergänzen.

### ✓ Step 4: Einstellungen und Fälligkeitshinweise bereitstellen
Berechtigte Benutzer können zentrale Prüfwerte ändern und aktuelle Fälligkeiten abfragen.
- Einstellungs-Commands und -Queries für Vorwarnzeit und Standardintervall ergänzen; Statuscache bei Änderungen konsistent invalidieren beziehungsweise aktualisieren.
- Benachrichtigungsquery und Specification auf führende Status „Bald fällig“ und „Überfällig / Gesperrt“ beschränken.
- Isolierte Berechtigungen sowie Tests für sofortige Einstellungswirkung, Ausschlüsse und parallele Aktualisierung ergänzen.

### ✓ Step 5: Persistente E-Mail-Benachrichtigungen zustellen
Berechtigte aktive Benutzer erhalten bei relevanten Statuswechseln dauerhaft abgesicherte E-Mail-Aufträge.
- Statusübergänge und eindeutige Empfängeraufträge in derselben Transaktion speichern; Rollenrechte einschließlich Administratoren und aktive Benutzer berücksichtigen.
- Hintergrunddienst für regelmäßige Statussynchronisierung und atomar geleaste Auftragsverarbeitung in `SanApp.Web` registrieren.
- Vor Versand Rechte und Aktualität erneut prüfen; `IEmailSender` mit Wiederholung und protokollierter Fehlerbehandlung verwenden.
- Tests für Statuswechsel, Berechtigungsentzug, Mehrfachinstanzen, Neustart und SMTP-Fehler ergänzen; mögliche Duplikate nach SMTP-Erfolg dokumentieren.

### ✓ Step 6: Geräteoberfläche und Zustandserhaltung integrieren
Die deutsche MudBlazor-Oberfläche unterstützt Geräte-, Prüfungs-, Einstellungs- und Hinweisabläufe.
- Interaktive Seiten und rechtsspezifische Navigation für Übersicht, Details, Bearbeitung, Prüfungen, Einstellungen und Fälligkeitshinweise ergänzen.
- Einen regelmäßig aktualisierten, berechtigungsgeschützten Hinweisbereich im bestehenden statischen `MainLayout.razor` bereitstellen.
- `[PersistentState]` für Filter und bearbeitbare Formulardaten sowie regelmäßige Aktualisierung aktiver Statusansichten integrieren.
- bUnit- und automatisierte Reconnect-Tests ergänzen; betroffene Testprojekte und Build ausführen und gegebenenfalls fehlende PostgreSQL-Testvoraussetzungen melden.

### ✓ Step 7: Gerätekategorien als Nachschlagewerte verwalten
Geräte verwenden persistierte, konfigurierbare Kategorien, die im Bereich „Medizinische Geräte“ der zentralen Einstellungen gepflegt werden.
- Kategorieentität, Anwendungsbefehle/-abfragen, Validierung, `.Configure`-Autorisierung und EF-Konfiguration ergänzen; doppelte normalisierte Bezeichnungen verhindern.
- Bestehende Geräte-Kategorietexte per Migration verlustfrei in Kategorieeinträge überführen und die Geräte auf stabile Kategorie-IDs umstellen.
- Kategoriepflege-Oberfläche ergänzen; Erfassungs-/Bearbeitungsformulare und Filter auf auswählbare Kategorien umstellen.
- Domain-, Handler-, SQLite- und bUnit-Tests für Rechte, Auswahl, Umbenennen/Deaktivieren und Datenintegrität ausgeführt; der PostgreSQL-Migrationstest zur Altbestandsübernahme ist wegen der nicht erreichbaren Testinstanz `127.0.0.1:53334` offen.

### ✓ Step 8: Inventarnummern automatisch vergeben
Neue Geräte erhalten eine eindeutige, unveränderbare und fortlaufende Inventarnummer im Format `MED-000001`; bestehende Nummern bleiben erhalten.
- Persistente nebenläufigkeitssichere Nummernvergabe ergänzen und mit dem vorhandenen eindeutigen Datenbankindex absichern.
- Geräteanlage und UI so umstellen, dass der Server die Nummer vergibt, das Formular den Automatismus unveränderbar ankündigt und nach dem Speichern die vergebene Nummer anzeigt.
- Tests für Format, fortlaufende Vergabe, vorhandene Nummern, Berechtigungsgrenzen und konkurrierende Neuanlagen ergänzen.

### ✓ Step 9: Geräteeinstellungen in zentrale Optionen integrieren
Eine zentrale, an Visual Studio erinnernde Einstellungsoberfläche bündelt Geräteeinstellungen und Kategorien unter „Medizinische Geräte“.
- Gemeinsame Optionen-Navigation mit linker Bereichsauswahl und passendem Inhaltsbereich aufbauen; Geräteeinstellungen und Kategorienpflege darin zugänglich machen.
- Navigation aus der Geräteverwaltung auf den zentralen Einstellungsbereich umstellen und die bestehende `MedicalDevices.Configure`-Autorisierung beibehalten.
- Bestehende Werte, Formulare, Zustandswahrung und Kategoriepflege erhalten sowie responsive Darstellung und Navigation mit bUnit testen.

### ✓ Step 10: Einstellungen für alle angemeldeten Benutzer zugänglich machen
Der Einstellungsstart ist ein eigenständiger Navigationspunkt; einzelne Bereiche bleiben nach den zugehörigen Rechten gefiltert und geschützt.
- Allgemeine Einstellungsübersicht von den konfigurationsgeschützten Gerätebereichen trennen und nur angemeldeten Benutzern zugänglich machen.
- Eigenständigen Navigationseintrag außerhalb der Geräteverwaltung ergänzen; Optionenbereiche und Links nur bei passender Berechtigung anzeigen.
- Direkte Routen und schreibende Aktionen weiterhin serverseitig mit `MedicalDevices.Configure` schützen; bUnit-Tests für angemeldete Benutzer mit und ohne Fachberechtigung ergänzen.