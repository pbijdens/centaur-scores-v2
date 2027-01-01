# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

The Centaur Scores REST API — an ASP.NET Core 10, controller-based backend for tenant administration, matches, competitions, scorekeeper devices, and live score consumers. It is one project inside a larger multi-repo workspace (sibling directories at `../`); the root system spec lives at `../documentation/DESIGN.md`. The complete human-readable endpoint guide is [API_ENDPOINTS.md](API_ENDPOINTS.md) — keep it up to date whenever a change affects the API surface. [README.md](README.md) covers general project/setup info.

There is also a running project memory file at [MEMORY.md](MEMORY.md) in this repo, written in the same spirit as this file but focused on decisions/conventions/gotchas discovered while building specific features (schema-drift lessons, migration-snapshot gotchas, per-endpoint quirks). Check it for detail beyond what's summarized here.

## Commands

- `dotnet run --project CentaurScores.Api` (or `./run-dev.sh`, which also sets `ASPNETCORE_ENVIRONMENT=Development` and `ASPNETCORE_URLS=http://localhost:5080`) — start the API
- `dotnet build` — build the solution
- `dotnet test CentaurScores.Api.Tests/CentaurScores.Api.Tests.csproj` — run the xUnit test suite

Run `dotnet build` and `dotnet test CentaurScores.Api.Tests/CentaurScores.Api.Tests.csproj` after backend changes — this is the project's required validation pair.

`dotnet ef database update --project CentaurScores.Api/CentaurScores.Api.csproj` applies migrations to a new database. The development seed contains tenant `00000000-0000-0000-0000-000000000001` and account `centaurscores`/`centaurscores`; the dev database at `appsettings.Development.json` is `centaurscores2`. API discovery is available at `/swagger` and `/swagger/v1/swagger.json` when the API is running.

## Architecture

**Layout**: code is organized by namespace under `CentaurScores.Api/` — `Domain` (entities), `Contracts` (DTOs, including `Contracts.ApiError`), `Application` (business logic/services/policies), `Infrastructure` (EF Core persistence), and `Api/Controllers` (HTTP endpoints). Keep responsibilities in the matching namespace; put reusable business rules and complex logic in `Application` services rather than controllers, and cover them with xUnit tests in `CentaurScores.Api.Tests`.

**Persistence**: EF Core through Pomelo for MySQL. Database table and column names must stay lowercase. Use migrations for schema changes — never replace the database with an in-memory store. See MEMORY.md for two recurring migration pitfalls: hand-authored non-nullable `AddColumn` migrations need an explicit `defaultValue:`, and hand-writing migration `.cs` files without regenerating `ApplicationDbContextModelSnapshot.cs` leaves the snapshot stale.

**Tenancy and timestamps**: scope all authenticated data access to the tenant from the JWT claims. Keep timestamps in UTC; use `DateOnly` for timezone-agnostic dates.

**Coded errors**: when an endpoint's failure needs to drive specific UI behavior (auth, account creation/update, restore, etc.), return `Contracts.ApiError { code, message }` instead of a plain `{ message }` — `code` is the stable contract the client switches on, `message` is for logs only. See `API_ENDPOINTS.md` for the known codes; extend this pattern for new endpoints whose failures the UI needs to react to specifically.

**Match CSV export** keeps columns aligned with the ordered `keyboard` and `categoryOrder` arrays in `Match.KeyboardJson`; use `IScoringService` for grouped-end totals. Rows are ordered by device `SortOrder`, then by the participant's `DeviceLane` annotation, then by `DeviceOrder` on that device, then by full name, with unassigned participants (no `DeviceId`) sorted last; the first column is the assigned device's name (empty when unassigned), the second is `DeviceLane` (empty when unset).

**Lane-assignment Excel export** (`GET .../lanes.xlsx`) is built by the pure static `Application/LaneAssignmentExcelExport` (ClosedXML, no DI) from `LaneSheetParticipant` rows the controller prepares; it shares `LoadMatchCategoriesAsync`/`CategoryValueName` with the CSV export so category columns stay in match `categoryOrder`.

**Competition Excel export** (`GET /api/competitions/{id}/export.xlsx`) is built by the pure static `Application/CompetitionExcelExport` from `ICompetitionService.BuildExport` (which shares one `Compute` pass with `BuildResults`, so the export and the results screen can't disagree). Its `Data`/`Metadata` sheets come from `ParticipantListExcelService.WriteParticipantSheets` - change the participant list export there and the competition export follows; competition columns are only ever appended to the right via `ParticipantListExtraColumn`.

**External results** (`POST /api/matches/find`, [../documentation/FIND-MATCHES.md](../documentation/FIND-MATCHES.md)): logic lives in `Application/MatchFindService.cs`. Its `MatchFindController` is the one authenticated controller that does not derive from `ApiControllerBase`, because external systems call it with the tenant-less login token; it scopes data by the account's authorized tenants instead. `Category.ApiName` is used only there and in the category editor.

**Published results** (`GET /published-results/{slug}`, anonymous; set via `PUT /api/{matches|competitions}/{id}/publication`): slug rules and the cross-table uniqueness check live in `Application/PublishedSlugs.cs` (`Normalize` must match `normalizeSlug` in the web UI), the response is built by `Application/PublishedResultsService.cs` (match ranking via `ILiveScoringService.BuildPublishedBlocks`, competition figures from `ICompetitionService.BuildExport`, cached 15s per slug). The endpoint sends `X-Robots-Tag` via `[NoIndex]` and is rate limited per client by `Application/PublicRateLimiting.cs` - put any new expensive anonymous endpoint behind the same policy.

**System health** (`GET /api/health`, anonymous, shown by the web UI's `/status` page; see API_ENDPOINTS.md): one `IHealthCheck` per concern in `Application/SystemHealthChecks.cs` (testable rules in static `Evaluate` methods), registered with names, order and timeouts in `SystemHealthRegistration` (`Application/SystemHealth.cs`); `SystemHealthService` caches a run for 15s and decides who sees details. Callers without details never see checks tagged `sensitive`, not even in the overall status - tag any new check whose name or status would help an attacker. `version` is only returned to signed-in sessions. The seeded default account's password is handled by `DefaultAccount` (`Application/AuthService.cs`), shared by the health check and `GET /api/auth/me`'s `mustChangePassword`. Options are the `Health` config section (`HealthOptions`). The plain `/health` in `Program.cs` is a separate cheap liveness probe for deploy scripts and Docker - don't make it heavier.

**Scorekeeper contract**: implemented in `Application/ScorekeeperService.cs` — keep all participant policy, ordering, projection, and optimistic score conflict logic there, with `PublicScoresController` limited to anonymous routing, active-match checks, logging, and response status mapping. Preserve the public live-score and scorekeeper endpoints described in the specification.

## Conventions

- Respect the repository's `.editorconfig` settings when editing or formatting code.
- Keep code clean and readable; no multiple statements on a single line.
- Document non-obvious code segments and important implementation choices with concise comments.
- After finishing an activity, update CLAUDE.md, MEMORY.md, and — if it impacted the API surface — API_ENDPOINTS.md.
