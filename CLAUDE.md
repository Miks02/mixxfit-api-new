# CLAUDE.md

Guidance for AI agents working in this repository.

## Project

MixxFit API: ASP.NET Core (.NET 11, C# preview features such as `union`) minimal-API backend for a fitness platform with three roles: `Admin`, `Coach`, `Client`. It serves two clients, a web app (auth via HttpOnly cookies) and a mobile app (auth via tokens in the response body). PostgreSQL through EF Core 11 + Npgsql, ASP.NET Identity, JWT bearer.

- `MixxFit.Api/`: the API (single project, no class libraries).
- `MixxFit.UnitTests/`: unit tests (xUnit v3 on Microsoft Testing Platform).
- `MixxFit.IntegrationTests/`: integration tests against the real HTTP pipeline and a Postgres Testcontainer (needs Docker).
- `MixxFit.slnx`: solution. `.github/workflows/CI.yaml` builds, fails on a model change without a migration, and runs all tests on push and PR to `main`. `global.json` opts `dotnet test` into Microsoft Testing Platform. `dotnet-tools.json` pins `dotnet-ef`.

## Commands

Run from the repo root.

```
dotnet tool restore
dotnet build MixxFit.slnx
dotnet run --project MixxFit.Api
dotnet test --project MixxFit.UnitTests
dotnet test --project MixxFit.UnitTests --coverlet
dotnet test --project MixxFit.UnitTests --filter-class "MixxFit.UnitTests.Domain.Entities.Users.UserTests"
dotnet test --project MixxFit.UnitTests --filter-method "*Rotate_*"
dotnet test --project MixxFit.IntegrationTests
```

`dotnet test` needs `--project` (MTP mode); the old `--filter "FullyQualifiedName~..."` syntax is not the primary filter here. Coverage reports go to `TestResults/` (gitignored).

Migrations live in `MixxFit.Api/Infrastructure/Persistence/Migrations`:

```
dotnet ef migrations add <Name> --project MixxFit.Api --output-dir Infrastructure/Persistence/Migrations
dotnet ef migrations has-pending-model-changes --project MixxFit.Api
```

The app applies pending migrations and runs seeders on startup (`app.MapSeeders()` in `Program.cs`). In Development, OpenAPI and Scalar are mapped.

## Working agreements

- The developer writes in Serbian; reply in Serbian. Code, identifiers, comments and commit messages are in English.
- Do not commit, push or open PRs unless asked. The developer commits.
- Do not create migrations unless asked. When a model change needs one, say so. Before finishing a model change, run `has-pending-model-changes` so the developer knows.
- `appsettings.json` holds only empty placeholders (`""`). Real values go only in `appsettings.Development.json` (gitignored). Every new config key goes into both files.
- Comments and `/// <summary>` docs: add them sparingly, only where something is not obvious. Never mass-delete existing comments. Explanations belong in the chat reply.
- No em dashes in docs, comments or messages.
- Prefer verifying over assuming: build after changes, run the relevant tests, check generated DDL with `dotnet ef dbcontext script` when touching EF configuration.
- When porting from the sibling project CodeWithMixx (`../../CodeWithMixx/code-with-mixx-api`), stay close to the original but fix known issues rather than copying them.

## Architecture

### Layout

```
MixxFit.Api/
  Common/        Interfaces (IEndpoint, IHandler, IUserProvider, ICookieProvider, ITokenService, IUserClock), Results
  Domain/        Entities/<Area>/ (entity, <Area>Error, <Area>Constants, enums), IAuditable, ISoftDeletable
  Features/      Vertical slices: Features/<Area>/<UseCase>/
  Infrastructure/ Persistence, Security, Exceptions, Filters, Decorators, RateLimiting, ProblemDetails, Utility
```

### Vertical slices

Each use case is a folder `Features/<Area>/<UseCase>/` with `Endpoint`, `Handler`, `Request`, `Response` and a FluentValidation `Validator`. Shared types for an area go in `Features/<Area>/Common/`.

- Endpoint: implements `IEndpoint.MapEndpoint(IEndpointRouteBuilder)`. Discovered by reflection in `Infrastructure/EndpointMapper.cs` and mapped under a root `/` group that applies `RequireAuthorization()`, `ValidationFilter` and `ProblemDetailsFilter`, and documents `429` for every endpoint (the global rate limiter applies everywhere). Every endpoint is authenticated by default: public endpoints (login, register, refresh) must call `.AllowAnonymous()`.
- Handler: implements `IHandler<TRequest, TResponse>` returning `Task<Result<TResponse>>`. Handlers use `AppDbContext` directly (no repositories) and call domain factories and methods.
- Handlers are registered by a Scrutor scan (`AddHandlers()`) and wrapped by `LoggingDecorator` (`AddDecorators()`) in `InfrastructureRegistration.AddInfrastructure`.
- Prefer separate slices over one slice with branches. When two variants of a use case differ (e.g. web and mobile login), each gets its own slice with its own request, validator and handler, even if that duplicates some code. Do not merge them behind `if` checks or conditional validation. When the only difference is trivial and harmless for the other client (e.g. `Logout` always calling `RemoveAuthCookies`), keep one slice.
- Authorization policies are named after roles: `UserRoles.Admin`, `UserRoles.Coach`, `UserRoles.Client` (`Domain/Entities/Users/UserRoles.cs`). Use the constants, never string literals.

### Result pattern

`Common/Results/Result.cs` defines `public union Result<T>(T, Error);`. A method returns either a value or an `Error`, both by implicit conversion (`return user;`, `return UserError.EmailInvalid();`).

- Consume with pattern matching: `result switch { User u => ..., Error e => ... }` or `if (result is Error error)`. There is no `IsSuccess`. The union is a struct with `object? Value`; after an `Error` guard clause unwrap with `var user = (User)result.Value!;` (not `(User)(object)result`, which boxes the struct and throws). Prefer this guard clause over a `switch` with an unreachable `default`.
- In generic code add `where T : notnull`, otherwise the switch warns about unhandled `null` (CS8655).
- Extensions on the union work (both `this Result<T>` and C# 14 `extension<T>(Result<T> r)` blocks). `ResultHttpExtensions` maps `Result<T>` to typed HTTP results: `ToOk()`, `ToCreated(location)`, `ToNoContent()`. An `Error` becomes a `ProblemHttpResult` with the status from `ErrorType`, `errorCode` in extensions, and a generic detail for `ErrorType.Failure`.
- `Error(Code, Description, ErrorType)`; `ErrorType` drives the HTTP status. Each area has a static catalog `Domain/Entities/<Area>/<Area>Error.cs` (e.g. `UserError.FirstNameRequired()`; `AuthError` lives in `Domain/Entities/Auth/` without an entity). Codes are `<Area>.<Reason>`.
- `IdentityResultExtensions`: `ToError(email)` maps a failed `IdentityResult` caused by client input to `AuthError` (duplicate email or user name, then password rules) and throws for a succeeded result or other errors; `EnsureSucceeded(message)` throws `InvalidOperationException` (message plus every error code and description) for operations the client cannot make fail, such as role assignment and seeding. Use these instead of private helpers.
- Expected failures return `Error`. Exceptions are for programmer errors and broken invariants (e.g. `ArgumentException` in `RefreshToken` factories) and for the security exceptions handled in `Infrastructure/Exceptions/Handlers/`.

### Domain model

- Entities: private parameterless constructor, private setters, static factories, behavior methods. Collections are private `List<T>` exposed as `IReadOnlyCollection<T>` with field access mode configured in EF.
- Time-dependent domain methods take the current time as a parameter (`DateTime utcNow`); callers get it from `TimeProvider`. Never call `DateTime.UtcNow` in domain or services.
- `User : IdentityUser` is the aggregate root for role profiles. `User.CreateAdmin/CreateCoach/CreateClient` validate input (private `Validate`), return `Result<User>` and attach a 1:1 profile (`Admin`, `Coach`, `Client`, keyed by `UserId`). Profiles are created only through the aggregate (`internal static Create`). Admin starts with a confirmed email; Coach and Client do not.
- `RefreshToken`: stores only the SHA-256 hash (`HashToken`), never the raw token. `CreateForWeb` / `CreateForMobile` (mobile requires `DeviceName` and `Platform`). `Rotate` revokes the current token and returns the successor in the same session, carrying over session, client and device data. `Revoke` is idempotent and never erases `ReplacedByTokenHash` (reuse detection depends on it). Blank IP or User-Agent becomes `"Unknown"`; long values are truncated to `RefreshTokenConstants`.
- Limits live in `<Area>Constants` and are reused by EF configuration, validators and options validation (e.g. `UserConstants.MinPasswordLength` drives Identity's `RequiredLength`, `SeedUserOptions` and the register validator).
- Validators that call methods on a property (`Trim()`) use `.Cascade(CascadeMode.Stop)`: `required` JSON properties can still arrive as `null`, and without it the rule chain continues past `NotEmpty` and throws.

### Auth and security

- Identity + JWT bearer. Tokens are created with `JsonWebTokenHandler` in `Infrastructure/Security/TokenService.cs`. Claims: `sub`, `email`, `jti`, `sid` (session id), short `role` claims. Inbound, `sub` maps to `ClaimTypes.NameIdentifier`, `role` to `ClaimTypes.Role`, `sid` stays `sid`.
- The bearer reads the `AccessToken` cookie first (web), otherwise the `Authorization` header (mobile). JWT lifetime is checked by a custom `LifetimeValidator` on `TimeProvider`, not the system clock, so fake time in tests also expires tokens. Identity lockout (`UserManager`) and password reset token expiry (`DataProtectorTokenProvider`) still use the system clock.
- `ITokenService`: `CreateWebSessionAsync`, `CreateMobileSessionAsync`, `RotateAsync` (single `SaveChanges`; throws `DbUpdateConcurrencyException` when a parallel request rotated the same token, via the Postgres `xmin` row version), `RevokeAllUserTokensAsync`, `RevokeSessionAsync` (both via `ExecuteUpdate`). Returns `AuthTokens` with raw tokens and expirations.
- `IUserProvider`: current user id, session id (`Guid`), roles, User-Agent, IP. `ICookieProvider`: `GetRefreshToken`, `SetAuthCookies` (access, refresh and non-HttpOnly `Session` cookies together), `RemoveAuthCookies`. Cookie names and the refresh cookie path (`/auth`) are in `AuthCookies`.
- Auth endpoints come in separate web and mobile slices (`LoginWeb`, `LoginMobile`, ...), except `Logout` (`/auth/logout`), `LogoutAll` (`/auth/logout-all`) and `LogoutBySessionId` (`/auth/logout-session`), which serve both. Web slices (`/auth/...`) set cookies through `ICookieProvider` in the handler and read the refresh token only from the cookie; tokens never appear in the web response body. Mobile slices (`/auth/mobile/...`) return tokens in the body and read the refresh token only from the body. No endpoint accepts both sources.
- Refresh token lifetime depends on the client (`RefreshTokenOptions.GetLifetime(ClientType)`): web is shorter, mobile longer.

### Configuration

Every config section has an options class with `const string SectionName`, registered with `BindConfiguration`, `ValidateDataAnnotations` and `ValidateOnStart` (plus `.Validate(...)` for cross-field rules). Services inject `IOptions<T>`; do not read `IConfiguration` in services.

- `JwtConfig` -> `JwtOptions`, `RefreshConfig` -> `RefreshTokenOptions`, `CookieConfig` -> `AuthCookieOptions`, `Seed:Admin|Coach|Client` -> `*SeedOptions`, `Resend` -> `ResendOptions` and `Web` -> `WebClientOptions` (both in `Infrastructure/Emails/`) (all in `Infrastructure/Security/`).
- Do not name options classes `TokenOptions` or `CookieOptions` (they collide with Identity and ASP.NET types).
- Environment checks use `IHostEnvironment.IsDevelopment()` (passed into `AddInfrastructure`, `AddSecurity`, `AddPersistence`). Coach and Client seed options and seeding exist only in Development; Admin is seeded everywhere.

### Persistence

- `AppDbContext : IdentityDbContext<User>`; Identity tables renamed (`Users`, `Roles`, ...). Configurations in `Infrastructure/Persistence/Configurations/`, applied from the assembly.
- `ISoftDeletable` entities get a global `!IsDeleted` filter.
- `AuditInterceptor` sets `CreatedAt` / `UpdatedAt` on `IAuditable` via `TimeProvider`. `ExecuteUpdateAsync` bypasses it: set `UpdatedAt` explicitly.
- `DatabaseSeeder` uses Identity APIs only (`RoleManager`, `UserManager`) and wraps user creation and role assignment in a transaction.
- Enums are stored as strings (`HasConversion<string>()`) and serialized as strings in JSON.

### Cross-cutting

- Validation: FluentValidation validators are auto-registered; `ValidationFilter` validates every endpoint argument and returns `ValidationProblem`. Domain validation still runs; validators are the first line.
- Problem details: `CustomProblemDetails` gives framework errors `errorCode = General.*` and `type = urn:mixxfit-api:error:<code>`. Domain errors should use the same shape.
- Background jobs live in `Infrastructure/BackgroundServices/`. `CleanExpiredTokensJob` runs on start and every `CleanupIntervalInDays` (a `PeriodicTimer` on `TimeProvider`) and deletes whole sessions that ended (latest `RevokedAt ?? ExpiresAt`) more than `RetentionThresholdInDays` ago. It never deletes single tokens of a live session: rotated tokens are the reuse evidence and the oldest one is `ActiveSince`. The integration factory removes the hosted job; tests call `CleanAsync()` or start the job by hand. Full explanation of the rule and the SQL: `docs/CLEAN_EXPIRED_TOKENS_JOB.md`.
- Email: `IAuthEmailSender` (`Common/Interfaces`, password reset and password changed) is implemented by `Infrastructure/Emails/AuthEmailSender` on Resend, with the HTML templates copied from the old mixxfit-api. Reset links point to `Web:ClientUrl/reset-password?token=...&userId=...`; mobile users also reset on that web page (decided: no deep link and no 6-digit code for now); the lifetime shown in the email comes from `DataProtectionTokenProviderOptions.TokenLifespan`. Handlers catch and log send failures instead of returning them, so a provider outage never reveals whether an account exists.
- Exception handlers (registration order matters): `UnauthorizedAccess`, `TokensRevoked`, `RefreshTokenReuse`, `SecurityDbUpdate`, `AmazonS3`, `Global`.
- Rate limiting: global per-IP token bucket (`GlobalRateLimiter`) plus `AuthRateLimiter` (policy `AuthRateLimiter.PolicyName`, sliding window of 5 requests per minute per IP, copied from CodeWithMixx). Every `Features/Authentication` endpoint that signs in, rotates or revokes calls `.RequireRateLimiting(AuthRateLimiter.PolicyName)` (429 is documented once on the root group, not per endpoint); the budget is shared across all of them per IP. `GetMe` is exempt because clients call it on every page load; `ForgotPassword` uses `ForgotPasswordRateLimiter` instead.
- Logging: Serilog (Console, Debug, Seq). Request logs include the user id. `LoggingDecorator` will log every handler once enabled; no per-handler logging.
- `IUserClock`: client-local time from the `TimeZoneId` header, falling back to UTC.

## Testing

- Unit tests cover the domain and services that can be tested without mocks, using real lightweight objects (`DefaultHttpContext`, `HttpContextAccessor`, `ClaimsPrincipal`, `Options.Create`), and only for branches the integration tests do not reach (e.g. `CookieProvider` with a configured `Domain`). If a test would need mocks, it belongs in integration tests. No database or HTTP pipeline in unit tests. Anything needing the database or the HTTP pipeline (handlers, endpoints, EF behavior such as `xmin` concurrency or `ExecuteUpdate`, seeders) belongs in `MixxFit.IntegrationTests`. Do not fake EF to unit test database behavior.
- Stack: xUnit v3, AwesomeAssertions, NSubstitute, `Microsoft.EntityFrameworkCore.InMemory`, `MockQueryable.Core`. `Xunit` is a global using.
- Layout mirrors the API (`MixxFit.UnitTests/Domain/Entities/Users/UserTests.cs`). One class per SUT named `<Type>Tests`. Test names: `Method_Condition_ShouldResult`.
- Use fixed UTC dates (`DateTimeKind.Utc`), never the real clock. Pass `TestContext.Current.CancellationToken` to async calls.
- Cover edge cases deliberately: null, empty, whitespace, exactly at a limit, one over the limit, time boundaries (one tick before, exactly at, after).
- `Result<T>` is a wrapper: `result.Should().BeOfType<Error>()` fails. Unwrap with pattern matching (see `CreateValid` / `CreateInvalid` helpers in `UserTests`).
- Do not write tests that lock in a bug. Report the bug instead.
- Integration tests: `IntegrationTestFactory` (`WebApplicationFactory<Program>`, environment `Testing`) starts a `postgres:17` container, sets every required config key with `UseSetting`, gives every request a unique remote IP through a test `IStartupFilter` (TestServer requests have none, so all tests would share one rate limit partition; set `IntegrationTestFactory.RemoteIpHeader` to pin an IP, as `AuthRateLimiterTests` does), and replaces `TimeProvider` with `factory.Time` (`FakeTimeProvider`, starts at `TestConstants.StartTime` in 2100 because `CookieContainer` drops cookies that look expired by the real clock; it stands still, moves only via `Advance` / `SetUtcNow`, is not reset between tests but `ResetDatabaseAsync` moves it to the next whole minute, so derive expectations from `factory.Time.GetUtcNow()`; Postgres stores microseconds and JWT `exp` whole seconds, so never leave the clock at sub-microsecond values across a write you assert on). Lockout expiry and reset token expiry cannot be tested with fake time. `IAuthEmailSender` is replaced by `factory.Emails` (`FakeAuthEmailSender`): it records sent emails (read the reset token from it) and `Emails.Fail = true` simulates a provider outage; it is cleared on reset. Test classes use `IClassFixture<IntegrationTestFactory>` as in CodeWithMixx: each class gets its own factory and container, classes run in parallel, tests within a class run sequentially; call `factory.ResetDatabaseAsync()` in `InitializeAsync` (Respawn empties all tables, then roles and the admin are seeded again). A new config key must also be set in the factory, or startup validation fails.
- Integration helpers: `CreateHttpsClient()` (cookies, HTTPS because auth cookies are `Secure`), `CreateWebClientAsync` / `CreateAdminWebClientAsync` (log in through `/auth/login`), `CreateMobileClientAsync` / `CreateAdminMobileClientAsync` (log in through `/auth/mobile/login`, bearer header), `ToEndpointResponse()` and `GetCookie()` in `Common/HttpResponseExtensions`; `Features/Authentication/AuthTestUtilities` reads users and refresh tokens (per user or per session) from the database, creates a second user (`CreateClientUserAsync`), asserts cookie deletion (`ShouldRemoveAuthCookies`) and reads validation problems, and checks access token claims (`ShouldBeAccessTokenFor`). `CreateWebClientAsync` and `CreateMobileClientAsync` return the client together with the login response (use `ActiveSessions.CurrentSessionId()`).
- Commit types in history: `feat`, `refactor`, `tests`, `chore`, written as `type(scope): Description`.

## Current state

Done: refresh token entity and persistence, JWT setup, options with startup validation, user and cookie providers, token service, role profiles, seeding, user domain validation, `ResultHttpExtensions`, `AuthError`, `LoginWeb`, `LoginMobile`, `RegisterWeb` (public sign-up creates a `Client`, then signs in like `LoginWeb`: user, role and first session in one transaction, 201 with `Location: /auth/me`, duplicate email incl. a parallel race maps to `Auth.EmailAlreadyInUse`), `RegisterMobile` (same, with device name and platform, mobile session, tokens in the body, no cookies), `GetMe` (`GET /auth/me`, both clients: user data, roles from the token claims and active sessions, the login response without tokens; `User.NotFound` 404 when the user was deleted while the token is still valid; meant to grow with more profile data), `ForgotPassword` (`/auth/forgot-password`, always 204, `ForgotPasswordRateLimiter` 1 per minute per IP), `ResetPassword` (`/auth/reset-password`, one slice for both clients: wrong token or unknown user gives `Auth.InvalidPasswordResetToken`; on success clears lockout, revokes all sessions, removes cookies, sends the password changed email), `Logout`, `LogoutAll` and `LogoutBySessionId` slices (all three serve both clients: `Logout` revokes the session from the `sid` claim, `LogoutAll` revokes all user tokens, both always remove auth cookies, which is harmless on mobile; `LogoutBySessionId` revokes a session of the current user, returns 204 even when nothing matched, and removes cookies only for the current session; `RotateTokensWeb` (cookie, 204) and `RotateTokensMobile` (body in, tokens out) each do the checks inline: find the token by hash; a rotated token within `ReuseGracePeriodInSeconds` of its rotation returns 409 `Auth.TokenAlreadyRotated` (parallel refresh, cookies kept, client retries the original request), after it counts as reuse (revoke all + `RefreshTokenReuseException`); expired, logged-out or other-client tokens return 401; a `DbUpdateConcurrencyException` from `RotateAsync` also returns 409 `Auth.TokenAlreadyRotated`; on 401 the mobile client just drops its tokens locally), unit tests for `User`, `RefreshToken`, `Result<T>`, `Error`, `ResultHttpExtensions`, `IdentityResultExtensions`, error catalog conventions (`ErrorCatalogTests`: `<Area>.` prefix, defined type, unique codes; add new catalogs to its list), `UserProvider`, `CookieProvider` and `SessionDeviceResolver`, integration test project setup, integration tests for `LoginWeb`, `LoginMobile`, `RegisterWeb`, `RegisterMobile`, `ForgotPassword`, `ResetPassword`, `GetMe`, `AuthRateLimiter`, `Logout`, `LogoutAll`, `LogoutBySessionId`, `RotateTokensWeb` and `RotateTokensMobile`, GitHub Actions CI (`.github/workflows/CI.yaml`: tool restore, restore, Release build, `has-pending-model-changes`, all tests on push and PR to `main`; 15 min timeout, newer pushes cancel older runs).

Not done yet: email confirmation, a dedicated sessions endpoint (`GetMe` already lists them), CORS, integration tests for the remaining auth endpoints.
