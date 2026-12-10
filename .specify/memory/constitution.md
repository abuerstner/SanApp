<!--
Sync Impact Report
- Version change: 3.0.0 -> 4.0.0 (MAJOR: incompatible restriction on the permitted test-mocking framework).
- Modified principles: V. Qualität, Tests und verbindliche Guardrails (tests now require Moq exclusively).
- Added sections: none.
- Removed sections: none.
- Follow-up TODOs: none.
-->
# SanApp Constitution

## Core Principles

### I. Zielplattform, Hosting und Observability
Die Solution MUSS .NET 11 und eine Blazor Web App verwenden. Interaktive Komponenten MÜSSEN
`@rendermode InteractiveServer` gezielt auf Komponentenebene setzen. Eine globale
Interaktivität auf App- oder Routes-Ebene sowie andere Render-Modi sind untersagt. .NET Aspire
MUSS strukturiertes Logging, Distributed Tracing und Telemetrie über alle Schichten hinweg
integrieren, damit Abläufe schichtübergreifend beobachtbar sind. Ausgenommen von dieser Regel 
sind alle Seiten, die Authentifizierungs-Cookies schreiben.

### II. Clean Architecture, DDD und CQRS
Die Solution MUSS die Schichten Domain, Application, Infrastructure und Web (oder UI) strikt
trennen. Domain DARF keine äußeren Abhängigkeiten haben; Application DARF ausschließlich Domain
referenzieren. Infrastructure und Web/UI MÜSSEN Application referenzieren und DÜRFEN Domain nur
indirekt erreichen. Die Domain MUSS Fachlichkeit in gekapselten Entities, Value Objects,
Aggregates, Domain Events und Domain Services ausdrücken; anämische Domänenmodelle sind zu
vermeiden.

CQRS MUSS schreibende Commands und lesende Queries in Application strikt trennen. Cortex.Mediator
Version 3.1.2 MUSS Commands, Queries und Domain-/Notification-Events dispatchen; seine
Pipeline-Behaviors MÜSSEN Querschnittsaufgaben wie FluentValidation und strukturiertes Logging
umsetzen. Blazor-Komponenten MÜSSEN Mediator oder Application-Services direkt aufrufen. Ein
künstlicher REST-API-Layer zwischen Blazor-UI und Application ist untersagt.

### III. UI, State, Validierung und Fehlerbehandlung
MudBlazor ist das ausschließliche UI-Framework für Layouts, Formulare, Dialoge, Tabellen und
sonstige UI-Komponenten. Lokaler und hierarchischer Komponenten-State MUSS über Cascading
Parameters, seitenübergreifender State über scoped State-Services verwaltet werden. Kritischer
State MUSS gegen Pausen, Circuit-Unterbrechungen und Reconnects von InteractiveServer mit
`[PersistentState]` abgesichert werden.

FluentValidation MUSS Eingaben und Geschäftsregeln strukturiert validieren: automatisiert durch
Cortex.Mediator-Pipeline-Behaviors in Application und integriert in MudBlazor-Formulare. Alle
Command-/Query-Handler und Services MÜSSEN Result-Objekte für Erfolg und erwartete Fehler
zurückgeben. Exceptions DÜRFEN nicht zur Steuerung regulärer Geschäfts- oder Validierungsfehler
dienen. Interaktive Bedienelemente MÜSSEN per Tastatur nutzbar und aussagekräftig beschriftet
sein.

### IV. Persistenz, Specifications und Sicherheit
Entity Framework Core DARF ausschließlich in Infrastructure verwendet werden. Repository- und
Unit-of-Work-Schnittstellen MÜSSEN in Domain oder Application definiert und in Infrastructure
implementiert werden. Web/UI und Application DÜRFEN weder DbContext direkt verwenden noch diese
Abstraktionen umgehen.

Komplexe Filter-, Sortier-, Paging- und Include-Kriterien MÜSSEN im Specification Pattern
gekapselt werden; Definitionen gehören nach Domain oder Application, die Auswertung MUSS über
einen Specification-Evaluator in Infrastructure erfolgen. Repository-Interfaces DÜRFEN keine
ausufernden spezialisierten Suchmethoden enthalten; LINQ-Filter- und Include-Ausdrücke DÜRFEN
nicht außerhalb von Specifications verstreut werden.

Authentifizierung MUSS ASP.NET Core Identity verwenden. Autorisierung MUSS policy-basiert und
serverseitig auf UI sowie Handler-/Service-Ebene durchgesetzt werden; `[Authorize]` und
`AuthorizeView` sind entsprechend einzusetzen. UI-Sichtbarkeit allein ist keine Autorisierung.
Geheimnisse DÜRFEN weder in Versionskontrolle noch in Client-Code oder unsicheren Fehlermeldungen
offenbart werden.

### V. Qualität, Tests und verbindliche Guardrails
`<Nullable>enable</Nullable>` MUSS solutionweit aktiviert sein. Compiler-Warnings MÜSSEN behoben
und DÜRFEN nicht ignoriert werden. Automatisierte Tests sind verpflichtend: Domain- und
Application-Unit-Tests für Domänenlogik, Specifications, Handler, Pipeline-Behaviors und
Validatoren verwenden xUnit und Moq; NSubstitute ist untersagt. Komponenten-Tests für
Blazor/MudBlazor verwenden bUnit. Die Solution MUSS korrespondierende Testprojekte Domain.Tests,
Application.Tests, Infrastructure.Tests und Web.Tests enthalten.

`.razor`-Dateien und `.razor.cs`-Code-Behind DÜRFEN keine Geschäftslogik enthalten; sie dienen
Darstellung, State-Bindung und Delegation an Cortex.Mediator oder State-Services. Das Umgehen von
Cortex.Mediator, Specification Pattern, Result-Pattern oder Repository-/Unit-of-Work-Abstraktionen
ist untersagt. Änderungen MÜSSEN erfolgreich gebaut und mit relevanten Tests verifiziert werden;
nicht automatisierbare Prüfungen MÜSSEN ausgewiesen und manuell verifiziert werden.

## Solutionstruktur und Abhängigkeiten
Die vier Produktionsprojekte MÜSSEN SanApp.Domain, SanApp.Application, SanApp.Infrastructure und SanApp.Web (oder UI) heißen
und die vier Testprojekte SanApp.Domain.Tests, SanApp.Application.Tests, SanApp.Infrastructure.Tests und SanApp.Web.Tests
bereitstellen. Es gelten ausschließlich die Abhängigkeitsrichtungen aus Prinzip II; insbesondere
DÜRFEN weder Domain-Abhängigkeiten nach außen noch direkte DbContext-Zugriffe außerhalb von
Infrastructure eingeführt werden. UI-Text, Labels, Validierungs- und Fehlermeldungen MÜSSEN
konsequent Deutsch sein.

## Sprache und Benennung
Klassen, Methoden, Properties, Variablen, Interfaces, Namespaces und Kommentare MÜSSEN
konsequent englisch benannt bzw. verfasst sein. CQRS-Typen MÜSSEN die folgenden Postfixe und
fachlich aussagekräftigen Präfixe verwenden: Commands `<TaskDescription>Command`, Queries
`<DataOrTaskDescription>Query`, Handler `<CommandOrQueryName>Handler`, Validatoren
`<TargetName>Validator`, Specifications `<CriteriaDescription>Specification` und Ergebnisobjekte
`<ContextDescription>Result`.

## Governance
Diese Constitution ist für Specs, Pläne, Aufgaben, Code und Reviews verbindlich. Vor jeder
Umsetzung MUSS die Konformität geprüft werden; Pläne und Reviews MÜSSEN die betroffenen Regeln
und erforderlichen Tests ausdrücklich berücksichtigen. Abweichungen sind nur zulässig, wenn
ihre Notwendigkeit vor der Umsetzung schriftlich begründet, in der Constitution dokumentiert
und ausdrücklich vom User freigegeben wurde. Ohne diese vorherige Aktualisierung und Freigabe
DARF eine Abweichung nicht umgesetzt werden.

Änderungen an dieser Constitution MÜSSEN vorgeschlagen, auf Auswirkungen und Kompatibilität
geprüft und vor Annahme dokumentiert werden. Die Versionsnummer folgt Semantic Versioning:
MAJOR für inkompatible Änderungen oder Neudefinitionen von Prinzipien, MINOR für neue Prinzipien
oder wesentliche Erweiterungen und PATCH für Klarstellungen und nicht-semantische Korrekturen.
Das Änderungsdatum MUSS bei jeder angenommenen Änderung aktualisiert werden. Genehmigte
Ausnahmen MÜSSEN mit Umfang, Begründung und Freigabe dokumentiert werden.

**Version**: 4.0.0 | **Ratified**: 2026-11-20 | **Last Amended**: 2026-12-03
