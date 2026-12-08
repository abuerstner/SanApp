---

description: "Implementation task list for Sanitätsdienst-Benutzer- und Rechteverwaltung"
---

# Tasks: Sanitätsdienst-Benutzer- und Rechteverwaltung

**Input**: Design documents from `specs/001-sanitaetsdienst-user-access/`

**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/ui-and-application.md`, and `quickstart.md`

**Organization**: Tasks are grouped by the four independently verifiable user stories. Automated tests are included because the Constitution makes unit and component testing mandatory.

## Phase 1: Setup

**Purpose**: Create the required solution structure and shared build configuration.

- [X] T001 Create and add `SanApp.Domain/SanApp.Domain.csproj`, `SanApp.Application/SanApp.Application.csproj`, `SanApp.Infrastructure/SanApp.Infrastructure.csproj`, `SanApp.Web/SanApp.Web.csproj`, `SanApp.AppHost/SanApp.AppHost.csproj`, `SanApp.ServiceDefaults/SanApp.ServiceDefaults.csproj`, `SanApp.Domain.Tests/SanApp.Domain.Tests.csproj`, `SanApp.Application.Tests/SanApp.Application.Tests.csproj`, `SanApp.Infrastructure.Tests/SanApp.Infrastructure.Tests.csproj`, and `SanApp.Web.Tests/SanApp.Web.Tests.csproj` to `SanApp.slnx`.
- [X] T002 [P] Add solution-wide `Nullable` enablement, implicit usings, deterministic builds, and warning policy in `Directory.Build.props`.
- [X] T003 [P] Configure Aspire service defaults, structured logging, distributed tracing, and telemetry in `SanApp.ServiceDefaults/Extensions.cs`.
- [X] T004 Configure `SanApp.AppHost/AppHost.cs` to compose the Web project, PostgreSQL, and `SanApp.ServiceDefaults` without adding a REST/API service.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Build shared architecture, persistence, Identity, mediator, validation, and authorization foundations before implementing user stories.

- [X] T005 Create shared Domain stable identifier types in `SanApp.Domain/Users/ProgramUserId.cs`, `SanApp.Domain/Roles/RoleId.cs`, `SanApp.Domain/Permissions/PermissionId.cs`, and the common specification contract in `SanApp.Domain/Specifications/Specification.cs`.
- [X] T006 Define `OperationResult`, typed result errors, and non-exceptional validation/authorization failure shapes in `SanApp.Application/Common/Results/OperationResult.cs`.
- [X] T007 Register Cortex.Mediator 3.1.2, FluentValidation, handlers, validators, and pipeline behaviors in `SanApp.Application/DependencyInjection.cs`.
- [X] T008 Implement FluentValidation and structured logging pipeline behaviors in `SanApp.Application/Behaviors/ValidationBehavior.cs` and `SanApp.Application/Behaviors/LoggingBehavior.cs`.
- [X] T009 Define repository and Unit-of-Work abstractions in `SanApp.Application/Common/Persistence/IRepository.cs` and `SanApp.Application/Common/Persistence/IUnitOfWork.cs`; keep all EF Core types out of these contracts.
- [X] T010 Implement PostgreSQL EF Core context, Identity stores, migrations assembly, repository adapters, Unit of Work, specification evaluator, and an outer-layer dispatcher that publishes framework-agnostic Domain events through Cortex.Mediator only after commit in `SanApp.Infrastructure/Persistence/AppDbContext.cs`, `SanApp.Infrastructure/Persistence/Repositories/EfRepository.cs`, `SanApp.Infrastructure/Persistence/Repositories/EfUnitOfWork.cs`, `SanApp.Infrastructure/Persistence/Specifications/SpecificationEvaluator.cs`, and `SanApp.Infrastructure/Events/CortexDomainEventDispatcher.cs`.
- [X] T011 Add persistence model configurations in `SanApp.Infrastructure/Persistence/Configurations/AppUserConfiguration.cs`, `SanApp.Infrastructure/Persistence/Configurations/ProgramUserConfiguration.cs`, `SanApp.Infrastructure/Persistence/Configurations/RoleConfiguration.cs`, and `SanApp.Infrastructure/Persistence/Configurations/PermissionConfiguration.cs`; enforce unique normalized user email, unique role names, unique permission keys, and unique user-role/role-permission pairs.
- [X] T012 [P] Add the English-keyed permission catalog and German permission display metadata in `SanApp.Application/Permissions/PermissionCatalog.cs`, including `Users.View`, `Users.Manage`, `Roles.View`, `Roles.Manage`, `Permissions.View`, and `Permissions.Manage`.
- [X] T013 Implement additive effective-permission lookup through a Cortex.Mediator query in `SanApp.Application/Permissions/GetCurrentUserPermissionsQueryHandler.cs` and dynamic ASP.NET Core permission policies in `SanApp.Web/Authorization/PermissionRequirement.cs`, `SanApp.Web/Authorization/PermissionAuthorizationHandler.cs`, and `SanApp.Web/Authorization/PermissionPolicyProvider.cs`; do not implement deny grants.
- [X] T014 Configure ASP.NET Core Identity cookie authentication, account lockout, security-stamp validation, HTTPS-only protected links, and one shared password policy requiring at least 12 characters with uppercase, lowercase, digit, and non-alphanumeric characters in `SanApp.Web/Program.cs` and `SanApp.Infrastructure/Identity/IdentityConfiguration.cs`.
- [X] T015 Implement current-user authorization and account-status guards for Application handlers in `SanApp.Application/Authorization/ICurrentUserAuthorization.cs` and `SanApp.Application/Authorization/CurrentUserAuthorization.cs`.
- [X] T016 Define the email-sender contract in `SanApp.Application/Common/Email/IEmailSender.cs` and its SMTP implementation in `SanApp.Infrastructure/Email/SmtpEmailSender.cs`; source settings from protected configuration and never log secrets or tokens.
- [X] T017 Configure settings validation for bootstrap account, HTTPS public base URL, SMTP, PostgreSQL, shared password-reset rate-limit store, configurable invitation lifetime (72-hour default), and configurable password-reset lifetime (one-hour default) in `SanApp.Web/Configuration/OptionsValidation.cs`.
- [X] T018 Implement the `AdministratorAccessPolicy` Domain service and its Application orchestration/transactional Infrastructure checks in `SanApp.Domain/Users/AdministratorAccessPolicy.cs`, `SanApp.Application/Users/AdministratorInvariant.cs`, and `SanApp.Infrastructure/Persistence/Repositories/AdministratorInvariantRepository.cs`.
- [X] T019 Create common MudBlazor registration, German culture, and the accessible application layout shell in `SanApp.Web/Components/Layout/MainLayout.razor` and `SanApp.Web/Components/_Imports.razor`; use `CascadingValue`/`CascadingParameter` for local/hierarchical state, register `SanApp.Web/State/UserAccessState.cs` as a scoped cross-page service in `SanApp.Web/Program.cs`, and do not apply a global render mode.
- [X] T020 Configure xUnit/Moq project references and shared fixtures in `SanApp.Domain.Tests/SanApp.Domain.Tests.csproj`, `SanApp.Application.Tests/SanApp.Application.Tests.csproj`, `SanApp.Infrastructure.Tests/SanApp.Infrastructure.Tests.csproj`, and `SanApp.Web.Tests/SanApp.Web.Tests.csproj`; add bUnit to the Web.Tests project.

**Checkpoint**: Solution builds with nullable enabled; architecture references, Identity, Mediator dispatch, shared PostgreSQL persistence, permission policies, and Aspire observability are ready.

---

## Phase 3: User Story 1 - Sicherer Zugang und Anwendungsstart (Priority: P1) 🎯 MVP

**Goal**: Bootstrap administrator can sign in to a German app shell, anonymous registration is unavailable, and navigation/access are permission-sensitive.

**Independent Test**: Initialize an empty database twice; sign in with the configured initial administrator; verify the forced bootstrap-password change blocks other protected pages until a password meeting the 12-character and four-category policy is set; then verify the German overview and authorized navigation, anonymous self-registration denial, unauthorized direct-navigation denial, and non-secret component state across a circuit reconnect.

### Tests for User Story 1

- [X] T021 [P] [US1] Test repeatable initial Administrator, system roles, permission seeding, and required bootstrap-password-change state in `SanApp.Infrastructure.Tests/Identity/IdentitySeederTests.cs`.
- [X] T022 [P] [US1] Use bUnit and application tests to verify bootstrap password change accepts only passwords with at least 12 characters, uppercase, lowercase, digit, and non-alphanumeric characters; reject each missing/short boundary case with German feedback and block other protected pages until success in `SanApp.Web.Tests/Authentication/AuthenticationFlowTests.cs` and `SanApp.Application.Tests/Identity/ChangeBootstrapPasswordTests.cs`.
- [X] T023 [P] [US1] Test that the German navigation shows only permitted entries and direct page access is denied without the permission in `SanApp.Web.Tests/Authorization/PermissionNavigationTests.cs`.
- [X] T024 [P] [US1] Test persistence of non-secret component state through server-circuit pause and reconnect in `SanApp.Web.Tests/State/PersistentComponentStateTests.cs`.

### Implementation for User Story 1

- [X] T025 [US1] Implement idempotent initial Administrator account, protected Administrator role, full permission-catalog seeding, and `MustChangeBootstrapPassword` state from protected configuration in `SanApp.Infrastructure/Identity/IdentitySeeder.cs` and `SanApp.Infrastructure/Identity/SanAppIdentityUser.cs`.
- [X] T026 [US1] Implement sign-in, sign-out, protected-session checks, and forced bootstrap-password change that clears the change-required state only after the new password satisfies the shared policy in `SanApp.Application/Identity/SignInCommand.cs`, `SanApp.Application/Identity/SignInCommandHandler.cs`, `SanApp.Application/Identity/ChangeBootstrapPasswordCommandHandler.cs`, `SanApp.Application/Identity/ChangeBootstrapPasswordCommandValidator.cs`, and `SanApp.Application/Identity/SignOutCommandHandler.cs`.
- [X] T027 [US1] Add German sign-in, access-denied, and bootstrap-password-change pages without a public registration flow in `SanApp.Web/Components/Pages/Account/Login.razor`, `SanApp.Web/Components/Pages/Account/AccessDenied.razor`, `SanApp.Web/Components/Pages/Account/Authentication.razor`, and `SanApp.Web/Components/Pages/Account/ChangeBootstrapPassword.razor`; integrate FluentValidation into MudBlazor forms and apply `@rendermode InteractiveServer` locally to every interactive component.
- [X] T028 [US1] Add the German overview page with component-level `@rendermode InteractiveServer` in `SanApp.Web/Components/Pages/Home.razor`.
- [X] T029 [US1] Add permission-filtered MudBlazor drawer/menu entries and `AuthorizeView` guards in `SanApp.Web/Components/Layout/NavMenu.razor`; apply the render mode only to interactive components, never globally.
- [X] T030 [US1] Persist only non-secret critical overview state with `[PersistentState]` in `SanApp.Web/Components/Pages/Home.razor` and verify no credentials or tokens are serialized.
- [X] T031 [US1] Add PostgreSQL integration coverage for active admin bootstrap, forced password change before authorized access, and policy checks in `SanApp.Web.Tests/Integration/BootstrapAuthorizationTests.cs`.

**Checkpoint**: User Story 1 works independently; the app starts, the seeded Administrator signs in, and anonymous/unpermitted access is blocked.

---

## Phase 4: User Story 2 - Programm-Benutzer einladen und verwalten (Priority: P1)

**Goal**: Authorized managers create and maintain program users, invite them, lock/unlock/delete accounts, with every deletion removing the user's data completely.

**Independent Test**: A user with `Users.Manage` creates a user, sends/resends an invitation, and the invitee activates the account with a password meeting the 12-character and four-category policy; verify an invalid password leaves the account unactivated, a locked account is denied at sign-in and at the next protected handler call, deletion fully removes user data, and the last Administrator cannot be removed.

### Tests for User Story 2

- [X] T032 [P] [US2] Test required email/first-name/last-name validation, normalized unique email, invitation-only activation, and rejection of passwords shorter than 12 characters or missing uppercase/lowercase/digit/non-alphanumeric characters in `SanApp.Application.Tests/Users/CreateProgramUserTests.cs` and `SanApp.Application.Tests/Users/AcceptUserInvitationTests.cs`.
- [X] T033 [P] [US2] Test valid, expired (72-hour configurable default), used, and superseded invitation generations and delivery failures; verify invalid passwords do not activate the user in `SanApp.Application.Tests/Users/UserInvitationTests.cs`.
- [X] T034 [P] [US2] Test account lock/unlock, current-session rejection, and last-active-administrator protection in `SanApp.Application.Tests/Users/ProgramUserLockTests.cs`.
- [X] T035 [P] [US2] Test complete physical deletion of credentials, profile, role assignments, and invitation metadata, including rejection of final-Administrator deletion, in `SanApp.Application.Tests/Users/DeleteProgramUserTests.cs`.
- [X] T036 [P] [US2] Use bUnit to test German user-management and invitation-activation forms, FluentValidation integration/error display including each shared password-policy failure, confirmation, and permission denial in `SanApp.Web.Tests/Users/ProgramUserPagesTests.cs`.

### Implementation for User Story 2

- [X] T037 [P] [US2] Implement `ProgramUser` as an aggregate root with required `EmailAddress`, `FirstName`, `LastName`, and `Invited`/`Active`/`Locked` states in `SanApp.Domain/Users/ProgramUser.cs` and `SanApp.Domain/Users/EmailAddress.cs`; raise events in `SanApp.Domain/Users/Events/UserInvitationCreatedDomainEvent.cs`, `SanApp.Domain/Users/Events/UserInvitationAcceptedDomainEvent.cs`, `SanApp.Domain/Users/Events/ProgramUserLockedDomainEvent.cs`, and `SanApp.Domain/Users/Events/ProgramUserUnlockedDomainEvent.cs`.
- [X] T038 [P] [US2] Implement the `UserInvitation` lifecycle owned by `ProgramUser` with `ProgramUserId`, monotonically increasing `Generation`, `CreatedAtUtc`, `ExpiresAtUtc`, `Status` (`Pending`, `Sent`, `DeliveryFailed`, `Accepted`, `Superseded`, `Expired`), and `LastSentAtUtc` in `SanApp.Domain/Users/UserInvitation.cs`; use a configurable 72-hour default lifetime and persist no raw token.
- [X] T039 [US2] Add EF Core configuration and unique active invitation-generation constraints in `SanApp.Infrastructure/Persistence/Configurations/ProgramUserConfiguration.cs` and `SanApp.Infrastructure/Persistence/Configurations/UserInvitationConfiguration.cs`.
- [X] T040 [US2] Implement user create/update/list/details Cortex.Mediator commands, queries, specifications, and validators in `SanApp.Application/Users/CreateProgramUserCommandHandler.cs`, `SanApp.Application/Users/UpdateProgramUserCommandHandler.cs`, `SanApp.Application/Users/GetProgramUsersQueryHandler.cs`, and `SanApp.Application/Users/CreateProgramUserCommandValidator.cs`; enforce required email/first/last names and unique normalized email.
- [X] T041 [US2] Implement dedicated invitation token generation, activation, expiry, superseding, and SMTP delivery outcomes in `SanApp.Infrastructure/Identity/UserInvitationService.cs` and `SanApp.Application/Users/ResendUserInvitationCommandHandler.cs`; enforce the shared password policy before activation and ensure invalid passwords leave the user unactivated.
- [X] T042 [US2] Implement lock/unlock handlers and current-account status checks in `SanApp.Application/Users/LockProgramUserCommandHandler.cs` and `SanApp.Application/Users/UnlockProgramUserCommandHandler.cs`; update Identity security stamp after access-state changes.
- [X] T043 [US2] Implement `DeleteProgramUserCommandHandler` to completely remove credentials, profile, role assignments, and invitation metadata and reject deleting the final active Administrator in `SanApp.Application/Users/DeleteProgramUserCommandHandler.cs`; do not implement retention exceptions.
- [X] T044 [US2] Add German MudBlazor user list/detail/create/edit/lock/unlock/delete and resend-invitation pages with `[Authorize]` policies, explicit delete confirmation, FluentValidation-backed forms, and component-level `@rendermode InteractiveServer` on each interactive component in `SanApp.Web/Components/Pages/Users/ProgramUsers.razor`, `SanApp.Web/Components/Pages/Users/ProgramUserDetails.razor`, and `SanApp.Web/Components/Pages/Users/ProgramUserForm.razor`.
- [X] T045 [US2] Verify invitation, lock, role-change and deletion operations invalidate permission/authentication state and reject stale access on the next protected request in `SanApp.Infrastructure.Tests/Identity/UserAccessInvalidationTests.cs`.

**Checkpoint**: User Story 2 is independently testable; invite failures are explicit, old invite links stop working after resend, account deletion is complete, and Administrator safeguards hold.

---

## Phase 5: User Story 3 - Rollen und Rechte verwalten (Priority: P2)

**Goal**: Authorized managers administer dynamic roles, positive permission grants, and user-role assignments while protecting the Administrator role and preventing deletion of assigned roles.

**Independent Test**: Create two roles with different positive permission grants, assign both to one user, verify their effective rights are exactly the union, verify changes take effect, reject unauthorized management, preserve Administrator full access, and reject deleting an assigned role.

### Tests for User Story 3

- [X] T046 [P] [US3] Test role uniqueness, protected Administrator immutability, and deletion only when unassigned in `SanApp.Domain.Tests/Roles/RoleTests.cs`.
- [X] T047 [P] [US3] Test additive permission union across multiple roles and absence of deny semantics in `SanApp.Application.Tests/Authorization/EffectivePermissionTests.cs`.
- [X] T048 [P] [US3] Test role/permission/user assignment authorization and last-administrator invariant under concurrent updates in `SanApp.Application.Tests/Roles/RoleManagementTests.cs`.
- [X] T049 [P] [US3] Use bUnit to test German role/permission forms, FluentValidation integration/error display, and forbidden direct actions in `SanApp.Web.Tests/Roles/RoleManagementPagesTests.cs`.

### Implementation for User Story 3

- [X] T050 [P] [US3] Implement `Role` as an aggregate root with required normalized unique `Name`, protected-system flag, and deletion only when no users are assigned in `SanApp.Domain/Roles/Role.cs`; model permission grants as aggregate-owned state.
- [X] T051 [P] [US3] Implement positive-only `Permission`, immutable `PermissionKey` value object, and `RolePermissionGrant` with unique stable English keys and no deny field in `SanApp.Domain/Permissions/Permission.cs`, `SanApp.Domain/Permissions/PermissionKey.cs`, and `SanApp.Domain/Roles/RolePermissionGrant.cs`; raise events in `SanApp.Domain/Roles/Events/RolePermissionGrantedDomainEvent.cs` and `SanApp.Domain/Roles/Events/RolePermissionRevokedDomainEvent.cs`.
- [X] T052 [US3] Implement `ProgramUserRole` and enforce unique user-role pairs plus the active-administrator invariant in `SanApp.Domain/Users/ProgramUserRole.cs`.
- [X] T053 [US3] Add role, permission-grant, and user-role EF Core configurations and indexes in `SanApp.Infrastructure/Persistence/Configurations/RoleConfiguration.cs`, `SanApp.Infrastructure/Persistence/Configurations/RolePermissionGrantConfiguration.cs`, and `SanApp.Infrastructure/Persistence/Configurations/ProgramUserRoleConfiguration.cs`.
- [X] T054 [US3] Implement create/update/delete role, assign/remove role, and grant/revoke permission Cortex.Mediator command handlers, validators, and Specifications in `SanApp.Application/Roles/CreateRoleCommandHandler.cs`, `SanApp.Application/Roles/DeleteRoleCommandHandler.cs`, `SanApp.Application/Roles/AssignRoleCommandHandler.cs`, and `SanApp.Application/Permissions/GrantRolePermissionCommandHandler.cs`.
- [X] T055 [US3] Implement permission-catalog, role-list/details, and effective-current-user permission query handlers in `SanApp.Application/Roles/GetRolesQueryHandler.cs`, `SanApp.Application/Roles/GetRoleDetailsQueryHandler.cs`, and `SanApp.Application/Permissions/GetEffectivePermissionsQueryHandler.cs`; compute effective grants as the union of all assigned roles.
- [X] T056 [US3] Enforce stable protected Administrator identity and full active-catalog permission membership during idempotent initialization and every permission-catalog change in `SanApp.Infrastructure/Identity/IdentitySeeder.cs`.
- [X] T057 [US3] Implement German MudBlazor role, permission-catalog, permission-assignment, and user-role assignment pages with `[Authorize]` policy checks, FluentValidation-backed forms, and component-level `@rendermode InteractiveServer` on each interactive component in `SanApp.Web/Components/Pages/Roles/Roles.razor`, `SanApp.Web/Components/Pages/Roles/RoleForm.razor`, and `SanApp.Web/Components/Pages/Permissions/Permissions.razor`.
- [X] T058 [US3] Invalidate affected authentication/permission state by rotating Identity security stamps on role assignment and permission-grant mutations through Application handlers and `SanApp.Infrastructure/Identity/PermissionCacheInvalidator.cs`.

**Checkpoint**: User Story 3 is independently testable; grants are positive-only and additive, assigned roles cannot be deleted, and the Administrator retains every catalog permission.

---

## Phase 6: User Story 4 - Zugang wiederherstellen (Priority: P2)

**Goal**: Active users can safely request password recovery and set a new password without account enumeration or removing account locks.

**Independent Test**: Compare public responses for known/unknown emails, deliver a valid reset link to the controlled test mailbox, verify passwords meet the 12-character and four-category policy before credentials change, and test valid, expired, reused, throttled, and unavailable-rate-store cases.

### Tests for User Story 4

- [X] T059 [P] [US4] Test identical reset request results for known and unknown addresses, lock preservation, token expiry/reuse at the configurable one-hour default, and rejection of short passwords or passwords missing each required character category in `SanApp.Application.Tests/Identity/PasswordResetTests.cs`.
- [X] T060 [P] [US4] Test the shared rolling-window limits, trusted direct client IP handling, and unavailable counter-store behavior in `SanApp.Infrastructure.Tests/Identity/PasswordResetRateLimitTests.cs`.
- [X] T061 [P] [US4] Use bUnit to test German password-reset forms, FluentValidation integration/error display, neutral status, and invalid-token feedback in `SanApp.Web.Tests/Identity/PasswordResetPagesTests.cs`.

### Implementation for User Story 4

- [X] T062 [US4] Implement Identity data-protection reset token generation and password reset completion with a configurable one-hour default expiry and single use in `SanApp.Infrastructure/Identity/PasswordResetService.cs`.
- [X] T063 [US4] Implement `RequestPasswordResetCommand` and `CompletePasswordResetCommand` handlers and validators in `SanApp.Application/Identity/RequestPasswordResetCommandHandler.cs`, `SanApp.Application/Identity/CompletePasswordResetCommandHandler.cs`, `SanApp.Application/Identity/RequestPasswordResetCommandValidator.cs`, and `SanApp.Application/Identity/CompletePasswordResetCommandValidator.cs`; enforce the shared password policy and always return the same public request result for existing and unknown accounts.
- [X] T064 [US4] Implement shared-store throttling of three requests per normalized account email and ten per trusted direct client IP per rolling 60-minute window in `SanApp.Infrastructure/Identity/PasswordResetRateLimiter.cs`; do not trust unvalidated forwarded headers and send no email when the counter store is unavailable.
- [X] T065 [US4] Implement German password-forgotten and password-reset MudBlazor pages with token-safe feedback, FluentValidation-backed forms, no account enumeration, and component-level `@rendermode InteractiveServer` on each interactive component in `SanApp.Web/Components/Pages/Account/PasswordReset.razor` and `SanApp.Web/Components/Pages/Account/ForgotPassword.razor`.
- [X] T066 [US4] Invalidate authentication state after successful password change while preserving any administrative account lock in `SanApp.Infrastructure/Identity/PasswordResetService.cs`.

**Checkpoint**: User Story 4 is independently testable; reset tokens are bounded, one-use, secrets remain hidden, and the public response reveals no account existence.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Verify Constitution compliance, operational readiness, accessibility, and all acceptance scenarios across stories.

- [X] T067 [P] Add architecture tests preventing Domain-to-outer-layer references, application/Web DbContext references, and non-Infrastructure EF Core usage in `SanApp.Infrastructure.Tests/Architecture/LayerDependencyTests.cs`.
- [X] T068 [P] Add cross-story bUnit/component tests for German copy, keyboard accessibility, permission-filtered navigation, FluentValidation form integration, Cascading Parameters/scoped state/`[PersistentState]` behavior, component-level `InteractiveServer` on every interactive component, and absence of global render modes in `SanApp.Web.Tests/Architecture/BlazorConstitutionTests.cs`.
- [X] T069 Verify Aspire traces/logs correlate Web, Application, and Infrastructure operations without recording email addresses, passwords, reset tokens, or invitation tokens in `SanApp.Web.Tests/Observability/SecretRedactionTests.cs`.
- [X] T070 Document local secret configuration, test mail setup, database migration procedure, and the Aspire launch/test steps in `README.md` without adding REST API instructions for this feature.
- [X] T071 [P] Add Domain unit tests for specification evaluation, `EmailAddress`/`PermissionKey`, domain events, and `AdministratorAccessPolicy` in `SanApp.Domain.Tests/Specifications/SpecificationTests.cs`, `SanApp.Domain.Tests/Users/AdministratorAccessPolicyTests.cs`, and `SanApp.Domain.Tests/Events/DomainEventTests.cs`.
- [X] T072 [P] Add xUnit/Moq tests for Cortex.Mediator validation and structured-logging pipeline behaviors, including valid requests, validation failures, and expected Result errors, in `SanApp.Application.Tests/Behaviors/ValidationBehaviorTests.cs` and `SanApp.Application.Tests/Behaviors/LoggingBehaviorTests.cs`.
- [X] T073 Run `dotnet restore SanApp.slnx`, `dotnet build SanApp.slnx --no-restore`, and `dotnet test SanApp.slnx --no-build` for `SanApp.slnx`; record results and resolve warnings without blanket suppressions.
- [ ] T074 Execute every end-to-end scenario in `specs/001-sanitaetsdienst-user-access/quickstart.md` against a clean PostgreSQL database and controlled email test mailbox.

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; creates the solution and shared build/observability baseline.
- **Foundational (Phase 2)**: Depends on Setup and blocks every story; establishes common persistence, Identity, mediator, permissions, authorization, and UI shell.
- **User stories (Phases 3–6)**: Depend on the foundation. US1 and US2 are P1 and can proceed independently from the shared foundation. US3 builds on the role/permission authorization foundation; US4 uses the Identity/email foundation. Prefer P1 first, then P2.
- **Polish (Phase 7)**: Depends on all stories selected for release.

### User Story Dependencies

- **US1 (P1)**: Starts after Phase 2; no dependency on another story. Provides the MVP login and shell.
- **US2 (P1)**: Starts after Phase 2; depends on the shared user identity and permissions foundation but not on US3/US4 completion.
- **US3 (P2)**: Starts after Phase 2; its full dynamic role management uses permission policies and persistence from the foundation. User-facing role assignment integrates with US2 user records.
- **US4 (P2)**: Starts after Phase 2; depends on Identity/email contracts and shared infrastructure only. It can be developed independently of role administration.

### Parallel Opportunities

- Setup T002 and T003 can run independently after T001; Aspire AppHost T004 follows project creation and service defaults.
- Foundational T012 can proceed in parallel with persistence/Identity tasks after project scaffolding. Application behaviors and Infrastructure persistence work can be developed on separate files once interfaces exist.
- Within each story, listed tests target separate test files and may be authored in parallel; implementation tasks marked `[P]` touch distinct files and can proceed concurrently after prerequisites.
- After Phase 2, US1, US2, and US4 can be staffed in parallel if shared interfaces are frozen; US3 can begin role model and tests in parallel but role UI/assignment integration benefits from US2 user records.

## Parallel Example: User Story 2

```text
After Phase 2 and the T037/T038 entity contracts are agreed:
Task: T032 User creation and invitation password-policy tests in SanApp.Application.Tests/Users/CreateProgramUserTests.cs and SanApp.Application.Tests/Users/AcceptUserInvitationTests.cs
Task: T033 Invitation lifecycle tests in SanApp.Application.Tests/Users/UserInvitationTests.cs
Task: T034 Lock and administrator invariant tests in SanApp.Application.Tests/Users/ProgramUserLockTests.cs
Task: T037 ProgramUser entity in SanApp.Domain/Users/ProgramUser.cs
Task: T038 UserInvitation entity in SanApp.Domain/Users/UserInvitation.cs
```

## Implementation Strategy

### MVP First (User Story 1)

1. Complete Phase 1 Setup and Phase 2 Foundational tasks.
2. Complete Phase 3 User Story 1: idempotent Administrator seed, sign-in/out, German overview, access denial, and protected component state.
3. Run US1 independent tests and the build; deploy/demo only after configured secrets and database migration procedure are verified.

### Incremental Delivery

1. Setup + Foundation establish the deployable architecture and observability baseline.
2. Deliver US1 as the secure authenticated shell MVP.
3. Add US2 user invitation, locking, and deletion; test independently.
4. Add US3 dynamic role/permission management; test additive grants and protected Administrator invariants.
5. Add US4 password recovery; verify enumeration resistance and rate limiting.
6. Run cross-cutting polish and quickstart acceptance for the chosen release scope.

## Notes

- Every task begins with a checkbox and sequential task ID; `[P]` is used only for parallelizable work and story tasks have `[US1]`–`[US4]` labels.
- Tasks include explicit repository-relative file paths. Data-model field names, constraints, enum values, and behaviors are quoted in the applicable tasks.
- Tests are required by the Constitution and cover domain, application, infrastructure, and UI behavior using xUnit, Moq, and bUnit; NSubstitute is prohibited.
- No production endpoints or REST/API layer are introduced. Razor components contain presentation/state binding and delegate to Cortex.Mediator or scoped state services.
