# SocialFlow AI — Workspace Implementation

## Task 25.01.01 — Domain Entities & Roles

### Objective

Introduce the domain models required for
workspace management and multi-tenancy.

### Domain Models

- Workspace
- WorkspaceMember
- WorkspaceRole

### Design Decisions

- UUID identifiers.
- Workspace-scoped roles: Owner, Admin, Member.
- Explicit workspace membership entity.
- Default timezone: Europe/Istanbul.
- Initial workspace version: 1.
- Nullable membership revocation timestamp.
- Nullable workspace disabling timestamp.
- UTC timestamps.
- No dependency from Domain to Infrastructure.

### Testing

- Build: Passed.
- WorkspaceDomainTests: 5/5 passed.
- Code review: Approved.

### Scope

EF Core mappings, database constraints,
migrations, services and API endpoints
are deferred to subsequent tasks.

## Task 25.01.02 — EF Core Configurations & Relationships

### Objective

Configure relational mappings for the Workspace
and WorkspaceMember domain entities.

### Implemented Configurations

- WorkspaceConfiguration
- WorkspaceMemberConfiguration

### Database Design

- UUID primary key for Workspaces.
- Composite primary key for WorkspaceMembers.
- Required foreign keys with RESTRICT delete behavior.
- Maximum workspace name length: 120.
- Maximum time zone length: 64.
- Default time zone: Europe/Istanbul.
- Initial workspace version: 1.
- Version configured as a concurrency token.
- Application-managed version values.
- Lowercase string storage for workspace roles.
- Check constraints for names, time zones,
  versions and membership roles.
- Composite indexes for workspace ownership
  and membership queries.

### Testing

- WorkspaceConfigurationTests: 8 test cases.
- WorkspaceDomainTests: 5 existing test cases.
- Build: passed.
- Combined unit tests: passed.

### Security Maintenance

- Updated ASP.NET Core Identity packages
  to version 10.0.16.
- Aligned EF Core packages with version 10.0.16.
- Addressed GHSA-47j5-f64q-w7xc
  and GHSA-fq9x-gv3c-8fxr.
- Corrected the workspace time zone constraint.
- Corrected the membership role constraint.
- Standardized the workspace_id column name.

### Scope

Configurations are validated using an isolated
test DbContext with the Npgsql provider.

Production DbContext registration, database
migration and PostgreSQL constraint enforcement
are deferred to subsequent tasks.

## Task 25.01.03 — DbContext & Database Migration

### Objective

Integrate workspace entities into the production
ApplicationDbContext and introduce the workspace
database schema.

### Implementation

- Registered Workspaces and WorkspaceMembers DbSets.
- Registered both EF Core entity configurations.
- Preserved existing ASP.NET Core Identity mappings.
- Generated AddWorkspaceFoundation migration.
- Updated the ApplicationDbContext model snapshot.
- Retained existing Identity migrations.

### Database Integrity

- Workspace and membership primary keys.
- Required foreign keys.
- Restricted deletion behavior.
- Workspace name and timezone constraints.
- Positive version constraint.
- Allowed membership role constraint.
- Duplicate membership prevention.

### Testing

- WorkspaceDomainTests: 5 test cases.
- WorkspaceConfigurationTests: 8 test cases.
- WorkspaceMigrationTests: 2 test cases.
- Combined workspace tests: Pending verification.
- Full backend regression: Pending verification.
- Local database migration: Pending verification.
- NuGet vulnerability audit: Pending verification.

### Scope

Workspace API endpoints, business validation,
owner creation transactions and tenant
authorization are deferred to subsequent tasks.