# 000 — Szkielet solucji

**Cel:** pusty, działający szkielet repozytorium zgodny z `CLAUDE.md`, na którym da się budować kolejne specyfikacje.
Bez funkcji biznesowych.

## Zakres

### Solucja .NET
- `Most.sln` z projektami: `Most.Api`, `Most.Core`, `Most.Application`, `Most.Infrastructure`,
  `Most.UnitTests`, `Most.ArchitectureTests`, `Most.IntegrationTests`.
- Referencje zgodnie z diagramem zależności w `CLAUDE.md`.
- `Directory.Build.props`: `net10.0`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest`.
- `Directory.Packages.props` (Central Package Management) z wersjami wszystkich paczek.
- `.editorconfig` (UTF-8, wcięcia 4 spacje w C#, 2 w TS/Vue/JSON/YAML).
- `.gitignore` obejmujący m.in. `bin/`, `obj/`, `.idea/`, `.vs/`, `Properties/ServiceDependencies/`, `node_modules/`, `appsettings.*.local.json`.

### Fundament w kodzie
- `Most.Core`: `Exceptions/` (`CustomException`, `DomainException`, `NotFoundException`, `NotFoundException<T>`,
  `ForbiddenException`, `UnauthorizedException`, `ConflictException`), `Common/StringExtensions.cs` (`IsSet`, `IsNotSet`).
- `Most.Application`: `Extensions.AddApplication()` (MediatR, walidatory z assembly, `ValidationBehavior`),
  `Abstractions/IAppDbContext.cs` (na razie bez `DbSet`), `Common/PagedResult.cs`, `Common/QueryableExtensions.cs` (`WhereIf`, `ToPagedResultAsync`).
- `Most.Infrastructure`: `Extensions.AddInfrastructure()` / `UseInfrastructure()`, `DAL/MostDbContext.cs` (PostgreSQL, implementuje `IAppDbContext`),
  `Exceptions/ExceptionMiddleware.cs` (format błędu z `CLAUDE.md`, obsługa `23505`), Serilog, Swagger z JWT, `TimeProvider.System` w DI,
  opcje przez Options pattern z `ValidateOnStart()`.
- `Most.Api`: `Program.cs`, endpoint `GET /api/health` (`[AllowAnonymous]`) zwracający nazwę aplikacji, wersję i stan bazy.
- Licencja MediatR (Community) wczytywana z konfiguracji (`MediatR:LicenseKey`), klucz w user-secrets.

### Środowisko lokalne
- `docker-compose.yml`: PostgreSQL 17 z wolumenem, port 5432, dane logowania tylko lokalne.
- `appsettings.Development.json` z connection stringiem do lokalnego kontenera.

### Panel
- `web/admin`: Vite + Vue 3 + TypeScript + Vue Router + Pinia, ESLint i Prettier, strict TypeScript.
- Jedna strona „MOST” wyświetlająca wynik `GET /api/health`.

### Testy
- `Most.ArchitectureTests` z regułami z `CLAUDE.md`, które da się już sprawdzić (zależności projektów,
  `internal sealed` handlery, wyjątki dziedziczą po `CustomException`, akcje kontrolerów mają `[RequiresPermission]` lub `[AllowAnonymous]`).
- `Most.IntegrationTests` z fabryką aplikacji (`WebApplicationFactory`) i PostgreSQL z Testcontainers;
  jeden test: `GET /api/health` zwraca 200.
- `Most.UnitTests` z jednym testem `StringExtensions`.

### CI
- `.github/workflows/ci.yml`: restore, build (Release), testy jednostkowe, architektury i integracyjne, raport z testów;
  dla `web/admin`: `npm ci`, lint, build.

## Kryteria akceptacji

- [ ] `docker compose up -d && dotnet run --project src/Most.Api` → `GET /api/health` zwraca 200 i stan bazy „OK”.
- [ ] `dotnet build` bez ostrzeżeń.
- [ ] `dotnet test` — wszystkie testy zielone, w tym integracyjny na Testcontainers.
- [ ] Usunięcie `[AllowAnonymous]` z akcji health powoduje czerwony test architektury.
- [ ] `npm run dev` w `web/admin` pokazuje stronę z odpowiedzią z API.
- [ ] CI przechodzi na pull requeście.
- [ ] W repo nie ma sekretów, `.idea/` ani profili publikacji.

## Poza zakresem

Encje biznesowe, logowanie użytkowników, przestrzenie, uprawnienia (spec 002), lokalizacja (spec 001), Hangfire (osobna spec), Nuxt.
