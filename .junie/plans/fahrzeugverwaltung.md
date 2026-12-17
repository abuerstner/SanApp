---
sessionId: session-261215-180150-1ip8
---

# Requirements

### Ziel
Eine berechtigungsgesteuerte Fahrzeugverwaltung für Einsatzfahrzeuge und dynamische Fahrzeugtypen mit Stammdaten, Wartungs-/HU-Historie, Kilometerständen, automatischer Einsatzstatuslogik, Geräteverlastung und Fälligkeitshinweisen.

### Umfang und Abnahmekriterien
- Fahrzeuge mit eindeutigen Kennzeichen, Funkrufnamen, Typ, Hersteller/Modell, Baujahr/Erstzulassung, Kilometerstand und nächsten Wartungs-/HU-Terminen anlegen, suchen, filtern, bearbeiten, sperren/entsperren und ausmustern.
- Fahrzeugtypen initial mit RTW, KTW, NotfallKTW, NEF und Mannschaftstransportwagen bereitstellen; Typen erweiterbar und deaktivierbar, aber bei zugeordneten Fahrzeugen nicht hart löschbar.
- Wartungen, Reparaturen und HU/TÜV mit Datum, Werkstatt/Art, Kilometerstand, Ergebnis/Bemerkungen und nächstem Termin historisieren; Kilometerstände samt Historie erfassen und chronologische Rückschritte verhindern.
- Status deterministisch priorisieren: Ausgemustert bleibt nicht überwacht; sonst führen manuelle Sperre oder fällige/überfällige HU zu „In Werkstatt / Gesperrt“, fällige Wartung zu „Bedingt einsatzbereit“, andernfalls „Einsatzbereit“.
- Medizinische Geräte aus Fahrzeug- und Geräteansicht zuweisen, umhängen oder entfernen; Fahrzeugausmusterung darf keine Gerätezuordnungen zurücklassen.
- Fälligkeitshinweise für berechtigte Benutzer und zentral konfigurierbarer Vorwarnzeitraum (Standard zwei Monate).
- Individuelle Bilder für Geräte und Fahrzeuge hochladen und in Übersichten als Thumbnail anzeigen; Fahrzeugtypen und Gerätekategorien liefern je ein Standardbild aus `Pictures`, wenn kein individuelles Bild gesetzt ist.
- Fahrzeugtypen besitzen eine Bildeigenschaft; initiale Gerätekategorien umfassen Absaugpumpe, Beatmungsgerät, EKG/Defi und Pulsoxi und werden mit ihren Standardbildern geseedet.
- Permissions: `Vehicles.View`, `Vehicles.Manage`, `Vehicles.Maintain`, `Vehicles.Configure`, `Vehicles.Notifications`; Administratoren erhalten wie im bestehenden Modell Vollzugriff.
- UI-Texte Deutsch; C#-Bezeichner Englisch; MudBlazor mit komponentenweitem `@rendermode InteractiveServer` und `[PersistentState]` für relevante UI-Zustände.

### Außerhalb des Umfangs
- Fahrzeugzuordnung zu Sanitätsdiensten/Veranstaltungen; das Modell soll dafür erweiterbar bleiben.
- Externe E-Mail-/Push-Benachrichtigungen: spezifiziert sind Hinweise innerhalb der Anwendung.

# Technical Design

### Bestehende Architektur
- `SanApp.Domain/MedicalDevices/MedicalDevice.cs` und `DeviceLocationAssignment.cs` zeigen Aggregate-/Value-Object-Validierung; `DeviceAssignmentType.Vehicle` existiert bereits.
- `SanApp.Application/MedicalDevices/UpdateMedicalDeviceCommandHandler.cs` speichert Geräte-Standortänderungen im `IRepository`/`IUnitOfWork`-Transaktionsmuster. `MedicalDeviceConfiguration.cs` mappt den Standort als Owned Type, derzeit ohne Vehicle-Fremdschlüssel.
- `MedicalDeviceStatusSynchronizer.cs` synchronisiert datums- und einstellungsabhängige Statuswerte; `GetDueAndOverdueMedicalDevicesQueryHandler.cs` und `MedicalDeviceNotificationBanner.razor` liefern das bestehende Muster für geschützte Fristabfragen und Hinweise.
- `PermissionCatalog.cs` sowie `IdentitySeeder.cs` verwalten Rechte und Administratorvollzugriff. `MedicalDevices.razor` nutzt `[PersistentState]`; `MedicalDeviceCircuitReconnectTests.cs` testet Circuit-Reconnect-Verhalten.

### Architekturentscheidung und Änderungen
- `Vehicle` wird ein Domain-Aggregat mit getrennten `VehicleType`- und `VehicleSettings`-Konfigurationen, Wartungs-/Prüfhistorie und Kilometerstandseinträgen. Fahrzeugstatus und Fristpriorität werden in der Domain zentral und testbar berechnet; eine Synchronisierung folgt dem Muster `MedicalDeviceStatusSynchronizer`.
- Gerätezuordnung verwendet ausdrücklich die gewählte bestehende Form: `DeviceLocationAssignment` mit Typ `Vehicle`, lesbarem Fahrzeuglabel und Fahrzeug-ID in `Reference`; es wird kein FK und keine zweite persistierte Zuordnungsliste eingeführt. Das Gerät bleibt Quelle der aktuellen Standortzuordnung; Fahrzeugdetailabfragen finden Geräte über diese Referenz. Zuordnungsänderungen aus beiden Ansichten laufen über transaktionale Mediator-Commands und aktualisieren denselben Standortwert.
- Application-Schicht erhält Commands, Queries, FluentValidation-Validatoren, Result-DTOs und Specifications für Fahrzeug-/Typverwaltung, Historie, Geräte am Fahrzeug, Warnungseinstellungen und fällige Fahrzeuge. Autorisierung erfolgt in Handlern zusätzlich zu UI-Policies; Repository, Unit of Work, Result-Pattern und Cortex.Mediator bleiben verbindlich.
- Infrastructure ergänzt EF-Konfigurationen, Migration und initiale Fahrzeugtyp-/Einstellungsdaten. Ausgemusterte Fahrzeuge werden von Statussynchronisierung und Fälligkeitsabfragen ausgeschlossen; eine Ausmusterung muss zugeordnete Geräte vor Abschluss sauber entkoppeln.
- Individuelle Fahrzeug-/Gerätebilder werden als verwaltete Bilddaten persistiert und über sichere, größen-/formatbegrenzte Uploads gepflegt; Fahrzeugtypen und Gerätekategorien referenzieren Standardbilder aus bereitgestellten `Pictures`-Assets. Listen verwenden das individuelle Bild mit Standardbild-Fallback.
- MudBlazor-Seiten und -Komponenten ergänzen Fahrzeugübersicht, Details, Bearbeitung, Wartungs-/Kilometerstandsaktionen, Typkonfiguration und Vorwarneinstellungen. Der vorhandene Geräte-Editfluss erhält eine Fahrzeugauswahl; Fahrzeug- und Geräteansichten zeigen konsistente Verlastung. Filter, Tab und Dialogzustände werden persistent gehalten.

### Komponentenfluss
```mermaid
graph LR
  UI[Vehicle and device pages] --> M[Mediator commands and queries]
  M --> A[Authorization and validation]
  A --> D[Vehicle aggregate and repositories]
  A --> L[MedicalDevice location assignment]
  D --> S[Status and due specifications]
  L --> S
  S --> N[Authorized notice banner]
```

### Zentrale Vertrags-/Statusregeln
- Domain-Status: `Operational`, `ConditionallyOperational`, `Locked`, `Decommissioned` (deutsche Anzeigenamen); HU-Fälligkeit am oder vor dem aktuellen Datum sperrt und hat Vorrang vor Wartungsfälligkeit.
- `RecordVehicleMaintenanceCommand` aktualisiert je nach Wartungs-/HU-Art die korrekte nächste Frist und den aktuellen Kilometerstand; Validierung lehnt einen Kilometerstand unter einem chronologisch früheren Eintrag ab.
- `MedicalDevicesByVehicleIdSpecification` interpretiert die `Reference`-GUID der Gerätezuordnung; ungültige oder nicht aktive Fahrzeuge können nicht neu zugewiesen werden.
- Vor dem Ausmustern werden zugeordnete Geräte angezeigt und die Zuordnung muss explizit bereinigt werden, sodass keine Geräte auf dem ausgemusterten Fahrzeug verbleiben.

# Testing

### Validierung
- Domain-Unit-Tests für Kennzeichen-/Typvalidierung, Statuspriorität und -grenzen, manuelle Sperre/Ausmusterung, Terminupdates sowie chronologische Kilometerstände.
- Application-Tests mit xUnit/Moq für Handler, Permissions, Validatoren, Specifications, Ergebnisfehler, Gerätezuteilung von beiden Seiten, Typ-Löschschutz und Fälligkeitswarnungen.
- Infrastructure-Tests für EF-Mapping, Migration, Eindeutigkeit des Kennzeichens, Seed-Daten und Speicherung der Fahrzeugreferenz in Geräte-Standortangaben.
- bUnit/UI-Tests für deutsche Texte, Policies, Fahrzeugfilter/-details, Wartungsaktionen, Gerätezuordnung, Warnungsrechte und persistierte Filter/Tabs/Dialoge; Reconnect-Test analog zu `MedicalDeviceCircuitReconnectTests.cs`.
- Gesamte Lösung mit aktivierten Nullable-Checks bauen und Testprojekte ausführen; keine Compiler-Warnings akzeptieren.

# Delivery Steps

### ✓ Step 1: Fahrzeugdomäne und Persistenzgrundlage ergänzen
Das Fahrzeugmodell mit Historien, Fahrzeugtypen und zentralen Warnungseinstellungen ist persistierbar und bildet die Statusregeln in der Domain ab.
- Neue Domain-Modelle unter `SanApp.Domain/Vehicles` für `Vehicle`, `VehicleType`, Wartungs-/HU-Einträge, Kilometerstandseinträge und Einstellungen ergänzen.
- Statusauswertung samt Vorrang von Ausmusterung, Sperre und HU-Fälligkeit gegenüber Wartungsfälligkeit definieren und mit festem Datumszugriff testbar machen.
- EF-Konfiguration, eindeutigen normalisierten Kennzeichenindex, Migration sowie Startdaten für RTW, KTW, NotfallKTW, NEF, Mannschaftstransportwagen und zwei Monate Vorwarnzeit ergänzen.
- Domain- und Persistenztests für Statusgrenzen, Chronologie, Constraints und Startdaten ergänzen.

### ✓ Step 2: Fahrzeug- und Geräteworkflows in der Application-Schicht implementieren
Mediator-Commands und -Queries decken Fahrzeug-/Typverwaltung, Wartung, Kilometerstand und Geräteverlastung mit validierten Berechtigungsgrenzen ab.
- `SanApp.Application/Vehicles` nach den vorhandenen Medical-Device-Mustern um Commands, Handler, FluentValidation-Validatoren, Result-DTOs und Specifications ergänzen.
- CRUD, Sperren/Entsperren, Ausmustern, Wartungs-/HU-Einträge, Kilometerstände, Listenfilter, Details, Fälligkeitsabfragen und Warnungseinstellungen abbilden.
- Die Rechte `Vehicles.*` im `PermissionCatalog` ergänzen und durch Handler-Autorisierung sowie Administrator-Seeding in `IdentitySeeder` wirksam machen.
- Fahrzeugzuweisung über `DeviceLocationAssignment(Type=Vehicle, Reference=VehicleId)` unterstützen; Wechsel/Entfernung ändern dieselbe Geräte-Standortangabe transaktional. Tests decken Rechte, Konflikte, unbekannte Fahrzeuge, verwendete Typen und Fälligkeitsresultate ab.

### ✓ Step 3: Fahrzeugübersicht, Details und Stammdatenverwaltung bereitstellen
Berechtigte Benutzer können Fahrzeugbestand und Fahrzeugtypen über die bestehenden Blazor-/MudBlazor-Konventionen verwalten.
- Fahrzeugliste mit Suche, Status-/Typfiltern, Sortierung und Paging sowie Detailansicht mit Stammdaten und Status implementieren.
- Erstellen/Bearbeiten, Sperren/Entsperren und Ausmustern mit deutschen Validierungs- und Konfliktmeldungen anbinden.
- Fahrzeugtypverwaltung mit Deaktivierung und Schutz verwendeter Typen ergänzen.
- Seiten im komponentenweiten `@rendermode InteractiveServer` ausführen, Policies anwenden und Listen-/Tab-/Dialogzustände mit `[PersistentState]` absichern; bUnit-Tests hinzufügen.

### ✓ Step 4: Historie, Geräteeinbindung und Fristenhinweise integrieren
Fahrzeughistorien, bidirektionale Geräteverlastung und berechtigungsgesteuerte Wartungs-/HU-Hinweise funktionieren im vollständigen UI-Flow.
- Detailansicht um Wartungs-/HU-/Reparaturhistorie und Kilometerstandsverlauf ergänzen; Eingabeaktionen binden die Status- und Fristenregeln an.
- Geräte in Fahrzeugdetails nach `DeviceLocationAssignment.Reference` auflisten und in der Geräteverwaltung eine Fahrzeugauswahl bereitstellen; Ausmusterungsdialog zeigt und bereinigt alle betroffenen Zuordnungen.
- Fahrzeug-Warnungseinstellungen und Due/Overdue-Ansicht bzw. Banner analog zu `MedicalDeviceNotificationBanner.razor` anbinden; Hinweise nur für `Vehicles.Notifications` anzeigen.
- Application-/bUnit- und Reconnect-Tests für beidseitige Geräteänderungen, Rechte, Vorwarnzeitraum, ausgeschlossene ausgemusterte Fahrzeuge und persistente UI-Zustände ergänzen; Lösung mit aktiviertem Nullable prüfen.

### ✓ Step 5: Bildverwaltung für Fahrzeuge, Geräte und Typen ergänzen
Individuelle Fahrzeug- und Gerätebilder können hochgeladen und in den Übersichten angezeigt werden; Typ- und Kategorie-Standardbilder stammen aus den Solution-Assets und greifen als Fallback.
- Assets im Ordner `Pictures` inventarisieren und passend zu den fünf Fahrzeugtypen sowie vier initialen Gerätekategorien zuordnen.
- Fahrzeugtypen und Gerätekategorien um persistierbare Standardbild-Eigenschaften erweitern und Seed-Daten samt Migration aktualisieren.
- Upload und Speicherung individueller Bilder für Fahrzeug- und Gerätestammdaten gemäß bestehenden UI-/Application-/Persistence-Konventionen implementieren, mit Format-/Größenvalidierung.
- Fahrzeug- und Geräteübersichten zeigen Thumbnails individueller Bilder oder das jeweilige Typ-/Kategorie-Standardbild; Detail-/Bearbeitungsformulare unterstützen Bildauswahl und -pflege.
- Domain/Application-/Infrastructure-/UI-Tests für Uploadvalidierung, Fallbacks, Seed-Daten und Thumbnail-Ausgabe ergänzen und relevante Testprojekte ausführen.