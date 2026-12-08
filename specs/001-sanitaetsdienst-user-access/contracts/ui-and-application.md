# UI- und Application-Verträge

Diese Feature-Schnittstellen sind interne Verträge zwischen der deutschen Blazor-Oberfläche und der Application-Schicht. Es gibt für dieses Feature keine REST-API.

## Bereiche und Zugriffsrechte

| Bereich | Sichtbare Seite/Aktion | Erforderliches Recht |
|---|---|---|
| Einstieg | Anmeldung, Abmeldung, Passwort vergessen, Einladung aktivieren, Passwort neu setzen | öffentlich, soweit Token-/Kontoprüfung dies erlaubt |
| Übersicht | Start-/Übersichtsbereich | angemeldet |
| Benutzer | Benutzerliste und Profildetails | `Users.View` |
| Benutzer | Benutzer anlegen, bearbeiten, sperren, entsperren, löschen und Einladung erneut senden | `Users.Manage` |
| Rollen | Rollenliste und Details | `Roles.View` |
| Rollen | Rolle anlegen/bearbeiten/löschen und Benutzern zuweisen | `Roles.Manage` |
| Rechte | Rechtekatalog ansehen | `Permissions.View` |
| Rechte | Rechte Rollen zuweisen | `Permissions.Manage` |

Die Navigation blendet nicht erlaubte Bereiche aus. Jeder Seitenaufruf und jede schreibende oder lesende Application-Operation prüft die Berechtigung erneut. Die Administrator-Rolle besitzt alle Katalogrechte. Rechte mehrerer Rollen werden addiert.

## Deutsche Interaktionsverträge

- Alle Seiten, Labels, Status, Bestätigungen, Validierungs- und Fehlermeldungen sind Deutsch.
- Kontoerstellung ist ausschließlich für Benutzer mit `Users.Manage` möglich; es gibt keine Selbstregistrierung.
- Benutzerlöschung benötigt eine explizite Bestätigung und zeigt vor Ausführung die Kontosperre der letzten Administratoridentität. Eine bestätigte Löschung entfernt Konto, Profil, Rollenzuweisungen und Einladungsdaten vollständig; Aufbewahrungsausnahmen werden nicht von dieser Anwendung verwaltet.
- Beim ersten Zugang mit dem konfigurierten Bootstrap-Passwort muss der initiale Administrator sein Passwort ändern; bis dahin ist nur dieser Passwortwechsel erlaubt. Eingeladene Benutzer legen ihr Passwort bereits bei der Aktivierung fest.
- Einladungslinks haben standardmäßig eine konfigurierbare Gültigkeit von 72 Stunden; Passwort-Reset-Links standardmäßig eine Stunde. Beide sind einmalig verwendbar.
- Passwörter bei Einladung, Bootstrap-Passwortwechsel und Reset müssen mindestens 12 Zeichen sowie je einen Großbuchstaben, Kleinbuchstaben, eine Zahl und ein Sonderzeichen enthalten. Ungültige Eingaben werden mit deutschen Validierungsmeldungen abgewiesen; eine Einladung aktiviert das Konto erst nach erfolgreicher Passwortvalidierung.
- Fehlgeschlagene E-Mail-Zustellung ist sichtbar als fehlgeschlagen und bietet berechtigten Verwaltern erneuten Versand.
- Passwort-Reset gibt für bekannte und unbekannte E-Mail-Adressen dieselbe neutrale Bestätigung aus.
- Reset-Anforderungen sind gemäß Repository-Konfiguration je normalisierter Konto-E-Mail auf drei und je vertrauenswürdiger direkter Client-IP auf zehn pro rollierendem 60-Minuten-Fenster begrenzt. Ist der gemeinsame Zählspeicher nicht verfügbar, wird keine E-Mail ausgelöst und die neutrale Bestätigung bleibt unverändert.
- Einladungs-/Reset-Token und Kennwörter werden nie in Logs oder persistiertem UI-Zustand ausgegeben.

## Application CQRS-Verträge

Alle Typen sind englisch benannt und nutzen die vorgeschriebenen Postfixe. Alle Handler liefern Result-Objekte für reguläre Erfolgs- und Fehlerfälle. Cortex.Mediator 3.1.2 ist der ausschließliche Dispatcher.

### Commands (Auswahl)

- `CreateProgramUserCommand` → `CreateProgramUserResult`
- `UpdateProgramUserProfileCommand` → `UpdateProgramUserResult`
- `LockProgramUserCommand` / `UnlockProgramUserCommand` → `OperationResult`
- `DeleteProgramUserCommand` → `OperationResult`
- `ResendUserInvitationCommand` → `ResendUserInvitationResult`
- `AcceptUserInvitationCommand` → `AcceptUserInvitationResult`
- `CreateRoleCommand`, `UpdateRoleCommand`, `DeleteRoleCommand` → `RoleResult` / `OperationResult`
- `AssignRoleToUserCommand` / `RemoveRoleFromUserCommand` → `OperationResult`
- `GrantPermissionToRoleCommand` / `RevokePermissionFromRoleCommand` → `OperationResult`
- `RequestPasswordResetCommand` → neutrale `PasswordResetRequestResult`
- `CompletePasswordResetCommand` → `OperationResult`

### Queries (Auswahl)

- `GetProgramUsersQuery` → `ProgramUserListResult`
- `GetProgramUserByIdQuery` → `ProgramUserDetailsResult`
- `GetRolesQuery` → `RoleListResult`
- `GetRoleByIdQuery` → `RoleDetailsResult`
- `GetPermissionsQuery` → `PermissionListResult`
- `GetCurrentUserPermissionsQuery` → `CurrentUserPermissionsResult`

Jeder Handler hat einen gleichnamigen `<CommandOrQueryName>Handler`; Eingaben erhalten `<TargetName>Validator`. Komplexe Such-, Filter-, Sortier- und Paging-Kriterien werden als Specifications an Repository-Abstraktionen übergeben. FluentValidation läuft automatisiert als Cortex.Mediator-Pipeline-Behavior.

## E-Mail-Transportvertrag

Infrastructure implementiert den Versandvertrag für SMTP gemäß Repository-Konfiguration. Der Vertrag akzeptiert nur Empfängeradresse, Nachrichtenzweck und lokalisierte Vorlage-/Linkdaten. Geheimnisse und vollständige Token dürfen weder in Telemetrie noch in Fehlerdetails protokolliert werden. Versandfehler sind explizite Result-Fehler und dürfen kein Konto aktivieren oder eine erfolgreiche Einladung vortäuschen.
