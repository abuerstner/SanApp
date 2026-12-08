# Data Model: Programm-Benutzer, Rollen und Rechte

## Überblick und Persistenzgrenzen

Persistente Modelle werden ausschließlich durch EF Core in `SanApp.Infrastructure` gespeichert. Domain-Objekte und Value Objects enthalten Fachregeln; Application referenziert Domain und orchestriert Anwendungsfälle. ASP.NET Core Identity hält Authentifizierungsdaten und wird nur über Infrastructure-Adapter angesprochen. Relationale Zuordnungen müssen über eindeutige Fremdschlüssel und geeignete Transaktionen konsistent bleiben.

## Domain-Driven Design Modell

- `ProgramUser` und `Role` sind Aggregate Roots. `ProgramUser` verantwortet Profil, Kontostatus und
  Einladungslebenszyklus; `Role` verantwortet Name, Schutzstatus und positive Rechtezuweisungen.
- `EmailAddress` und `PermissionKey` sind unveränderliche Value Objects mit normalisierten,
  validierten Werten. Identity-Zugangsdaten liegen außerhalb dieser Aggregate im Infrastructure-
  Identity-Store.
- Framework-unabhängige Domain Events bilden Einladungsanlage/-annahme, Benutzersperrung/-entsperrung
  und Rechtezuweisung/-entzug ab. Ein Dispatcher in einer äußeren Schicht veröffentlicht sie nach
  Commit der Aggregatänderung über Cortex.Mediator; Domain referenziert Cortex.Mediator nicht.
- Der Domain Service `AdministratorAccessPolicy` bewertet Änderungsvorschläge anhand der Invariante,
  dass mindestens ein aktiver Benutzer die Administrator-Rolle behält. Application übergibt
  transaktional konsistente Fakten aus Infrastructure; Persistenz und Nebenläufigkeit bleiben
  außerhalb der Domain.

## Entitäten

### Programm-Benutzer (`ProgramUser`)

- **Zweck**: Loginberechtigter Systemnutzer; ausdrücklich getrennt von einem Helfer.
- **Felder**: `Id`; `Email` (`EmailAddress`, erforderlich, normalisiert und eindeutig); `FirstName` (erforderlich); `LastName` (erforderlich); `Status` (`Invited`, `Active`, `Locked`); `CreatedAtUtc`; `UpdatedAtUtc`; `IdentityUserId` (eindeutige Referenz auf den Identity-Zugang).
- **Regeln**: Nur E-Mail, Vorname und Nachname sind fachliche Profilangaben. Einladung ist Voraussetzung für die erste Aktivierung. Eine gesperrte Person kann sich nicht authentifizieren oder geschützte Aktionen ausführen. Passwort-Reset entfernt keine Sperre. `ProgramUser` ist die fachliche Quelle für E-Mail und Namen; die für Identity notwendige Login-E-Mail wird transaktional synchron gehalten.
- **Löschung**: Eine berechtigte Löschung entfernt Zugang, Profil, Rollen- und Einladungsdaten vollständig. Diese Funktion unterstützt keine Aufbewahrungsausnahmen; gesetzliche Aufbewahrungspflichten sind außerhalb der Anwendung zu erfüllen. Das letzte aktive Administratorkonto ist nicht löschbar.

### Identity-Zugang (`SanAppIdentityUser`)

- **Zweck**: ASP.NET-Core-Identity-Datensatz für Kennwort-Hash, normalisierte Loginadresse, E-Mail-Bestätigung, Sperrstatus, Security Stamp und Cookie-Validierung.
- **Felder**: Identity-Schlüssel; `ProgramUserId` (eindeutige Referenz); `Email`, `NormalizedEmail`, `UserName`, `NormalizedUserName`; `MustChangeBootstrapPassword`; Identity-Sicherheits- und Lockout-Felder.
- **Regeln**: `MustChangeBootstrapPassword` ist nur für das initiale Administratorkonto gesetzt und wird nach erfolgreichem Passwortwechsel gelöscht. Bis dahin sind andere geschützte Funktionen gesperrt. Eingeladene Benutzer setzen ihr eigenes Kennwort während der Aktivierung. Passwort-Reset-Tokens sind standardmäßig eine Stunde gültig; die Frist ist konfigurierbar. Für Einladung, Bootstrap-Passwortwechsel und Reset muss das Passwort mindestens 12 Zeichen, einen Großbuchstaben, einen Kleinbuchstaben, eine Zahl und ein Sonderzeichen enthalten. Kein Kennwort oder Token wird in `ProgramUser` oder UI-State dupliziert. Administrative Sperrung und Änderung wirksamer Rollen-/Rechtezuweisungen lösen eine Session-/Security-Stamp-Neuvalidierung aus.

### Rolle (`Role`)

- **Zweck**: Benannte Sammlung positiver Berechtigungen, die Programm-Benutzern zugewiesen wird.
- **Felder**: `Id`; `Name` (erforderlich, normalisiert und eindeutig); `IsSystemProtected`; `CreatedAtUtc`; `UpdatedAtUtc`.
- **Regeln**: Rollen sind zur Laufzeit anlegbar und bearbeitbar. Eine Rolle kann erst gelöscht werden, wenn keine Benutzerzuweisung mehr besteht. Rollen kennen keine expliziten Deny-/Verbotszuweisungen. Die Administrator-Rolle wird durch stabile Systemkennung geschützt, darf weder gelöscht noch umbenannt werden und umfasst alle im Katalog registrierten Rechte.

### Berechtigung (`Permission`)

- **Zweck**: Systemweit definierte, stabile Berechtigung für einen Verwaltungsbereich oder eine Aktion.
- **Felder**: `Key` (`PermissionKey`, stabil, englisch, eindeutig); `DisplayNameDe`; `DescriptionDe`; `IsActive`.
- **Regeln**: Der Katalog wird durch die Anwendung ausgeliefert und idempotent geseedet. Rechte werden nicht frei als beliebiger Text angelegt; spätere Fachbereiche fügen neue definierte Rechte hinzu. Die Administrator-Rolle erhält bei Initialisierung alle aktiven Katalogrechte.

### Rollen-Rechte-Zuordnung (`RolePermissionGrant`)

- **Felder**: `RoleId`; `PermissionKey`; eindeutiger zusammengesetzter Schlüssel.
- **Regeln**: Jede Zuordnung ist ausschließlich eine positive Erlaubnis. Effektive Rechte eines Benutzers entsprechen der eindeutigen Vereinigung aller gewährten Rechte seiner zugewiesenen Rollen. Es existiert keine Verbotsspalte oder Deny-Entscheidung.

### Benutzer-Rollen-Zuordnung (`ProgramUserRole`)

- **Felder**: `ProgramUserId`; `RoleId`; eindeutiger zusammengesetzter Schlüssel; `AssignedAtUtc`; optional `AssignedByUserId`.
- **Regeln**: Benutzer können mehrere Rollen besitzen. Das Entfernen einer Zuordnung darf nicht das letzte aktive Administratorkonto ohne Administrator-Rolle zurücklassen.

### Einladung (`UserInvitation`)

- **Felder**: `Id`; `ProgramUserId`; `Generation`; `CreatedAtUtc`; `ExpiresAtUtc`; `Status` (`Pending`, `Sent`, `DeliveryFailed`, `Accepted`, `Superseded`, `Expired`); `LastSentAtUtc`.
- **Regeln**: Die Standardgültigkeit beträgt 72 Stunden und ist konfigurierbar. Es gibt höchstens eine aktive Generation je noch nicht aktivierter Person. Neuer Versand setzt frühere Generationen auf `Superseded` und erzeugt einen neuen zeitlich begrenzten Link. Token-Werte werden nie persistiert; der Versandfehler wird nicht als Erfolg gemeldet. Die erfolgreiche Aktivierung setzt Status `Accepted` und aktiviert den Programm-Benutzer. Löschung des Benutzers entfernt sämtliche zugehörigen Einladungsmetadaten vollständig.

## Beziehungen

- `ProgramUser` 1 — 1 `SanAppIdentityUser`.
- `ProgramUser` n — m `Role` über `ProgramUserRole`.
- `Role` n — m `Permission` über `RolePermissionGrant`.
- `ProgramUser` 1 — n `UserInvitation`; höchstens eine Generation ist aktiv.

## Zustandsübergänge

- Programm-Benutzer: `Invited` → `Active` bei erfolgreicher Einladung und Passwortfestlegung; `Active` ↔ `Locked` durch berechtigte Verwaltung. Löschung ist ein terminaler, physischer Vorgang und kein persistierter Status; sie ist nur zulässig, wenn die Administrator-Invariante erfüllt ist.
- Einladung: `Pending` → `Sent` oder `DeliveryFailed`; `Sent` → `Accepted`, `Expired` oder `Superseded`; `DeliveryFailed` → neue Generation durch erneuten Versand. Abgelaufene/ersetzte Einladungen können nicht aktiviert werden.
- Rolle: Physische Löschung nur bei null Benutzerzuweisungen und wenn die Rolle nicht systemgeschützt ist.

## Unveränderliche Geschäftsregeln

1. Mindestens ein aktiver Programm-Benutzer besitzt stets die Administrator-Rolle.
2. Die Administrator-Rolle kann nicht gelöscht, umbenannt oder um aktive Rechte gebracht werden.
3. Effektive Rechte sind additiv; es gibt keine expliziten Verbote.
4. Jede Verwaltungsoperation prüft die erforderliche Berechtigung serverseitig.
5. Einladungs- und Reset-Token sowie Kennwörter sind Geheimnisse und werden nicht protokolliert oder als wiederherstellbarer UI-State gespeichert.
6. Eine Kontolöschung in dieser Anwendung entfernt alle zugehörigen Benutzer-, Rollen- und Einladungsdaten vollständig; gesetzliche Aufbewahrungspflichten liegen außerhalb des Anwendungsumfangs.
