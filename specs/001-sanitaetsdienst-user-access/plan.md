# Implementation Plan: Sanitätsdienst-Benutzer- und Rechteverwaltung

**Branch**: `001-sanitaetsdienst-user-access` | **Date**: 2026-12-03 | **Spec**: [spec.md](spec.md)

**Input**: Feature specification from `specs/001-sanitaetsdienst-user-access/spec.md`

## Summary

Create a secure .NET 11 Blazor Web App foundation limited to program-user authentication and
user, role, and permission administration. Use the four Constitution-mandated Clean Architecture
projects, ASP.NET Core Identity, positive-only additive permissions, Cortex.Mediator 3.1.2,
PostgreSQL/EF Core, and a German MudBlazor UI. No REST/API layer is placed between the Blazor UI
and Application. Invitation and password-reset flows use protected, expiring links; administrative
changes preserve at least one active administrator.

## Technical Context

**Language/Version**: C# 15 / .NET 11

**Primary Dependencies**: Blazor Web App, MudBlazor, ASP.NET Core Identity, .NET Aspire,
Cortex.Mediator 3.1.2, FluentValidation, EF Core PostgreSQL provider

**Storage**: PostgreSQL; ASP.NET Core Identity and application data are persisted through
Infrastructure repositories and Unit of Work. Production migrations remain a controlled
deployment step.

**Testing**: xUnit v3, Moq, bUnit; browser-level checks for authentication and circuit behavior.

**Target Platform**: ASP.NET Core server hosting on a supported .NET 11 platform. Blazor
interactivity is component-level `InteractiveServer` only.

**Project Type**: Multi-project Clean Architecture web application with Aspire AppHost and
ServiceDefaults support projects.

**Performance Goals**: The specification defines no numeric latency, throughput, availability,
or concurrent-user target. Do not claim an SLA; validate functional acceptance and set production
capacity targets against the selected deployment environment.

**Constraints**: Domain has no outer dependencies; Application references only Domain;
Infrastructure and Web reference Application. EF Core is confined to Infrastructure. Web may
reference Infrastructure only at the composition root for dependency registration. All UI copy is
German; code identifiers and comments are English. No REST/API layer between UI and Application.

**Scale/Scope**: One application and its administrative users/roles/permissions. No user-volume
or multi-tenant target is specified. Helpers, events, shift planning, and incident records are out
of scope.

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

### Pre-Design Gate

- **PASS** — .NET 11 Blazor Web App; `InteractiveServer` is applied only to interactive
  components, never globally to App/Routes or as another render mode.
- **PASS** — .NET Aspire provides structured logs, distributed tracing, and telemetry.
- **PASS** — Domain/Application/Infrastructure/Web boundaries and inward dependency direction
  are preserved; Web-to-Infrastructure is limited to startup composition.
- **PASS** — DDD role/user models and CQRS commands/queries are separated; all dispatch uses
  Cortex.Mediator 3.1.2 and its validation/logging pipeline behaviors.
- **PASS** — Direct Blazor-to-Application calls; no artificial REST/API layer.
- **PASS** — MudBlazor-only UI, German visible copy, English code identifiers, and protected
  non-secret UI persistence.
- **PASS** — EF Core remains in Infrastructure behind repositories/Unit of Work and
  Specifications; Result-pattern errors are used for expected failures.
- **PASS** — ASP.NET Core Identity and policy authorization are enforced for UI and application
  operations; permission grants combine additively and have no deny model.
- **PASS** — xUnit v3 and Moq, bUnit component tests, nullable enabled, and all compiler
  warnings resolved without blanket suppression; no NSubstitute.
- **PASS** — User/role deletion, invitation lifecycle, and minimum-one-active-administrator
  invariants are included in design and tests.

**Pre-design result**: PASS. No unresolved specification clarifications block design.

**Existing documentation conflict**: `README.md` contains REST API session instructions that
conflict with the current Constitution for this feature. This plan follows the Constitution and
exposes no API; README reconciliation is a separate documentation task, not a feature dependency.

## Project Structure

### Documentation (this feature)

```text
specs/001-sanitaetsdienst-user-access/
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── ui-and-application.md
├── checklists/
│   └── requirements.md
└── tasks.md                 # Created by /speckit-tasks, not by this command
```

### Source Code (repository root)

```text
SanApp.slnx
SanApp.Domain/
├── Users/
├── Roles/
├── Permissions/
└── Specifications/
SanApp.Application/
├── Users/
├── Roles/
├── Permissions/
├── Identity/
└── Behaviors/
SanApp.Infrastructure/
├── Persistence/
│   ├── Configurations/
│   ├── Migrations/
│   ├── Repositories/
│   └── Specifications/
├── Identity/
├── Email/
└── DependencyInjection.cs
SanApp.Web/
├── Components/
│   ├── Layout/
│   ├── Pages/
│   └── Shared/
├── State/
└── Program.cs
SanApp.AppHost/
SanApp.ServiceDefaults/
SanApp.Domain.Tests/
SanApp.Application.Tests/
SanApp.Infrastructure.Tests/
SanApp.Web.Tests/
```

**Structure Decision**: The solution is currently empty. Create the four required production
layers and four matching test projects. The Aspire AppHost and ServiceDefaults projects are
operational support, not additional business layers. `SanApp.Web` is the composition root and
may reference Infrastructure only to register implementations; Razor components call
Application/Mediator abstractions and never Infrastructure or DbContext directly.

## Implementation Design Gates

- Domain owns `ProgramUser` and role/permission invariants; Identity credentials remain in the
  Infrastructure Identity store and are linked one-to-one to the domain user.
- Use PostgreSQL transactions and concurrency protection for administrator invariants and
  assignment/delete operations.
- Use stable permission keys and a dynamic policy provider. Compute grants as a union across
  roles; invalidate permission/authentication state after account or role-permission mutations.
  Every protected handler/service checks current account status; circuit revalidation refreshes
  UI authentication state but is not the only enforcement for a locked account.
- Persist invitation generation/status, not raw tokens. Resend invalidates prior generations;
  all token-bearing URLs are HTTPS and excluded from logs and persistent UI state.
- Invitation delivery and password reset use the SMTP configuration already documented in the
  repository README. Reset requests use the documented shared rate-limit store (three per
  normalized account address and ten per trusted direct client IP per rolling 60 minutes) and a
  generic public response. Do not trust unvalidated forwarded-IP headers.
- All expected handler/service errors are Result values; unexpected infrastructure failures are
  observable and are not converted into success-shaped responses.

**Post-design Constitution Check**: PASS. The research, data model, UI/Application contract, and
quickstart preserve all Constitution boundaries; no REST surface or deny-permission model is
introduced.

## Complexity Tracking

No Constitution violations or exceptions are required. The Aspire support projects are required
for observability and do not add business-layer dependencies.
