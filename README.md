# MixxFit API

[![ci](https://github.com/Miks02/mixxfit-api-new/actions/workflows/CI.yaml/badge.svg)](https://github.com/Miks02/mixxfit-api-new/actions/workflows/CI.yaml)

MixxFit API is the backend of a fitness platform with three roles: `Admin`, `Coach` and `Client`. It is a C# minimal API targeting **.NET 11**, built as a single project inside a single solution and organized with **Vertical Slice Architecture (VSA)**: every use case lives in its own folder with its endpoint, handler, request, response and validator.

The API serves two clients:
- a **web app**, which receives tokens in HttpOnly cookies
- a **mobile app**, which receives tokens in the response body

## Tech Stack

| Area | Technology |
|---|---|
| Runtime | .NET 11, C# with `union` types |
| Web | ASP.NET Core minimal APIs, OpenAPI + Scalar (Development) |
| Data | PostgreSQL, EF Core 11, Npgsql |
| Identity | ASP.NET Core Identity, JWT bearer (`JsonWebTokenHandler`) |
| Validation | FluentValidation, domain validation |
| DI | Scrutor (handler scanning, decorators) |
| Logging | Serilog (Console, Debug, Seq) |
| Sessions | UAParser (browser, OS and device of each session) |
| Email | Resend |
| Testing | xUnit v3 on Microsoft Testing Platform, AwesomeAssertions, NSubstitute, coverlet |
| Integration testing | `WebApplicationFactory`, Testcontainers (PostgreSQL), Respawn, `FakeTimeProvider` |
| CI | GitHub Actions |

## Project Structure

The solution has three projects and a CI workflow:

| Path | Purpose |
|---|---|
| `MixxFit.Api/` | The API, a single project |
| `MixxFit.UnitTests/` | Unit tests for the domain and services that need no mocks |
| `MixxFit.IntegrationTests/` | Integration tests against the real HTTP pipeline and a PostgreSQL container |
| `.github/workflows/` | CI |
| `global.json`, `dotnet-tools.json` | Microsoft Testing Platform for `dotnet test`, pinned `dotnet-ef` |

Inside `MixxFit.Api/` code is grouped by role, not by technical layer:

| Folder | What goes there |
|---|---|
| `Common/Interfaces/` | Contracts the features depend on and infrastructure implements: `IEndpoint`, `IHandler`, token, cookie, user, clock and email services |
| `Common/Results/` | The result pattern: `Result<T>`, `Error`, and extensions that turn results and Identity results into responses or errors |
| `Domain/Entities/<Area>/` | One folder per area with its entity, error catalog (`<Area>Error`), constants and enums. An area can have only an error catalog, like `Auth/` |
| `Features/<Area>/<UseCase>/` | One folder per use case (vertical slice), for example `Features/Authentication/LoginWeb/` |
| `Features/<Area>/Common/` | Types shared by the slices of one area |
| `Infrastructure/` | Implementations and cross-cutting concerns, one folder each: persistence, security, emails, rate limiting, exception handlers, filters, decorators, problem details |

The test projects mirror these paths, for example `MixxFit.UnitTests/Domain/Entities/Users/UserTests.cs` or `MixxFit.IntegrationTests/Features/Authentication/LoginWebTests.cs`.

## Vertical Slices

Each slice, for example `Features/Authentication/LoginWeb/`, contains:
- `*Endpoint.cs`: implements `IEndpoint` and maps the route.
- `*Handler.cs`: implements `IHandler<TRequest, TResponse>` and holds the use case logic. It works with `AppDbContext` directly (no repository layer) and calls domain factories and methods.
- `*Request.cs` / `*Response.cs`: transport models. Domain entities are never returned to clients.
- `*Validator.cs`: FluentValidation rules for the request.

Types shared inside one area go into `Features/<Area>/Common/`.

**Separate slices over branching.** When two variants of a use case differ, for example web and mobile login, each gets its own slice with its own request, validator and handler, even if that duplicates some code. One slice handles both only when the difference is trivial and harmless for the other client (`Logout` always removing auth cookies is a no-op for the mobile app).

**No manual registration.** `EndpointMapper` finds every `IEndpoint` by reflection and maps it under a root group that applies `ValidationFilter`, `ProblemDetailsFilter` and `RequireAuthorization()`. Endpoints are authenticated by default, and public ones (login, register, token rotation, password reset) opt out with `.AllowAnonymous()`. Handlers are registered through a Scrutor scan and wrapped by `LoggingDecorator`, so individual handlers do not log their own start, success or failure.

## Result Pattern / Error Handling

Expected failures are values, not exceptions. `Result<T>` is a C# union of a value or an `Error`:

```csharp
public union Result<T>(T, Error);

public static Result<User> CreateClient(string firstName, string lastName, string email)
{
    if (Validate(firstName, lastName, email) is { } error)
        return error;      // implicit conversion to Result<User>

    return user;           // implicit conversion to Result<User>
}

var message = result switch
{
    User user => $"Created {user.Email}",
    Error error => error.Description
};
```

- `Error(Code, Description, ErrorType)`. `ErrorType` (`Validation`, `NotFound`, `Unauthorized`, `Forbidden`, `Conflict`, `TooManyRequests`, `Failure`) decides the HTTP status.
- Each domain area owns an error catalog with codes `<Area>.<Reason>`, for example `UserError.EmailInvalid()` (`User.EmailInvalid`) or `AuthError.TokenAlreadyRotated()` (`Auth.TokenAlreadyRotated`). Unit tests enforce the prefix, a defined type and unique codes across all catalogs.
- `ResultHttpExtensions` turns a result into a typed HTTP result, so endpoints contain no success or failure branching:

```csharp
var result = await handler.HandleAsync(request, ct);
return result.ToOk();          // 200 or ProblemDetails
// result.ToCreated(x => $"/items/{x.Id}")   201 or ProblemDetails
// result.ToNoContent()                       204 or ProblemDetails
```

  An `Error` becomes `ProblemDetails` with the status from its `ErrorType` and an `errorCode` extension. For `ErrorType.Failure` the description is replaced by a generic message so internal details never reach the client. Operations without data return the `Updated` or `Deleted` marker records.
- `IdentityResultExtensions` bridges ASP.NET Identity: `ToError(email)` maps a failed `IdentityResult` caused by client input (duplicate email, invalid token, password rules) to an `AuthError`, and `EnsureSucceeded(message)` throws for operations the client cannot make fail, such as role assignment and seeding.
- Exceptions are reserved for broken invariants (for example `ArgumentException` from `RefreshToken` factories), infrastructure failures, and security events such as refresh token reuse, which have dedicated `IExceptionHandler` implementations.

## Domain Model

- Entities have private constructors and setters and expose static factories and behavior methods. Collections are private `List<T>` exposed as `IReadOnlyCollection<T>`.
- **`User`** extends `IdentityUser` and is the aggregate root for role profiles. `User.CreateAdmin`, `CreateCoach` and `CreateClient` validate names and email inside the entity and attach the matching `Admin`, `Coach` or `Client` profile, so the user and the profile are inserted in the same `SaveChanges`. `UpdateLastLogin` records each successful login (`LastLogin` is `null` until the first one).
- **`RefreshToken`** stores only a SHA-256 hash of the token. Each token belongs to a session (`SessionId`) and a client type (`Web` or `Mobile`, with device name and platform for mobile). `Rotate` revokes the current token and returns its successor in the same session; `Revoke` is idempotent so the evidence needed for reuse detection is never overwritten.
- Domain methods that depend on time receive it as a parameter. Services and handlers take it from `TimeProvider`, never from `DateTime.UtcNow`.

## Authentication / Authorization

JWT access tokens with persisted, rotating refresh tokens and **multiple concurrent sessions per user** (one refresh token chain per device or browser).

### Endpoints

| Endpoint | Client | Auth | Success |
|---|---|---|---|
| `POST /auth/login` | web | anonymous | `200` user, roles and active sessions; sets auth cookies |
| `POST /auth/mobile/login` | mobile | anonymous | `200` user, roles, active sessions and both tokens (device name and platform required) |
| `POST /auth/register` | web | anonymous | `201` (`Location: /auth/me`) with the same body as web login; creates a `Client` and signs in with auth cookies |
| `POST /auth/mobile/register` | mobile | anonymous | `201` (`Location: /auth/me`) with the same body as mobile login; creates a `Client` and signs in (device name and platform required) |
| `GET /auth/me` | both | access token | `200` user, roles and active sessions, the login response without tokens |
| `POST /auth/rotate-tokens` | web | anonymous, refresh token from cookie | `204`; sets new auth cookies |
| `POST /auth/mobile/rotate-tokens` | mobile | anonymous, refresh token in body | `200` new token pair |
| `POST /auth/forgot-password` | both | anonymous, 1 request per minute per IP | `204` always; emails a reset link when the account exists |
| `POST /auth/reset-password` | both | anonymous, token from the email | `204`; sets the new password, clears lockout, revokes every session, removes auth cookies, emails a confirmation |
| `POST /auth/logout` | both | access token | `204`; revokes the current session (from the `sid` claim) and removes auth cookies |
| `POST /auth/logout-all` | both | access token | `204`; revokes every session of the user and removes auth cookies |
| `POST /auth/logout-session` | both | access token | `204`; revokes one session of the current user by id, also when nothing matched |

| Error code | Status | When |
|---|---|---|
| `Auth.LoginFailed` | 401 | unknown email or wrong password (identical response for both) |
| `Auth.EmailAlreadyInUse` | 400 | registration with an email that already exists (case and surrounding spaces ignored) |
| `Auth.AccountLocked` | 429 | too many failed logins (Identity lockout) |
| `Auth.MissingToken` | 401 | web rotation without a refresh cookie |
| `Auth.ExpiredToken` | 401 | refresh token unknown, expired, logged out or issued for the other client type |
| `Auth.TokenAlreadyRotated` | 409 | a parallel request has just rotated the same token: the client retries its original request |
| `User.NotFound` | 404 | `GET /auth/me` for a user deleted while the access token is still valid |
| `Auth.InvalidPasswordResetToken` | 400 | reset token wrong, already used, superseded or expired, or unknown user id |
| `Auth.SecurityBreach` | 401 | an already rotated token is reused after the grace period: every session of the user is revoked |

### Tokens and sessions

- **Access token:** short-lived JWT with `sub`, `email`, `jti`, `sid` (session id) and `role` claims. The bearer reads the `AccessToken` cookie for web and the `Authorization` header for mobile, so protected endpoints work for both clients without changes. Its lifetime is validated against `TimeProvider`, the same clock the rest of the app uses.
- **Refresh token:** random 64-byte Base64Url value, stored hashed. Lifetime depends on the client type (mobile sessions last longer than web sessions) and slides on every rotation. A token only rotates on the endpoint of its own client type.
- **Web vs mobile:** web slices set cookies through `ICookieProvider` and read the refresh token only from its cookie; tokens never appear in a web response body. Mobile slices return tokens in the body and read the refresh token only from the body.
- **Cookies:** `AccessToken` and `RefreshToken` are HttpOnly, Secure and `SameSite=Lax`; the refresh cookie is scoped to `/auth`. A non-HttpOnly `Session` cookie tells the web app a session exists and always expires together with the refresh token. Deletion uses the same path and domain as creation, so browsers actually drop the cookies.
- **Active sessions:** login responses list the user's active sessions with client type, device name, browser, OS, device kind (`Desktop`, `Mobile`, `Tablet`), start time and which one is current. Mobile sessions take the OS from the platform the app reported.
- **Logout model:** logout revokes refresh tokens. Access tokens of revoked sessions stay valid until they expire (minutes), the usual JWT trade-off. When the mobile app gets `401` on logout it just drops its tokens locally.

### Rotation safety

- Rotation is a single `SaveChanges` guarded by PostgreSQL `xmin` optimistic concurrency, so two parallel requests cannot both rotate the same token. The loser gets `409 Auth.TokenAlreadyRotated` and the web cookies set by the winner stay untouched.
- A rotated token presented again within `ReuseGracePeriodInSeconds` (for example two browser tabs refreshing at once) also gets `409`. After the grace period it counts as theft: every session of the user is revoked and the response is `401 Auth.SecurityBreach`.

### Registration

Public sign-up always creates a `Client` (coaches are not self-registered) and signs the user in, like login, so the response has the same shape as the login response of that client. User, role and first session are written in one transaction. The email is trimmed and compared case-insensitively; a duplicate, including two sign-ups racing for the same address, returns `Auth.EmailAlreadyInUse`. The email starts unconfirmed.

### Password reset

1. `POST /auth/forgot-password` always answers `204`, so it never reveals whether an account exists. For an existing account it emails a link to `Web:ClientUrl/reset-password?token=...&userId=...`. Mobile users reset on the same web page.
2. `POST /auth/reset-password` takes the user id and token from the link and the new password. The token is single-use and expires after `DataProtectionTokenProviderOptions.TokenLifespan` (1 hour). A wrong, used or expired token and an unknown user id all return the same `Auth.InvalidPasswordResetToken`.
3. On success the lockout is cleared, every session of the user is revoked, auth cookies are removed and a "password changed" email is sent.

Emails are sent through Resend by `AuthEmailSender`. A failed send is logged and never returned to the client, so a provider outage cannot reveal which accounts exist.

### Roles

`Admin`, `Coach` and `Client` are defined once in `UserRoles` and used as policy names.

### Token cleanup

`CleanExpiredTokensJob` is a background service that runs on startup and then every `CleanupIntervalInDays`. It deletes all refresh tokens of sessions that ended (logged out, revoked or expired) more than `RetentionThresholdInDays` ago. A session that is still alive keeps every token, however old, because rotated tokens are needed for reuse detection and the oldest one marks when the session started.

## Configuration

Every configuration section maps to an options class that is validated **when the application starts**. A missing or invalid value stops startup with a message naming the key, instead of failing on the first request.

| Section | Options class | Validated rules |
|---|---|---|
| `JwtConfig` | `JwtOptions` | signing key of at least 32 characters, issuer, audience, access token lifetime |
| `RefreshConfig` | `RefreshTokenOptions` | web and mobile lifetimes (mobile not shorter than web), cleanup settings, reuse grace period of 5 to 60 seconds |
| `CookieConfig` | `AuthCookieOptions` | optional cookie domain, host name only |
| `Resend` | `ResendOptions` | API token, sender address |
| `Web` | `WebClientOptions` | absolute URL of the web app (links in emails) |
| `Seed:Admin` | `AdminSeedOptions` | email, password, first and last name |
| `Seed:Coach`, `Seed:Client` | `CoachSeedOptions`, `ClientSeedOptions` | same rules, Development only |

`appsettings.json` contains empty placeholders only. Local values go into `appsettings.Development.json` (not committed); other environments use environment variables, for example `JwtConfig__Token`.

## Persistence

- `AppDbContext` extends `IdentityDbContext<User>`, with Identity tables renamed (`Users`, `Roles`, `UserRoles`, ...). Entity configurations live in `Infrastructure/Persistence/Configurations/`.
- `AuditInterceptor` fills `CreatedAt` and `UpdatedAt` on `IAuditable` entities. Bulk `ExecuteUpdateAsync` calls bypass it and set `UpdatedAt` themselves.
- `ISoftDeletable` entities get a global `!IsDeleted` query filter.
- Enums are stored and serialized as strings.
- On startup the app applies pending migrations and runs `DatabaseSeeder`, which creates the roles and the admin user in every environment, plus a coach and a client user in Development. User creation and role assignment run in one transaction.

## Logging and API Responses

- **Errors:** every error response is RFC 7807 `ProblemDetails` with an `errorCode` extension and `type = urn:mixxfit-api:error:<code>`. Framework errors get `General.*` codes (`General.NotFound`, `General.TooManyRequests`, ...), domain errors use their catalog codes.
- **Validation errors:** `ValidationFilter` runs the FluentValidation validator for every endpoint argument before the handler and returns `400` with field-level messages.
- **Logging:** Serilog request logging enriched with the user id, `LoggingDecorator` for handlers, and `ProblemDetailsFilter` logs each problem response with its error code.
- **Rate limiting:** a global per-IP token bucket, plus `AuthRateLimiter` on the auth endpoints that sign in, rotate or revoke (5 requests per minute per IP, one shared budget; `GET /auth/me` is exempt) and `ForgotPasswordLimiter` on forgot-password (1 per minute per IP). Both return `429` as `ProblemDetails` with `General.TooManyRequests`.

## Validation

Validation runs in two layers:
1. **FluentValidation** on the request, before the handler runs. Rules that call methods on a value (for example `Trim()`) use `Cascade(CascadeMode.Stop)`, because a `required` JSON property can still arrive as `null`. Shared limits come from the `<Area>Constants` classes, so validators, entities, Identity options and EF configuration use the same numbers.
2. **Domain validation** inside entities (for example `User` names and email, `RefreshToken` invariants). The domain protects its own rules no matter who calls it: a handler, the seeder or a background job.

## Getting Started

Requirements: .NET 11 SDK, PostgreSQL, and Docker for the integration tests.

1. Fill in `MixxFit.Api/appsettings.Development.json`: `ConnectionStrings:DefaultConnection`, `JwtConfig`, `RefreshConfig`, `CookieConfig`, `Seed`, `Resend` and `Web`.
2. Run from the repository root:

```
dotnet tool restore
dotnet run --project MixxFit.Api
```

Migrations are applied on startup. In Development, the OpenAPI document and Scalar UI are available.

Creating a migration and checking that none is missing:

```
dotnet ef migrations add <Name> --project MixxFit.Api --output-dir Infrastructure/Persistence/Migrations
dotnet ef migrations has-pending-model-changes --project MixxFit.Api
```

## Testing

```
dotnet test --solution MixxFit.slnx                 # everything
dotnet test --project MixxFit.UnitTests
dotnet test --project MixxFit.IntegrationTests       # needs Docker
dotnet test --project MixxFit.UnitTests --coverlet
dotnet test --project MixxFit.UnitTests --filter-class "MixxFit.UnitTests.Domain.Entities.Users.UserTests"
```

Both test trees mirror the API, tests are named `Method_Condition_ShouldResult`, and edge cases are covered deliberately: empty and whitespace input, values exactly at and one over a limit, and time boundaries one tick before, exactly at and after.

### Unit tests

The domain (`User`, `RefreshToken`), the result pattern (`Result<T>`, `Error`, `ResultHttpExtensions`, error catalog conventions) and services that can be tested **without mocks**, using real lightweight objects such as `DefaultHttpContext`, `ClaimsPrincipal` and `Options.Create` (`UserProvider`, `CookieProvider`, `SessionDeviceResolver`). Anything that would need mocks or a database belongs in the integration tests. Time-dependent tests use fixed UTC dates.

### Integration tests

Every auth endpoint is tested through the real HTTP pipeline against a real PostgreSQL database: success paths, cookies and their attributes, stored token hashes, JWT claims, lockout, validation and malformed bodies, isolation between users, token expiry boundaries, the reuse grace period, reuse detection and parallel rotation.

- **`IntegrationTestFactory`** (`WebApplicationFactory<Program>`) starts a `postgres:17` Testcontainer, provides every required setting, and gives every request its own remote IP so the per-IP rate limiters do not interfere between tests. Each test class gets its own factory through `IClassFixture`, so classes run in parallel on separate databases.
- **Clean state:** each test calls `ResetDatabaseAsync()`, which empties all tables with Respawn and seeds the roles and the admin again.
- **Controlled time:** `factory.Time` is a `FakeTimeProvider` that replaces `TimeProvider` across the app (handlers, `TokenService`, `AuditInterceptor`, JWT validation). It stands still and moves only through `Advance` or `SetUtcNow`, so tests like "the access token is rejected exactly at expiry" are deterministic. Identity lockout and password reset tokens use the system clock, so their expiry is not testable this way.
- **Emails:** `factory.Emails` replaces the Resend sender and records every email, so a test can read the reset token from the "inbox" and run the whole forgot, reset and login flow; it can also simulate a provider outage.
- **Helpers:** `CreateWebClientAsync` and `CreateMobileClientAsync` log in through the real endpoints and return a ready client; `AuthTestUtilities` reads users and tokens from the database and checks cookie deletion and access token claims.

## Continuous Integration

`.github/workflows/CI.yaml` runs on every push and pull request to `main`:

1. restore the `dotnet-ef` tool and NuGet packages
2. build the solution in Release
3. `dotnet ef migrations has-pending-model-changes`, which fails the build when the model changed without a migration
4. run all unit and integration tests (the runner provides Docker for Testcontainers)

A newer push to the same branch or pull request cancels the run still in progress, and the job times out after 15 minutes.
