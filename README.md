# MixxFit API

MixxFit API is the backend of a fitness platform with three roles: `Admin`, `Coach` and `Client`. It is a C# minimal API targeting **.NET 11**, built as a single project inside a single solution and organized with **Vertical Slice Architecture (VSA)**: every use case lives in its own folder with its endpoint, handler, request, response and validator.

The API serves two clients with one set of business logic:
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
| Testing | xUnit v3 on Microsoft Testing Platform, AwesomeAssertions, NSubstitute, coverlet |

## Solution Layout

```
MixxFit/
├── MixxFit.Api/            # The API
├── MixxFit.UnitTests/      # Unit tests (domain and low-dependency services)
├── MixxFit.slnx
├── global.json             # Opts dotnet test into Microsoft Testing Platform
└── dotnet-tools.json       # Pins dotnet-ef
```

## Folder Structure (MixxFit.Api)

```
MixxFit.Api/
├── Common/
│   ├── Interfaces/            # IEndpoint, IHandler, IUserProvider, ICookieProvider, ITokenService, IUserClock, AuthTokens
│   └── Results/               # Result<T> union, Error, ErrorType
│
├── Domain/                    # No infrastructure dependencies (only ASP.NET Identity's IdentityUser)
│   ├── Entities/
│   │   ├── Users/             # User aggregate, UserError, UserRoles, UserConstants
│   │   ├── Admins/            # Admin profile (1:1 with User)
│   │   ├── Coaches/           # Coach profile (1:1 with User)
│   │   ├── Clients/           # Client profile (1:1 with User)
│   │   └── RefreshTokens/     # RefreshToken, ClientType, MobilePlatform, RefreshTokenConstants
│   ├── IAuditable.cs
│   └── ISoftDeletable.cs
│
├── Features/                  # Vertical slices: Features/<Area>/<UseCase>/ (first slices in progress)
│
├── Infrastructure/
│   ├── Decorators/            # LoggingDecorator for every IHandler
│   ├── Exceptions/            # Security exceptions and IExceptionHandler implementations
│   ├── Filters/               # ValidationFilter, ProblemDetailsFilter
│   ├── Persistence/           # AppDbContext, Configurations, Interceptors, Migrations, DatabaseSeeder
│   ├── ProblemDetails/        # Shape of framework-generated problem responses
│   ├── RateLimiting/          # Global per-IP token bucket
│   ├── Security/              # TokenService, UserProvider, CookieProvider, options classes
│   ├── Utility/               # UserClock (client time zone)
│   ├── EndpointMapper.cs      # Discovers and maps every IEndpoint
│   └── InfrastructureRegistration.cs
│
├── Program.cs
└── appsettings*.json
```

## Vertical Slices

Each slice, for example `Features/Auth/Login/`, contains:
- `*Endpoint.cs`: implements `IEndpoint` and maps the route.
- `*Handler.cs`: implements `IHandler<TRequest, TResponse>` and holds the use case logic. It works with `AppDbContext` directly (no repository layer) and calls domain factories and methods.
- `*Request.cs` / `*Response.cs`: transport models. Domain entities are never returned to clients.
- `*Validator.cs`: FluentValidation rules for the request.

Types shared inside one area go into `Features/<Area>/Common/`.

**No manual registration.** `EndpointMapper` finds every `IEndpoint` by reflection and maps it under a root group that applies `ValidationFilter`, `ProblemDetailsFilter` and `RequireAuthorization()`. Endpoints are authenticated by default, and public ones (login, register, refresh) opt out with `.AllowAnonymous()`. Handlers are registered through a Scrutor scan and wrapped by `LoggingDecorator`, so individual handlers do not log their own start, success or failure. Both registrations are switched on together with the first handler.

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
- Each domain area owns its error catalog next to its entity, for example `Domain/Entities/Users/UserError.cs` with codes like `User.EmailInvalid`.
- A `ToTypedResult()` extension on `Result<T>` (in progress) turns a value into a success response and an `Error` into `ProblemDetails`, so endpoints contain no success or failure branching.
- Exceptions are reserved for broken invariants (for example `ArgumentException` from `RefreshToken` factories), infrastructure failures, and security events such as refresh token reuse, which have dedicated `IExceptionHandler` implementations.

## Domain Model

- Entities have private constructors and setters and expose static factories and behavior methods. Collections are private `List<T>` exposed as `IReadOnlyCollection<T>`.
- **`User`** extends `IdentityUser` and is the aggregate root for role profiles. `User.CreateAdmin`, `CreateCoach` and `CreateClient` validate names and email inside the entity and attach the matching `Admin`, `Coach` or `Client` profile, so the user and the profile are inserted in the same `SaveChanges`.
- **`RefreshToken`** stores only a SHA-256 hash of the token. Each token belongs to a session (`SessionId`) and a client type (`Web` or `Mobile`, with device name and platform for mobile). `Rotate` revokes the current token and returns its successor in the same session; `Revoke` is idempotent so the evidence needed for reuse detection is never overwritten.
- Domain methods that depend on time receive it as a parameter. Services take it from `TimeProvider`, never from `DateTime.UtcNow`.

## Authentication / Authorization

JWT access tokens with persisted, rotating refresh tokens and **multiple concurrent sessions per user** (one refresh token chain per device or browser).

- **Access token:** short-lived JWT with `sub`, `email`, `jti`, `sid` (session id) and `role` claims. The bearer reads the `AccessToken` cookie for web and the `Authorization` header for mobile, so protected endpoints work for both clients without changes.
- **Refresh token:** random 64-byte Base64Url value, stored hashed. Lifetime depends on the client type (mobile sessions last longer than web sessions) and slides on every rotation.
- **Web vs mobile** (auth endpoints in progress): handlers return tokens and never touch cookies. Web endpoints (`/auth/...`) write cookies and read the refresh token only from its cookie. Mobile endpoints (`/auth/mobile/...`) return tokens in the body and read the refresh token only from the body.
- **Cookies:** `AccessToken` and `RefreshToken` are HttpOnly and Secure; the refresh cookie is scoped to `/auth`. A non-HttpOnly `Session` cookie tells the web app a session exists and always expires together with the refresh token.
- **Rotation safety:** rotation is a single `SaveChanges` guarded by PostgreSQL `xmin` optimistic concurrency, so two parallel refresh requests cannot both rotate the same token. Reusing an already rotated token revokes every session of that user.
- **Roles and policies:** `Admin`, `Coach`, `Client`, defined once in `UserRoles` and used as policy names.

## Configuration

Every configuration section maps to an options class that is validated **when the application starts**. A missing or invalid value stops startup with a message naming the key, instead of failing on the first request.

| Section | Options class | Validated rules |
|---|---|---|
| `JwtConfig` | `JwtOptions` | signing key of at least 32 characters, issuer, audience, access token lifetime |
| `RefreshConfig` | `RefreshTokenOptions` | web and mobile lifetimes, mobile lifetime not shorter than web, cleanup settings |
| `CookieConfig` | `AuthCookieOptions` | optional cookie domain, host name only |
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
- **Rate limiting:** a global per-IP token bucket returns `429` as `ProblemDetails`.

## Validation

Validation runs in two layers:
1. **FluentValidation** on the request, before the handler runs.
2. **Domain validation** inside entities (for example `User` names and email, `RefreshToken` invariants). The domain protects its own rules no matter who calls it: a handler, the seeder or a background job.

## Getting Started

Requirements: .NET 11 SDK and PostgreSQL.

1. Fill in `MixxFit.Api/appsettings.Development.json`: `ConnectionStrings:DefaultConnection`, `JwtConfig`, `RefreshConfig`, `CookieConfig` and `Seed`.
2. Run from the repository root:

```
dotnet tool restore
dotnet run --project MixxFit.Api
```

Migrations are applied on startup. In Development, the OpenAPI document and Scalar UI are available.

Creating a migration:

```
dotnet ef migrations add <Name> --project MixxFit.Api --output-dir Infrastructure/Persistence/Migrations
```

## Testing

```
dotnet test --project MixxFit.UnitTests
dotnet test --project MixxFit.UnitTests --coverlet
dotnet test --project MixxFit.UnitTests --filter-class "MixxFit.UnitTests.Domain.Entities.Users.UserTests"
```

- **Unit tests** cover the domain and services with few dependencies and no database or HTTP. The test tree mirrors the API (`Domain/Entities/Users/UserTests.cs`), tests are named `Method_Condition_ShouldResult`, and time-dependent tests use fixed UTC dates.
- **Integration tests** for handlers, endpoints and database behavior (concurrency, bulk updates, seeding) are planned as a separate project.
