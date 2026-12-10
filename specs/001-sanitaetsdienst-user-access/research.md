# Research: Sanitätsdienst-Benutzer- und Rechteverwaltung

## Entscheidungen

### Schichten und Zusammensetzung

- **Decision**: Vier verpflichtende Produktionsprojekte `SanApp.Domain`, `SanApp.Application`, `SanApp.Infrastructure` und `SanApp.Web` sowie die korrespondierenden `*.Tests`-Projekte. `SanApp.AppHost` und `SanApp.ServiceDefaults` dienen ausschließlich der Aspire-Entwicklung und gemeinsamen Observability-Konfiguration.
- **Rationale**: Das Projekt ist derzeit ein leerer Solution-Starter (`SanApp.slnx` enthält noch keine Projekte). Die vier Schichten entsprechen direkt der Constitution. Aspire-Supportprojekte erfüllen die Observability-Vorgabe, ohne Fachschichten zusammenzulegen.
- **Alternatives considered**: Eine einzelne Web-Anwendung mit Ordnern; verworfen, weil sie Schicht- und Abhängigkeitsgrenzen nicht erzwingt.

### Persistenz und Transaktionen

- **Decision**: PostgreSQL mit EF Core; alle EF-Core- und ASP.NET-Core-Identity-Stores bleiben in Infrastructure. Migrationen folgen den in `README.md` dokumentierten kontrollierten Verfahren und dem separaten, gemeinsamen Migration-Gate.
- **Rationale**: `README.md` nennt PostgreSQL, `ConnectionStrings:sanapp` und `ConnectionStrings:sanapp-migration-gate` sowie kontrollierte Produktionsmigrationen. Relationale Transaktionen und eindeutige Schlüssel unterstützen konsistente Rollen-, Rechte- und Benutzerzuweisungen.
- **Alternatives considered**: Provider-neutrale Datenbankwahl; verworfen, da im Repository bereits PostgreSQL-Betriebs- und Migrationskonventionen dokumentiert sind.

### Authentifizierung, Sperrung und aktive Blazor-Verbindungen

- **Decision**: ASP.NET Core Identity verwaltet Kennwörter, Kontosperren und Authentifizierungs-Cookies. Eine administrative Sperre verhindert Anmeldung und geschützte Aktionen. Änderungen an Sperr- oder Rollenstatus erneuern den Security Stamp; serverseitige Authentifizierungszustände werden auf aktiven InteractiveServer-Verbindungen erneut validiert.
- **Rationale**: Identity stellt Konto- und Security-Stamp-Prüfungen bereit. Die Stamp-Prüfung invalidiert bestehende Cookies bei der nächsten Validierung; Blazor Server benötigt zusätzlich eine Revalidierung langlebiger Circuit-Authentifizierungszustände. Die Spezifikation garantiert Ablehnung spätestens beim nächsten geschützten Zugriff, nicht augenblickliche Trennung einer laufenden Anfrage.
- **Alternatives considered**: Nur clientseitige Navigation verbergen; verworfen, weil dies keine Autorisierung darstellt. Eigene Session-Infrastruktur; vorerst verworfen, weil die festgelegte Identity- und Blazor-Prüfung genügt.
- **Risk**: Häufige Stamp-/Rechteprüfungen erhöhen Datenbanklast; Intervalle und eine sichere Cache-Invalidierung müssen in Implementierung und Lasttests gemeinsam festgelegt werden. Geschützte Handler/Services müssen den aktuellen Kontostatus serverseitig prüfen, damit die Spezifikationsgarantie „beim nächsten geschützten Zugriff“ nicht allein von der UI-Circuit-Revalidierung abhängt. Die README behandelt Passwort-Reset-Missbrauchsschutz; ein entsprechender gemeinsamer Rate-Limit-Speicher ist bereits dokumentiert.
- **Risk**: Fehlversuchssperren allein können missbraucht werden, um Konten gezielt zu blockieren. Die Spec verlangt keine Zwei-Faktor-Anmeldung; daher ist der Schutz gegen automatisierte Loginversuche vor Produktionsfreigabe gesondert zu prüfen, ohne den Feature-Umfang stillschweigend um 2FA zu erweitern.

### Dynamische Rechte und Rollen

- **Decision**: Ein festes, englisch benanntes Berechtigungskatalog-Verzeichnis wird per Policy-Namen dynamisch autorisiert. Eine Permission-Requirement-/Handler-Kombination berechnet effektive Benutzerrechte als additive Vereinigung aller Rollenrechte. Es gibt keine expliziten Verbote.
- **Rationale**: Ein dynamischer Policy-Provider vermeidet die Registrierung einer einzelnen Policy pro möglichem Recht und unterstützt spätere, durch Spezifikationen definierte Bereiche. Das additive Modell folgt der Klarstellung in der Spec.
- **Alternatives considered**: Rechte beim Login in Cookie-Claims materialisieren; verworfen, weil Änderungen bei aktiven Verbindungen sonst veraltete Berechtigungen erhalten könnten. Explizite Deny-Grants; durch die Spec ausgeschlossen.
- **Risk**: Rechteänderungen müssen den Berechtigungs-Cache invalidieren und betroffene Authentifizierungszustände neu validieren. Rollenverwaltung darf keine selbstständige Rechtevermehrung außerhalb des erteilten Verwaltungsrechts ermöglichen.

### Administrator-Integrität

- **Decision**: Die geschützte Administrator-Rolle ist per stabiler Systemkennung geschützt. Kritische Änderungen werden transaktional und gegen konkurrierende Änderungen abgesichert; die Aktion wird abgewiesen, wenn danach kein aktives Konto mit Administrator-Rolle verbleiben würde.
- **Rationale**: Die Spec verlangt einen Administratorzugang auch bei gleichzeitigen Sperr-, Lösch- oder Rollenänderungen. Ein bloßer UI-Check verhindert konkurrierende Änderungen nicht.
- **Alternatives considered**: Nur die Rolle vor Löschung schützen; unzureichend, da das letzte Benutzerkonto trotzdem gesperrt oder entzogen werden könnte.

### Einladungen und Passwort-Reset

- **Decision**: Identity Data Protection-Token werden für Einladungsaktivierung und Passwort-Reset verwendet; Roh-Token werden niemals persistiert oder protokolliert. Einladungen erhalten einen eigenen, pro Zweck getrennten Token-Provider und einen persistierten Einladungsdatensatz mit Status/Generation. Einladungen sind standardmäßig 72 Stunden und Reset-Tokens eine Stunde gültig; beide Fristen sind konfigurierbar. Beim erneuten Versand wird die vorherige Einladung sofort ungültig und ein neuer Link erzeugt. Reset-Antworten sind für bekannte und unbekannte Konten gleich.
- **Decision**: Für Einladungsaktivierung, Bootstrap-Passwortwechsel und Passwort-Reset gilt dieselbe Passwortregel: mindestens 12 Zeichen sowie mindestens ein Großbuchstabe, Kleinbuchstabe, eine Zahl und ein Sonderzeichen.
- **Rationale**: Die einheitliche Regel verhindert abweichende Kennwortanforderungen zwischen Kontoeinrichtung und Wiederherstellung und ermöglicht konsistente Identity- und UI-Validierung. Gültigkeitsfristen und Passwortanforderungen sind durch die Feature-Klärungen verbindlich entschieden.
- **Alternatives considered**: ASP.NET-Core-Identity-Standardwerte ohne zusätzliche Anforderungen; verworfen, da die Spec jetzt konkrete, einheitliche Mindestanforderungen vorgibt.
- **Rationale**: Identity stellt zeitlich begrenzte Data-Protection-Tokens und Passwort-Reset-Prozesse bereit. Das Einladungsdatensatz-/Generationsmodell erlaubt die in der Spec geforderte gezielte Ungültigmachung älterer Einladungen, ohne Token offenzulegen. Eine generische öffentliche Reset-Antwort verhindert Kontoaufzählung.
- **Alternatives considered**: Reset-Token als Einladung wiederverwenden; verworfen, weil die Token-Zwecke und Lebenszyklen getrennt bleiben müssen. Rohe, selbst erzeugte Tokens; verworfen, weil unnötige Token- und Speicherlogik entsteht.
- **Risk**: Versand kann extern fehlschlagen. Das Konto bleibt unaktiviert; ein erneuter Versand ist möglich. Der Versandadapter darf Geheimnisse und Tokens nicht loggen.

### Kontolöschung und Aufbewahrung

- **Decision**: Benutzerlöschung entfernt in diesem Feature Login, Profil, Rollenzuweisungen und Einladungsdaten vollständig; es gibt keinen Teilaufbewahrungs- oder Ausnahmeprozess in der Anwendung.
- **Rationale**: Die bestätigte Spec-Entscheidung hält die Löschung implementierbar und beschränkt die Anwendungsdaten auf den festgelegten Benutzerumfang. Gesetzliche Aufbewahrungspflichten sind außerhalb der Anwendung zu erfüllen.
- **Alternatives considered**: Selektive Aufbewahrung oder Anonymisierung durch die Anwendung; verworfen, da kein fachlicher Datenumfang, keine Fristen und keine Freigaberolle vorgegeben sind.
### E-Mail-Versand und Konfiguration

- **Decision**: Ein Application-seitiger Versandvertrag wird in Infrastructure mit dem in `README.md` dokumentierten SMTP-Kanal umgesetzt. `Identity:PublicBaseUrl` muss HTTPS sein. Geheimnisse werden ausschließlich über geschützte Konfiguration bzw. Secret Store bereitgestellt; lokale Abnahme verwendet ein kontrolliertes Testpostfach.
- **Rationale**: Der vorhandene README legt SMTP-Konfiguration, HTTPS-Basisadresse und Testpostfach fest. Ein Providervertrag hält Anwendung und UI vom Transport ab.
- **Alternatives considered**: Einen Anbieter fest in der Web-Schicht verdrahten; verworfen, weil die Konstitution UI/Application von Infrastrukturdetails trennt.

### Betriebsziele und Umfang

- **Decision**: Es wird kein numerisches Uptime-, Durchsatz-, Benutzerzahl- oder Antwortzeit-SLA erfunden. Die Abnahme verwendet die in der Spec festgelegten funktionalen Erfolgsquoten und überprüft End-to-End-Zugriff, Sperrung und Tokenabläufe. Betriebsgrenzen werden vor einer Produktionsfreigabe anhand der tatsächlichen Umgebung festgelegt.
- **Rationale**: Spec und Constitution enthalten dafür keine Werte. Ein ausgedachtes Ziel wäre keine belastbare Produktanforderung.
- **Alternatives considered**: Eine nicht belegte allgemeine Performance-Garantie; verworfen.

## Verbindliche Repository-Konventionen

- `README.md` beschreibt PostgreSQL, Konfigurationsschlüssel für Bootstrap und E-Mail, gemeinsamen Reset-Rate-Limit-Speicher sowie kontrollierte Datenbankmigrationen.
- Die README enthält außerdem API-/REST-Anweisungen. Diese widersprechen für dieses Feature der aktuellen Constitution (direkter Blazor-zu-Application-Aufruf, kein REST-Zwischenlayer); die Constitution hat Vorrang. Dieser Plan fügt keine API hinzu.
- Die Solution ist aktuell leer; keine bestehende Implementierung oder Tests können vorausgesetzt werden.

## Quellen

- SanApp `README.md`, Abschnitte Datenbankmigrationen, Bootstrap/E-Mail/sichere Protokolle und Tests.
- ASP.NET Core Identity options: https://learn.microsoft.com/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-11.0
- Blazor server-side authentication: https://learn.microsoft.com/aspnet/core/blazor/security/?view=aspnetcore-11.0#server-side-blazor-authentication
- Custom authorization policy providers: https://learn.microsoft.com/aspnet/core/security/authorization/custom-authorization-policy-providers?view=aspnetcore-11.0
- ASP.NET Core account confirmation and recovery: https://learn.microsoft.com/aspnet/core/security/authentication/accconfirm?view=aspnetcore-11.0
- Data Protection token lifespan: https://learn.microsoft.com/aspnet/core/blazor/security/account-confirmation-and-password-recovery?view=aspnetcore-11.0#change-all-aspnet-core-data-protection-token-lifespans
