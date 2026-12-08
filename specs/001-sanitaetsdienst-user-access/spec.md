# Feature Specification: Sanitätsdienst-Benutzer- und Rechteverwaltung

**Feature Branch**: `001-sanitaetsdienst-user-access`

**Created**: 2026-12-03

**Status**: Draft

**Input**: User description: "Erstelle auf Grundlage der bestehenden Projekt-Constitution eine Spezifikation für das Grundgerüst einer .NET 11 Blazor Web-App zur Verwaltung von Sanitätsdiensten. Der einzige funktionale Implementierungsumfang dieser Spezifikation ist die Benutzer-, Rollen- und Rechteverwaltung inklusive Grundgerüst, Authentifizierung und rechtlicher/funktionaler Abgrenzung zu späteren Ausbaustufen."

## Clarifications

### Session 2026-12-03

- Q: Wenn ein Programm-Benutzer mehreren Rollen zugewiesen ist, wie sollen deren Rechte zusammenwirken? → A: Rechte aller zugewiesenen Rollen werden ausschließlich addiert; ausdrückliche Verbote gibt es nicht.
- Q: Darf das letzte aktive Administratorkonto gesperrt oder ihm die Administrator-Rolle entzogen werden? → A: Änderungen, durch die kein aktives Administratorkonto verbleibt, werden verhindert.
- Q: Wie sollen personenbezogene Daten eines Programm-Benutzers behandelt werden, wenn sein Konto gelöscht wird? → A: Das Benutzerkonto und sämtliche personenbezogenen Profildaten vollständig löschen.
- Q: Wie soll eine geltende Aufbewahrungspflicht vor der Löschung eines Benutzerkontos bestätigt werden? → A: Diese Funktion unterstützt keine Aufbewahrungsausnahmen; die Kontolöschung erfolgt stets vollständig. Gesetzliche Aufbewahrungspflichten sind außerhalb der Anwendung zu erfüllen.
- Q: Für welche Benutzer soll nach der ersten Anmeldung ein zusätzlicher Passwortwechsel erzwungen werden? → A: Nur der initiale Administrator muss das konfigurierte Bootstrap-Passwort beim ersten Zugang ändern; eingeladene Benutzer legen ihr eigenes Passwort bei der Aktivierung fest.
- Q: Welche Passwortanforderungen sollen für Einladung, initialen Administrator-Passwortwechsel und Passwort-Reset gelten? → A: Mindestens 12 Zeichen sowie mindestens ein Großbuchstabe, ein Kleinbuchstabe, eine Zahl und ein Sonderzeichen.
- Q: Was soll bei einer nicht zugestellten oder abgelaufenen Einladung möglich sein? → A: Ein berechtigter Verwalter kann eine neue Einladung versenden; dadurch wird der vorherige Link ungültig.
- Q: Was soll geschehen, wenn ein Verwalter eine noch zugewiesene Rolle löschen möchte? → A: Die Rolle kann erst gelöscht werden, wenn sie keinem Programm-Benutzer mehr zugewiesen ist.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Sicherer Zugang und Anwendungsstart (Priority: P1)

Ein Administrator kann sich mit dem initial bereitgestellten Administratorkonto anmelden. Öffentliche Besucher können weder ein Konto erstellen noch geschützte Inhalte aufrufen. Nach der Anmeldung erhält der Benutzer einen deutschen Start- und Übersichtsbereich mit ausschließlich den Funktionen, für die er berechtigt ist.

**Why this priority**: Ein abgesicherter Zugang ist Voraussetzung für jede Benutzer- und Rechteverwaltung.

**Independent Test**: Mit einem initialisierten System lassen sich Anmeldung, Abmeldung, Zugriffsschutz und die Abwesenheit einer öffentlichen Registrierung unabhängig prüfen.

**Acceptance Scenarios**:

1. **Given** das System wurde initialisiert und ein Administratorkonto ist konfiguriert, **When** der Administrator gültige Zugangsdaten eingibt, **Then** wird er angemeldet und sieht den deutschen Übersichtsbereich.
2. **Given** ein nicht angemeldeter Besucher, **When** er eine geschützte Seite direkt aufruft, **Then** wird der Zugriff verweigert und eine deutsche Anmeldeaufforderung angezeigt.
3. **Given** ein öffentlicher Besucher, **When** er nach einer Möglichkeit zur Selbstregistrierung sucht oder eine Registrierungsadresse aufruft, **Then** kann er kein Konto erstellen.
4. **Given** ein angemeldeter Benutzer mit eingeschränkten Rechten, **When** die Navigation aufgebaut wird, **Then** werden nur die für ihn zulässigen Einträge angezeigt und direkte Aufrufe nicht erlaubter Bereiche ebenfalls abgewiesen.
5. **Given** das System wurde bereits initialisiert, **When** die Initialisierung erneut ausgeführt wird, **Then** entstehen keine doppelten Administrator-Konten, Rollen oder Rechte und die Administrator-Rolle behält alle definierten Rechte.
6. **Given** der initiale Administrator verwendet das konfigurierte Bootstrap-Passwort, **When** er sich zum ersten Mal anmeldet, **Then** muss er ein neues Passwort festlegen und kann bis dahin keine anderen geschützten Funktionen nutzen.
7. **Given** ein Benutzer hat einen nicht geheimen UI-Zustand, **When** seine Verbindung pausiert und wiederhergestellt wird, **Then** bleibt dieser Zustand erhalten und Zugangsdaten oder zeitlich begrenzte Zugangslinks werden nicht wiederhergestellt oder offengelegt.

---

### User Story 2 - Programm-Benutzer einladen und verwalten (Priority: P1)

Ein hierzu berechtigter Verwalter kann Programm-Benutzer mit E-Mail-Adresse, Vorname und Nachname anlegen. Der neue Benutzer erhält eine Einladung, aktiviert seinen Zugang und legt sein Passwort selbst fest. Verwalter können Benutzer sperren und entsperren; Helfer ohne App-Zugang werden dabei nicht als Benutzer angelegt oder verwaltet.

**Why this priority**: Der kontrollierte Zugang neuer Programm-Benutzer ermöglicht den sicheren Betrieb und vermeidet eine öffentliche Kontoerstellung.

**Independent Test**: Ein berechtigter Verwalter legt einen Benutzer an, der eingeladene Benutzer aktiviert das Konto, und der Verwalter sperrt und entsperrt es anschließend.

**Acceptance Scenarios**:

1. **Given** ein Verwalter mit Benutzerverwaltungsrecht, **When** er eine gültige E-Mail-Adresse sowie Vor- und Nachnamen eingibt und die Anlage bestätigt, **Then** wird ein einladungsbedürftiger Programm-Benutzer angelegt und eine Einladung versendet.
2. **Given** ein Benutzer mit gültiger Einladung, **When** er den Link innerhalb seiner Gültigkeit öffnet und ein Passwort mit mindestens 12 Zeichen sowie mindestens einem Großbuchstaben, Kleinbuchstaben, einer Zahl und einem Sonderzeichen festlegt, **Then** wird sein Zugang aktiviert und er kann sich anmelden.
3. **Given** ein Benutzer mit gültiger Einladung, **When** er ein Passwort festlegt, das eine dieser Anforderungen nicht erfüllt, **Then** wird das Passwort abgewiesen, der Zugang bleibt unaktiviert und eine deutsche Validierungsmeldung nennt die Anforderungen.
4. **Given** ein bereits verwendeter, ungültiger oder abgelaufener Einladungslink, **When** er geöffnet wird, **Then** wird der Zugang nicht aktiviert und eine verständliche deutsche Statusmeldung angezeigt.
5. **Given** ein gesperrter Benutzer, **When** er sich anmelden oder eine bereits angemeldete Sitzung weiterverwenden möchte, **Then** wird der Zugriff verhindert und die Sitzung spätestens beim nächsten geschützten Zugriff abgewiesen.
6. **Given** ein Benutzer mit Benutzerverwaltungsrecht, **When** er einen gesperrten Benutzer entsperrt, **Then** kann dieser sich wieder anmelden, sofern kein weiterer Sperrgrund besteht.
7. **Given** ein Benutzer ohne Benutzerverwaltungsrecht, **When** er Benutzerverwaltungsfunktionen direkt aufruft oder deren Aktionen auslöst, **Then** wird die Operation verweigert.
8. **Given** ein Verwalter mit Benutzerverwaltungsrecht möchte einen Programm-Benutzer löschen, **When** die Löschung bestätigt wird und kein Zugriffsschutz für das letzte Administratorkonto verletzt wird, **Then** werden Konto und sämtliche personenbezogenen Profildaten vollständig gelöscht.
9. **Given** die Einladung eines noch nicht aktivierten Benutzers wurde nicht zugestellt oder ist abgelaufen, **When** ein berechtigter Verwalter eine erneute Einladung veranlasst, **Then** wird eine neue Einladung versendet und der vorherige Einladungslink ungültig.

---

### User Story 3 - Rollen und Rechte verwalten (Priority: P2)

Ein hierzu berechtigter Verwalter kann Rollen erstellen, ändern und verwalten, Rechte einsehen und Rollen Rechte sowie Programm-Benutzern Rollen zuweisen. Die vordefinierte Administrator-Rolle bleibt geschützt und verfügt über alle aktuell verfügbaren Rechte.

**Why this priority**: Rollen und Rechte ermöglichen eine kontrollierte Delegation von Verwaltungsaufgaben über das Administratorkonto hinaus.

**Independent Test**: Ein berechtigter Verwalter erstellt eine Rolle, weist ihr Rechte zu, ordnet sie einem Benutzer zu und überprüft die daraus entstehenden Zugriffsrechte.

**Acceptance Scenarios**:

1. **Given** ein Benutzer mit Rollen- und Rechteverwaltungsrecht, **When** er eine neue Rolle anlegt und ihr erlaubte Rechte zuweist, **Then** wird diese Rolle für Benutzerzuweisungen verfügbar.
2. **Given** ein Benutzer mit Rollenverwaltungsrecht, **When** er einer Rolle Benutzerverwaltungsrecht zuweist, **Then** erhalten deren zugewiesene Benutzer die Benutzerverwaltungsfunktionen.
3. **Given** ein Benutzer ohne Rollen- und Rechteverwaltungsrecht, **When** er eine Rolle oder deren Rechte direkt ändern oder zuweisen möchte, **Then** wird die Aktion verweigert.
4. **Given** die Administrator-Rolle, **When** ein Verwalter Rollen verwaltet, **Then** kann die Administrator-Rolle weder umbenannt noch gelöscht oder so verändert werden, dass sie ihre geschützte Identität oder den Vollzugriff verliert.
5. **Given** eine Berechtigungsänderung für einen Benutzer, **When** dieser anschließend eine geschützte Funktion aufruft, **Then** wird der Zugriff anhand der aktuell wirksamen Rechte entschieden.
6. **Given** ein Benutzer erhält mehrere Rollen, **When** die wirksamen Rechte ermittelt werden, **Then** werden ausschließlich alle gewährten Rechte addiert und keine Rolle kann ein Recht ausdrücklich verbieten.
7. **Given** dem System wird ein neues gültiges Recht hinzugefügt, **When** die Systeminitialisierung ausgeführt wird, **Then** besitzt die Administrator-Rolle auch dieses Recht.
8. **Given** ein Benutzer möchte das letzte aktive Administratorkonto sperren, löschen oder dessen Administrator-Rolle entfernen, **When** er die Änderung bestätigt, **Then** wird sie abgewiesen und mindestens ein aktives Administratorkonto bleibt erhalten.
9. **Given** eine Rolle ist mindestens einem Programm-Benutzer zugewiesen, **When** ein Verwalter versucht, sie zu löschen, **Then** wird die Löschung abgewiesen und die Zuweisungen bleiben unverändert.
10. **Given** eine Rolle ist keinem Programm-Benutzer mehr zugewiesen, **When** ein berechtigter Verwalter sie löscht, **Then** wird sie gelöscht.

---

### User Story 4 - Zugang wiederherstellen (Priority: P2)

Ein Programm-Benutzer kann selbst einen Passwort-Reset anfordern und über einen zeitlich begrenzten Link ein neues Passwort festlegen. Die Rückmeldung verrät nicht, ob eine bestimmte E-Mail-Adresse als Benutzer registriert ist.

**Why this priority**: Benutzer können den Zugang wiederherstellen, ohne Administratoren einzuschalten oder vertrauliche Kontoinformationen preiszugeben.

**Independent Test**: Für ein aktives Konto wird ein Reset-Link angefordert und verwendet; außerdem werden ungültige Links sowie die einheitliche Antwort für bekannte und unbekannte Adressen geprüft.

**Acceptance Scenarios**:

1. **Given** ein Benutzer mit einem aktiven Konto, **When** er den Passwort-Reset anfordert und den gültigen Link verwendet, um ein Passwort mit mindestens 12 Zeichen sowie mindestens einem Großbuchstaben, Kleinbuchstaben, einer Zahl und einem Sonderzeichen festzulegen, **Then** kann er sich mit dem neuen Passwort anmelden.
2. **Given** ein Benutzer mit gültigem Reset-Link, **When** er ein Passwort festlegt, das eine dieser Anforderungen nicht erfüllt, **Then** wird das Passwort abgewiesen und eine deutsche Validierungsmeldung nennt die Anforderungen.
3. **Given** eine beliebige eingegebene E-Mail-Adresse, **When** ein Passwort-Reset angefordert wird, **Then** erhält der Anfragende dieselbe öffentliche Bestätigung unabhängig davon, ob ein Konto existiert.
4. **Given** ein abgelaufener oder bereits verwendeter Reset-Link, **When** er geöffnet wird, **Then** wird das Passwort nicht geändert und eine deutsche Statusmeldung angezeigt.
5. **Given** ein gesperrter Benutzer, **When** er sein Passwort zurücksetzt, **Then** bleibt die Kontosperre bestehen.

### Edge Cases

- Eine bereits verwendete E-Mail-Adresse kann nicht einem zweiten Programm-Benutzer zugeordnet werden; es erscheint eine deutsche, nicht sensible Fehlermeldung.
- Das letzte aktive Administratorkonto darf nicht gelöscht werden; der Löschversuch wird abgewiesen und mit einer deutschen Meldung erklärt.
- Kontolöschungen in dieser Funktion sind stets vollständig; die Anwendung bietet keinen Ausnahme- oder Teilaufbewahrungsprozess. Gesetzliche Aufbewahrungspflichten sind außerhalb der Anwendung zu erfüllen.
- Ein Konto ohne gültige Einladung oder ohne festgelegtes initiales Passwort kann sich nicht anmelden.
- Ein Passwort, das nicht mindestens 12 Zeichen sowie je einen Großbuchstaben, Kleinbuchstaben, eine Zahl und ein Sonderzeichen enthält, wird bei Einladung, initialem Administrator-Passwortwechsel und Passwort-Reset abgewiesen; der Zugang bleibt unverändert.
- Der initiale Administrator darf nach Anmeldung mit dem konfigurierten Bootstrap-Passwort ausschließlich den verpflichtenden Passwortwechsel ausführen; andere geschützte Funktionen bleiben bis zum erfolgreichen Wechsel gesperrt.
- Eine gesperrte Sitzung darf nach einer Verbindungsunterbrechung keinen Zugriff auf geschützte Inhalte erhalten.
- Der Verlust des letzten Administrators darf nicht durch Sperrung oder Löschung seines Kontos oder Entzug seiner Administrator-Rolle verursacht werden.
- Eine fehlgeschlagene E-Mail-Zustellung darf nicht als erfolgreiche Einladung dargestellt werden; der Benutzer bleibt bis zur erfolgreichen Aktivierung unangemeldet. Eine erneute Einladung ersetzt den vorherigen Link.
- Rollen können nur Rechte erhalten, die im System definiert und freigegeben sind; ungültige oder unbekannte Rechte werden abgewiesen.
- Status-, Validierungs- und Fehlermeldungen dürfen weder Einladungs- noch Reset-Token offenlegen.
- Unterbrechungen während der Anmeldung, Einladung oder Passwortänderung dürfen keinen teilweise aktivierten Zugang erzeugen.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Das System MUST die verbindlichen technischen und qualitativen Vorgaben der aktuellen SanApp-Projekt-Constitution erfüllen.
- **FR-002**: Das System MUST initial ein Administratorkonto, eine geschützte Administrator-Rolle und die grundlegenden Verwaltungsrechte bereitstellen.
- **FR-003**: Die Initialisierung MUST wiederholbar sein, ohne Administrator-Rollen, Konten oder Rechte zu duplizieren oder bereits vorgenommene gültige Zuweisungen unbeabsichtigt zu entfernen.
- **FR-004**: Das System MUST öffentliche Selbstregistrierung verhindern.
- **FR-005**: Nur Benutzer mit dem Recht zur Benutzerverwaltung MUST Programm-Benutzer anlegen, einsehen, sperren und entsperren können.
- **FR-006**: Ein Programm-Benutzer MUST ausschließlich durch E-Mail-Adresse, Vorname und Nachname beschrieben werden; alle drei Angaben sind erforderlich und die E-Mail-Adresse ist eindeutig.
- **FR-007**: Das System MUST bei der Anlage eines Programm-Benutzers eine Einladung versenden, über die der Benutzer den Zugang aktiviert und sein initiales Passwort festlegt.
- **FR-008**: Einladungslinks MUST einmalig verwendbar und zeitlich begrenzt sein. Ungültige, abgelaufene oder bereits verwendete Links MUST den Zugang nicht aktivieren.
- **FR-009**: Gesperrte Benutzer MUST sich nicht anmelden können; bestehende Sitzungen gesperrter Benutzer MUST beim nächsten Zugriff auf geschützte Funktionen abgewiesen werden.
- **FR-010**: Nur Benutzer mit dem Benutzerverwaltungsrecht MUST eine Kontosperre aufheben können.
- **FR-011**: Das System MUST ein Recht für Benutzerverwaltung sowie gesonderte Rechte für Einsicht und Verwaltung/Zuweisung von Rollen und Rechten bereitstellen.
- **FR-012**: Benutzer mit Rollen- und Rechteverwaltungsrechten MUST Rollen erstellen und bearbeiten, Rechte zuweisen sowie Rollen Benutzern zuweisen können; Aktionen ohne die jeweils erforderlichen Rechte MUST abgewiesen werden. Die effektiven Rechte eines Benutzers MUST ausschließlich aus der additiven Vereinigung der gewährten Rechte aller zugewiesenen Rollen bestehen. Rollen MUST keine ausdrücklichen Verbote einzelner Rechte unterstützen.
- **FR-013**: Die Administrator-Rolle MUST initial und nach jeder Systeminitialisierung bestehen, darf nicht gelöscht werden und MUSS alle aktuellen und künftig hinzugefügten Systemrechte umfassen.
- **FR-014**: Die geschützte Administrator-Rolle MUST nicht umbenannt oder so verändert werden können, dass ihr Vollzugriff verloren geht.
- **FR-015**: Benutzer MUST einen Passwort-Reset anfordern und über einen gültigen, einmalig verwendbaren und zeitlich begrenzten Link ein neues Passwort setzen können.
- **FR-016**: Die öffentliche Rückmeldung zu einem Passwort-Reset MUST für bekannte und unbekannte E-Mail-Adressen gleichwertig sein und keine Existenz eines Kontos offenlegen.
- **FR-017**: Ein Passwort-Reset MUST eine bestehende Kontosperre nicht aufheben.
- **FR-018**: Alle geschützten Funktionen MUST die erforderlichen Rechte prüfen; bloßes Verbergen eines Navigationseintrags MUST keinen Zugriff gewähren.
- **FR-019**: Navigation und Menüführung MUST nur Funktionen anzeigen, für die der angemeldete Benutzer berechtigt ist. Direkte Aufrufe nicht erlaubter Funktionen MUST ebenfalls verweigert werden.
- **FR-020**: Der Grundbereich MUST einen deutschen Start-/Übersichtsbereich, eine Navigation und eine rollen- und rechteabhängige Menüführung enthalten, aber keine fachlichen Funktionen für Sanitätsdienste.
- **FR-021**: Kritischer, nicht geheimer UI-Zustand MUST Verbindungsunterbrechungen überstehen. Zugangsdaten, Sitzungsgeheimnisse und Einladungs-/Reset-Token MUST nicht als wiederherstellbarer UI-Zustand offengelegt werden.
- **FR-022**: Sämtliche sichtbaren UI-Texte, Labels, Menüpunkte, Statusanzeigen, Validierungs- und Fehlermeldungen MUST auf Deutsch sein. Code-Bezeichner und Kommentare MUST den englischen Benennungsvorgaben der Constitution entsprechen.
- **FR-023**: Helfer MUST als fachlich getrennte Personen ohne erforderlichen App-Zugang behandelt werden; dieses Feature MUST keine Helferstammdaten oder Helferverwaltungsfunktionen bereitstellen.
- **FR-024**: Der Funktionsumfang MUST auf Grundgerüst, Authentifizierung sowie Benutzer-, Rollen- und Rechteverwaltung beschränkt bleiben. Veranstaltungen/Sanitätsdienste, Schicht- und Personalplanung sowie Einsatzdokumentation und Nachbereitung sind ausgeschlossen.
- **FR-025**: Änderungen, die dazu führen würden, dass kein aktives Programm-Benutzerkonto mehr die Administrator-Rolle besitzt, MUST abgewiesen werden. Das gilt insbesondere für Sperrung, Löschung und Entzug der Administrator-Rolle.
- **FR-026**: Benutzer mit Benutzerverwaltungsrecht MUST Programm-Benutzerkonten löschen können. Eine bestätigte Kontolöschung MUST das Konto und sämtliche personenbezogenen Profil-, Rollen- und Einladungsdaten vollständig entfernen. Diese Funktion MUST keine Aufbewahrungsausnahmen oder Teilaufbewahrung unterstützen; gesetzliche Aufbewahrungspflichten sind außerhalb der Anwendung zu erfüllen.
- **FR-027**: Ein Benutzer mit Benutzerverwaltungsrecht MUST für ein noch nicht aktiviertes Konto erneut eine Einladung versenden können. Jede erneute Einladung MUST einen neuen zeitlich begrenzten Link erzeugen und alle vorherigen Einladungslinks für dieses Konto ungültig machen. Ein fehlgeschlagener Versand MUST als solcher angezeigt werden und darf das Konto nicht aktivieren.
- **FR-028**: Eine Rolle, die mindestens einem Programm-Benutzer zugewiesen ist, MUST nicht gelöscht werden können. Ihre Löschung MUST erst möglich sein, nachdem alle Benutzerzuweisungen entfernt wurden; bei abgewiesener Löschung MÜSSEN Rolle und Zuweisungen unverändert bleiben.
- **FR-029**: Das initiale Administratorkonto MUST beim ersten Zugang mit dem konfigurierten Bootstrap-Passwort einen Passwortwechsel erzwingen. Bis zum erfolgreichen Wechsel MUST der Administrator auf den Passwortwechsel beschränkt bleiben. Eingeladene Benutzer legen ihr eigenes Passwort bei der Aktivierung fest und benötigen keinen zusätzlichen Passwortwechsel beim ersten Login.
- **FR-030**: Passwörter, die bei Einladung, initialem Administrator-Passwortwechsel oder Passwort-Reset festgelegt werden, MUST mindestens 12 Zeichen lang sein und mindestens einen Großbuchstaben, einen Kleinbuchstaben, eine Zahl und ein Sonderzeichen enthalten. Ungültige Passwörter MUST abgewiesen werden; bei Einladungsaktivierung darf das Konto dadurch nicht aktiviert werden.

### Key Entities *(include if feature involves data)*

- **Programm-Benutzer**: Loginberechtigter Systemnutzer mit eindeutiger E-Mail-Adresse, Vorname, Nachname, Aktivierungsstatus, Kontostatus und Rollen-Zuweisungen.
- **Helfer**: Teilnehmer an Sanitätsdiensten, der nicht zwingend einen App-Zugang besitzt; fachlich vom Programm-Benutzer getrennt und nicht Teil der Verwaltung dieses Features.
- **Rolle**: Benannte, dynamisch verwaltbare Sammlung von Rechten, die Programm-Benutzern zugewiesen wird.
- **Recht**: Benannte Berechtigung für einen abgegrenzten Verwaltungszugriff, etwa Benutzerverwaltung, Einsicht in Rollen/Rechte oder deren Änderung und Zuweisung.
- **Administrator-Rolle**: Geschützte Systemrolle mit Vollzugriff auf alle definierten Rechte.
- **Einladung**: Zeitlich begrenzte Möglichkeit für einen angelegten Benutzer, den Zugang einmalig zu aktivieren und ein initiales Passwort festzulegen.
- **Passwort-Reset-Anforderung**: Zeitlich begrenzte, einmalig verwendbare Möglichkeit, ein neues Passwort für einen bestehenden Zugang festzulegen.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In allen Abnahmetests kann ein initialisierter Administrator nach dem verpflichtenden Wechsel des Bootstrap-Passworts auf den deutschen Übersichtsbereich zugreifen; ein öffentlicher Besucher kann kein Konto erstellen.
- **SC-002**: Ein berechtigter Verwalter kann einen Benutzer mit den drei festgelegten Profilangaben anlegen und eine Einladung auslösen; ein nicht berechtigter Benutzer kann diese Vorgänge in keinem Abnahmetest erfolgreich ausführen.
- **SC-003**: In 100 % der Abnahmetests werden gesperrte Konten am Login gehindert und bestehende Sitzungen beim nächsten geschützten Zugriff abgewiesen.
- **SC-004**: Für jede getestete Rolle stimmen sichtbare Navigation und tatsächlich erlaubte Aktionen mit den zugewiesenen Rechten überein; kein nicht autorisierter Direktaufruf gelingt.
- **SC-005**: In 100 % der Reset-Abnahmetests ist die öffentliche Rückmeldung für bekannte und unbekannte E-Mail-Adressen gleichwertig; ein ungültiger oder wiederverwendeter Token ändert kein Passwort.
- **SC-006**: Sämtliche während der Abnahme sichtbaren Texte für Anmeldung, Benutzerverwaltung, Rollen/Rechte, Einladungen, Passwort-Reset und Fehlerzustände sind auf Deutsch.
- **SC-007**: Kein Abnahmetest kann Helferverwaltung, Veranstaltungsverwaltung, Schicht-/Personalplanung oder Einsatzdokumentation über den Funktionsumfang dieses Features ausführen.
- **SC-008**: In allen Bootstrap-Abnahmetests bleiben geschützte Funktionen bis zum Passwortwechsel des initialen Administrators gesperrt; eingeladene Benutzer können sich nach dem selbst festgelegten Aktivierungspasswort ohne zusätzlichen erzwungenen Wechsel anmelden.
- **SC-009**: Abnahmetests bestätigen die konfigurierten Standardabläufe von 72 Stunden für Einladungslinks und einer Stunde für Passwort-Reset-Links sowie die sofortige Ungültigkeit des vorherigen Einladungslinks nach erneutem Versand.
- **SC-010**: In allen Einladungs-, Bootstrap-Passwortwechsel- und Reset-Abnahmetests werden Passwörter ohne mindestens 12 Zeichen oder ohne eine der vier erforderlichen Zeichenklassen abgewiesen; gültige Passwörter werden akzeptiert.

## Assumptions

- Die initialen Zugangsdaten und die Administrator-E-Mail werden vor der Initialisierung durch eine geschützte Betriebskonfiguration bereitgestellt und nicht in Versionskontrolle abgelegt. Das konfigurierte Bootstrap-Passwort muss beim ersten Zugang des initialen Administrators geändert werden; eingeladene Benutzer legen ihr eigenes Passwort bei der Aktivierung fest.
- Für Einladungen und Passwort-Reset steht ein funktionsfähiger Versandkanal bereit. Zustellfehler werden dem verwaltenden Benutzer als Fehlschlag angezeigt und geheimnisfrei protokolliert.
- Einladungslinks laufen nach 72 Stunden, Passwort-Reset-Links nach einer Stunde ab. Beide Fristen sind konfigurierbar; die genannten Werte gelten als Standard. Links sind nur einmal gültig und erneute Einladungen machen den vorherigen Einladungslink sofort ungültig.
- Eine Kontosperre wird bei der nächsten Autorisierungsprüfung wirksam; es gibt keine garantierte verzögerungsfreie Beendigung bereits laufender Netzwerkoperationen.
- Rechte werden als systemweit definierte Berechtigungen bereitgestellt. Neue fachliche Rechte späterer Features werden der geschützten Administrator-Rolle automatisch hinzugefügt.
- Programm-Benutzer und Helfer sind getrennte fachliche Datensätze. Eine optionale spätere Verknüpfung zwischen beiden ist außerhalb dieses Features.
- Oberflächen und Statuszustände verwenden konsistente deutsche Texte; Erfolg, ausstehende Einladung, Sperre und Fehler sind für Verwalter unterscheidbar.
