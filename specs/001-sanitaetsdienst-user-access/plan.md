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
Cortex.Mediator 3.1.2, FluentValidation, EF Core PostgreSQL provider. Identity password policy is
configured consistently across invite activation, bootstrap password change, and password reset.

**Storage**: PostgreSQL; ASP.NET Core Identity and application data are persisted through
Infrastructure repositories and Unit of Work. Production migrations remain a controlled
deployment step.

**Testing**: xUnit v3 and Moq for Domain/Application unit tests; bUnit for Blazor/MudBlazor component tests; browser-level checks for authentication and circuit behavior.

**Target Platform**: ASP.NET Core server hosting on a supported .NET 11 platform. Every interactive
Blazor component sets `@rendermode InteractiveServer` at component level; App/Routes never apply a
global render mode.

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
or multi-tenant target is specified. Helpers, Sanitätsdienst-Veranstaltungen, shift planning, and
incident records are out of scope; this does not exclude internal Domain Events.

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
  non-secret UI persistence. Component-local/hierarchical state uses Cascading Parameters,
  cross-page state uses scoped state services, and critical non-secret state uses `[PersistentState]`.
- **PASS** — FluentValidation pipeline behaviors validate Application requests and their validators
  are integrated into MudBlazor forms with German validation messages.
- **PASS** — EF Core remains in Infrastructure behind repositories/Unit of Work and
  Specifications; Result-pattern errors are used for expected failures.
- **PASS** — ASP.NET Core Identity and policy authorization are enforced for UI and application
  operations; permission grants combine additively and have no deny model.
- **PASS** — xUnit v3 and Moq tests cover Domain/Application logic, Specifications, handlers,
  pipeline behaviors, and validators; bUnit tests cover interactive MudBlazor components. Nullable
  is enabled and compiler warnings are resolved without blanket suppression; no NSubstitute.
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

- `ProgramUser` and `Role` are aggregate roots. `EmailAddress` and `PermissionKey` are immutable
  value objects; `ProgramUser` owns its invitation lifecycle and `Role` owns its positive permission
  grants. Identity credentials remain in the Infrastructure Identity store and are linked one-to-one
  to the domain user.
- Framework-agnostic Domain events are raised for invitation creation/acceptance, account
  lock/unlock, and role permission grant/revocation. An outer-layer dispatcher publishes them
  through Cortex.Mediator after the owning aggregate's state change is committed; Domain does not
  reference Cortex.Mediator and handlers must not bypass the mediator.
- The Domain `AdministratorAccessPolicy` domain service evaluates whether a proposed lock, deletion,
  or role change would leave at least one active Administrator. Application coordinates this pure
  domain decision with a transactionally consistent Infrastructure count and concurrency control.
- Use PostgreSQL transactions and concurrency protection for administrator invariants and
  assignment/delete operations.
- Use stable permission keys and a dynamic policy provider. Compute grants as a union across
  roles; invalidate permission/authentication state after account or role-permission mutations.
  Every protected handler/service checks current account status; circuit revalidation refreshes
  UI authentication state but is not the only enforcement for a locked account.
- Persist invitation generation/status, not raw tokens. Invitation tokens expire after 72 hours
  and password-reset tokens after one hour by default; both lifetimes are configurable, single-use,
  and all token-bearing URLs are HTTPS and excluded from logs and persistent UI state. Resend
  invalidates prior invitation generations.
- Identity password validation consistently requires at least 12 characters, one uppercase letter,
  one lowercase letter, one digit, and one non-alphanumeric character for invitation activation,
  bootstrap-password change, and password reset. Configure the Identity password options to enforce
  these rules; invalid input cannot activate the account or otherwise change credentials, and
  localized validation feedback is German.
- The seeded Administrator Identity record requires changing the configured bootstrap password at
  first sign-in and restricts access to the password-change flow until completion. Invited users
  choose their own password during activation and have no additional forced first-login change.
- Account deletion is always complete within this feature; no retention exception or partial-delete
  workflow is implemented. Legal retention obligations are handled outside the application.
- Invitation delivery and password reset use the SMTP configuration already documented in the
  repository README. Reset requests use the documented shared rate-limit store (three per
  normalized account address and ten per trusted direct client IP per rolling 60 minutes) and a
  generic public response. Do not trust unvalidated forwarded-IP headers.
- All expected handler/service errors are Result values; unexpected infrastructure failures are
  observable and are not converted into success-shaped responses.
- Password-policy validation tests cover minimum length and each required character category at
  invitation activation, bootstrap password change, and password reset.
- Every interactive Razor component applies `@rendermode InteractiveServer` locally. Local and
  hierarchical state flows through Cascading Parameters, cross-page state is registered as scoped
  services, and `[PersistentState]` is limited to critical non-secret component state.
- MudBlazor forms adapt the corresponding FluentValidation validators; validation results are
  displayed in German. bUnit coverage exercises this integration and each story's interactive UI.
- Domain/Application tests explicitly cover Specifications and Cortex.Mediator validation/logging
  pipeline behaviors using xUnit and Moq.

**Post-design Constitution Check**: PASS. The research, data model, UI/Application contract, and
quickstart preserve all Constitution boundaries; no REST surface or deny-permission model is
introduced.

## Complexity Tracking

No Constitution violations or exceptions are required. The Aspire support projects are required
for observability and do not add business-layer dependencies.
