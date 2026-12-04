# Mocklab

Lightweight, embeddable API mocking for .NET. Run it standalone or drop it into any ASP.NET Core project with two lines of code.

```csharp
builder.Services.AddMocklab();
app.UseMocklab();
```

## Table of Contents

- [Features](#features)
- [Quick Start](#quick-start)
- [Documentation](#documentation)
- [Tech Stack](#tech-stack)
- [Project Layout](#project-layout)
- [Health Check](#health-check)
- [Publishing (CI/CD)](#publishing-cicd)
- [License](#license)

## Features

- All HTTP methods (GET, POST, PUT, DELETE, PATCH, HEAD, OPTIONS)
- Multi-database: SQLite (standalone), PostgreSQL, SQL Server
- Embedded React admin UI at `/_admin/`
- Import mocks from cURL commands or OpenAPI/Swagger specs
- Configurable route prefix to scope mock endpoints
- Schema isolation when sharing the host database
- **Collections** — Group and organize mocks with color-coded categories, import/export
- **One mock, many responses** — A default response plus conditional responses (headers, query, body, route, cookie; regex supported) and sequential steps, each with its own status, body, headers and delay
- **Sequential Responses** — Stateful mock sequences for retry, rate-limit, and progress testing
- **Dynamic Templates** — Scriban in bodies and header values: `{{ request.body.name }}`, `{{ random_int 1 100 }}`, `{{ helpers.guid() }}` and more (legacy `{{$randomUUID}}` still works)
- **Response Delays** — Simulate latency per response
- **Request Logging** — Monitor all incoming requests with match status and response times

## Quick Start

### Standalone

```bash
git clone https://github.com/user/mocklab.git
cd mocklab
dotnet run --project src/Mocklab.Host
```

Open `http://localhost:5000/_admin/` for the admin UI.

### Integrate into Your Project

```bash
dotnet add reference path/to/Mocklab.Host.csproj
```

```csharp
builder.Services.AddMocklab(options =>
{
    options.RoutePrefix = "mock";        // Serve mocks under /mock/...
    options.SeedSampleData = true;
});
app.UseMocklab();
```

Now `GET /mock/api/users` returns mock responses, and `/_admin/` opens the management UI.

> **RoutePrefix** is important when integrating: without it, the catch-all handler intercepts all non-admin routes in your application. Set a prefix like `"mock"` to keep your own controllers unaffected.

### Docker

```bash
docker build -t mocklab:latest .
docker run -d --name mocklab -p 8080:5000 mocklab:latest
```

## Documentation

| Guide | Description |
|---|---|
| [User Guide](docs/user-guide.md) | Product overview, feature walkthrough, UI tour, and end-user scenarios |
| [Getting Started](docs/getting-started.md) | Local development, debugging, frontend build, migrations |
| [Docker](docs/docker.md) | Building images, running containers, Docker Compose with PostgreSQL |
| [Integration](docs/integration.md) | Adding Mocklab to an existing project, configuration options, examples |
| [API Reference](docs/api-reference.md) | Admin API endpoints, mock response structure, route matching logic |

## Tech Stack

| Layer | Technology |
|---|---|
| Backend | .NET 10, ASP.NET Core, Entity Framework Core 10 |
| Database | SQLite, PostgreSQL, SQL Server |
| Frontend | React 19, PrimeReact 10, Vite 7 |

### Project Layout

| Project | Role |
|---|---|
| `Mocklab.Host` | Main application — controllers, services, middleware, embedded UI |
| `Mocklab.Data` | Shared data layer — DbContext, entity models |
| `Mocklab.Migrations.Sqlite` | SQLite EF Core migrations (native types) |
| `Mocklab.Migrations.PostgreSql` | PostgreSQL EF Core migrations (native types) |

Each database provider has its own migration assembly with correct column types, so migrations generated for SQLite won't break PostgreSQL (and vice versa). See [Getting Started — Multi-Provider Migrations](docs/getting-started.md#multi-provider-migrations) for details.

## Health Check

Mocklab exposes a built-in health endpoint for container orchestrators (Docker, Kubernetes) to use as a liveness/readiness probe.

```bash
curl -i http://localhost:5000/health
# HTTP/1.1 200 OK
# Healthy
```

The Docker image already declares a `HEALTHCHECK` instruction, so `docker inspect --format='{{.State.Health.Status}}' <container>` reports `healthy` once the app is up.

Kubernetes probe example:

```yaml
livenessProbe:
  httpGet:
    path: /health
    port: 5000
  initialDelaySeconds: 10
  periodSeconds: 30
readinessProbe:
  httpGet:
    path: /health
    port: 5000
  initialDelaySeconds: 5
  periodSeconds: 10
```

## Publishing (CI/CD)

Releases are built and published automatically via GitHub Actions (`.github/workflows/build-and-publish.yml`):

- **Trigger:** Push to a `release-v*` branch (e.g. `release-v1.0`) or run the workflow manually.
- **Outputs:** A Docker image is published to GitHub Container Registry (`ghcr.io/<org>/mocklab`) and the **Mocklab.Host** NuGet package is published to NuGet.org.
- **Version:** On `release-vX.Y` branches, the next unused patch version (e.g. `1.0.0`, `1.0.1`) is used. You can override the version when triggering the workflow manually.
- **Required secrets:**
  - `NUGET_USER` — the nuget.org profile name (not e-mail) that owns the Trusted Publishing policy. NuGet publish uses [Trusted Publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) (OIDC, via `NuGet/login`) instead of a long-lived API key; the policy on nuget.org must match this repository and the `build-and-publish.yml` workflow file name.
  - `APP_ID` and `APP_PRIVATE_KEY` — GitHub App credentials used for checkout and pushing the Docker image to GHCR (same pattern as other org repos).

## License

MIT
