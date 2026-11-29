# CLAUDE.md — instrukcja pracy w repozytorium MOST

Przeczytaj ten plik w całości przed każdym zadaniem. Cel i zasady systemu są w `docs/vision.md`,
zadania w `docs/specs/`. Jeśli coś w zadaniu jest sprzeczne z tym plikiem — zatrzymaj się i zapytaj.

## Stack

| Warstwa | Technologia |
|---|---|
| Backend | .NET 10, ASP.NET Core (kontrolery), MediatR, FluentValidation |
| Baza | PostgreSQL, EF Core (Npgsql) |
| Zadania w tle | Hangfire (Hangfire.PostgreSql, ta sama baza) |
| Logowanie | Serilog |
| Uwierzytelnianie | ASP.NET Core Identity + JWT Bearer |
| Panel | Vue 3 (Composition API, `<script setup>`), TypeScript, Vite |
| Fronty klientów | Nuxt (później) |
| Testy | xUnit, Shouldly, NetArchTest, Testcontainers (PostgreSQL) |

## Struktura repozytorium

```
/
├── CLAUDE.md                ← ten plik (AGENTS.md to plik odsyłający do CLAUDE.md)
├── docs/
│   ├── vision.md            ← po co, dla kogo, zasady, zakres
│   ├── specs/               ← specyfikacje zadań (NNN-nazwa.md)
│   └── adr/                 ← zapisane decyzje architektoniczne
├── src/
│   ├── Most.Api/            ← Program.cs, Controllers/<Moduł>/
│   ├── Most.Core/           ← Entities/<Moduł>/, Enums/, Exceptions/, Security/, Common/
│   ├── Most.Application/    ← Features/<Moduł>/<Obiekt>/{Commands,Queries,Models}/, Behaviors/, Abstractions/, Common/
│   └── Most.Infrastructure/ ← DAL/ (DbContext, Configurations/<Moduł>/, Migrations/), Auth/, Context/, Jobs/, Integrations/, Exceptions/
├── tests/
│   ├── Most.UnitTests/
│   ├── Most.ArchitectureTests/
│   └── Most.IntegrationTests/
├── web/
│   └── admin/               ← panel Vue
├── docker-compose.yml
├── Directory.Build.props
└── Directory.Packages.props
```

### Zależności między projektami (pilnowane testami architektury)

```
Most.Api ──► Most.Application ──► Most.Core
   └──────► Most.Infrastructure ──┘
```

- `Most.Core` nie zależy od niczego (w tym od EF Core i ASP.NET).
- `Most.Application` zależy tylko od `Most.Core` oraz paczek EF Core (abstrakcje `DbSet`), MediatR, FluentValidation. **Nie** zależy od `Most.Infrastructure` ani ASP.NET.
- `Most.Infrastructure` implementuje abstrakcje z `Most.Application`.
- `Most.Api` jest cienkie: kontrolery, uprawnienia, rejestracja.

### Moduły

Nazwy modułów (foldery w `Entities/`, `Features/`, `Configurations/`, `Controllers/`):
`Workspaces`, `Identity`, `Content`, `Distribution`, `Analytics`, `Videos`, `Reports`, `Partners`, `Integrations`, `Platform`.
Nowy moduł tylko po dopisaniu go do tej listy.

## Wzorce — kopiuj je, nie wymyślaj nowych

### 1. Komenda (zmiana stanu)

Plik: `Most.Application/Features/<Moduł>/<Obiekt>/Commands/<Akcja><Obiekt>.cs`

```csharp
namespace Most.Application.Features.Content.Recipes.Commands;

public static class CreateRecipe
{
    public sealed record Command(
        string Title,
        string Steps,
        int Servings,
        IReadOnlyList<IngredientLine> Ingredients) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Title)
                .NotEmpty().WithMessage("Tytuł jest wymagany.")
                .Length(3, 80).WithMessage("Tytuł musi mieć od 3 do 80 znaków.");

            RuleFor(x => x.Servings)
                .GreaterThan(0).WithMessage("Liczba porcji musi być większa niż 0.");

            RuleFor(x => x.Ingredients)
                .NotEmpty().WithMessage("Przepis musi zawierać co najmniej jeden składnik.");
        }
    }

    internal sealed class Handler(IAppDbContext db, IExecutionContext context, TimeProvider time)
        : IRequestHandler<Command, Guid>
    {
        public async Task<Guid> Handle(Command command, CancellationToken ct)
        {
            var recipe = Recipe.Create(
                context.Workspace.Id,
                context.Actor.Id,
                command.Title,
                command.Steps,
                command.Servings,
                time.GetUtcNow());

            db.Recipes.Add(recipe);
            await db.SaveChangesAsync(ct);

            return recipe.Id;
        }
    }
}
```

Zasady komend:
- Statyczna klasa `<Akcja><Obiekt>` z zagnieżdżonymi: `Command`, `Validator` (jeśli są dane wejściowe), `Handler`.
- `Command` zawsze `public sealed record`. `Handler` zawsze `internal sealed class`.
- `SaveChangesAsync` **raz**, na końcu handlera.
- Logika biznesowa w encji (`Recipe.Create`, `recipe.ChangeServings(...)`), handler tylko ją wywołuje.
- Komenda zwraca `Guid` nowego obiektu albo nic (`IRequest`).

### 2. Zapytanie o jeden obiekt

Plik: `.../Queries/Get<Obiekt>.cs`

```csharp
namespace Most.Application.Features.Content.Recipes.Queries;

public static class GetRecipe
{
    public sealed record Query(Guid Id) : IRequest<RecipeDto>;

    internal sealed class Handler(IAppDbContext db) : IRequestHandler<Query, RecipeDto>
    {
        public async Task<RecipeDto> Handle(Query query, CancellationToken ct)
            => await db.Recipes
                   .AsNoTracking()
                   .Where(r => r.Id == query.Id)
                   .Select(RecipeDto.AsDto)
                   .FirstOrDefaultAsync(ct)
               ?? throw new NotFoundException<Recipe>(query.Id);
    }
}
```

### 3. Zapytanie o listę (stronicowane)

Plik: `.../Queries/Get<Obiekty>.cs`

```csharp
namespace Most.Application.Features.Content.Recipes.Queries;

public static class GetRecipes
{
    public sealed record Query(string? Search, int Page = 1, int PageSize = 20)
        : IRequest<PagedResult<RecipeListItemDto>>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Page)
                .GreaterThan(0).WithMessage("Numer strony musi być większy niż 0.");
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100).WithMessage("Rozmiar strony musi mieścić się w zakresie 1–100.");
        }
    }

    internal sealed class Handler(IAppDbContext db)
        : IRequestHandler<Query, PagedResult<RecipeListItemDto>>
    {
        public Task<PagedResult<RecipeListItemDto>> Handle(Query query, CancellationToken ct)
            => db.Recipes
                 .AsNoTracking()
                 .WhereIf(query.Search.IsSet(), r => r.Title.Contains(query.Search!))
                 .OrderByDescending(r => r.CreatedAt)
                 .Select(RecipeListItemDto.AsDto)
                 .ToPagedResultAsync(query.Page, query.PageSize, ct);
    }
}
```

Zasady zapytań:
- Zawsze `AsNoTracking()` i projekcja przez `Dto.AsDto` (`Expression<Func<TEntity, TDto>>`). Nigdy nie zwracamy encji.
- Filtr po przestrzeni **nie** jest pisany w handlerze — działa globalnie w `DbContext`.
- Lista zawsze stronicowana (`PagedResult<T>`), maksymalnie 100 elementów na stronę.

### 4. DTO

Plik: `.../Models/<Obiekt>Dto.cs`

```csharp
namespace Most.Application.Features.Content.Recipes.Models;

public sealed record RecipeDto(Guid Id, string Title, string Steps, int Servings, DateTimeOffset CreatedAt)
{
    public static Expression<Func<Recipe, RecipeDto>> AsDto =>
        r => new RecipeDto(r.Id, r.Title, r.Steps, r.Servings, r.CreatedAt);
}
```

### 5. Kontroler i uprawnienia

Plik: `Most.Api/Controllers/<Moduł>/<Obiekty>Controller.cs`

```csharp
namespace Most.Api.Controllers.Content;

[ApiController]
[Route("api/workspaces/{workspaceId:guid}/recipes")]
public sealed class RecipesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<PagedResult<RecipeListItemDto>> GetRecipes([FromQuery] GetRecipes.Query query, CancellationToken ct)
        => sender.Send(query, ct);

    [HttpGet("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.View)]
    public Task<RecipeDto> GetRecipe(Guid id, CancellationToken ct)
        => sender.Send(new GetRecipe.Query(id), ct);

    [HttpPost]
    [RequiresPermission(Area.Content, PermissionAction.Create)]
    public async Task<ActionResult<Guid>> CreateRecipe(CreateRecipe.Command command, CancellationToken ct)
    {
        var id = await sender.Send(command, ct);
        return CreatedAtAction(nameof(GetRecipe), new { workspaceId = RouteData.Values["workspaceId"], id }, id);
    }

    [HttpDelete("{id:guid}")]
    [RequiresPermission(Area.Content, PermissionAction.Delete)]
    public async Task<IActionResult> DeleteRecipe(Guid id, CancellationToken ct)
    {
        await sender.Send(new DeleteRecipe.Command(id), ct);
        return NoContent();
    }
}
```

Zasady kontrolerów:
- Kontroler jest cienki: przyjmuje dane, wysyła `Command`/`Query`, zwraca wynik. Zero logiki.
- **Każda** akcja ma `[RequiresPermission(Area, PermissionAction)]` albo jawne `[AllowAnonymous]`. Pilnuje tego test architektury.
- Trasy przestrzeni: `api/workspaces/{workspaceId:guid}/...`. Trasy Centrum operatora: `api/operator/...` z `[RequiresOperator]`.
- `PermissionAction`: `View`, `Create`, `Edit`, `Publish`, `Delete`.
- Uprawnienia sprawdza **tylko** kontroler. Handlery ufają kontekstowi wykonania.

### 6. Kontekst wykonania (`IExecutionContext`)

Zamiast `ICurrentUser`. Ustalany **raz** na początku żądania (middleware) albo zadania Hangfire (filtr).

```csharp
public interface IExecutionContext
{
    Actor Actor { get; }
    WorkspaceScope Workspace { get; }
    bool Can(Area area, PermissionAction action);
}

public sealed record Actor(Guid Id, ActorKind Kind, string DisplayName);   // ActorKind: User, Operator, System
public sealed record WorkspaceScope(Guid Id, string Name, WorkspaceRole Role);
```

- W handlerach używaj `context.Actor.Id` i `context.Workspace.Id`. **Nie** sprawdzaj `null` — brak użytkownika lub dostępu kończy żądanie przed handlerem.
- Nie czytaj `HttpContext` ani claimów poza `Most.Infrastructure/Context/`.

### 7. Encja

Plik: `Most.Core/Entities/<Moduł>/<Encja>.cs`

```csharp
namespace Most.Core.Entities.Content;

public sealed class Recipe : IWorkspaceOwned
{
    public Guid Id { get; private set; }
    public Guid WorkspaceId { get; private set; }
    public Guid AuthorId { get; private set; }
    public string Title { get; private set; } = null!;
    public string Steps { get; private set; } = null!;
    public int Servings { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    private Recipe() { } // EF Core

    public static Recipe Create(Guid workspaceId, Guid authorId, string title, string steps, int servings, DateTimeOffset now)
    {
        if (servings <= 0)
        {
            throw new DomainException("Liczba porcji musi być większa niż 0.");
        }

        return new Recipe
        {
            Id = Guid.CreateVersion7(),
            WorkspaceId = workspaceId,
            AuthorId = authorId,
            Title = title.Trim(),
            Steps = steps,
            Servings = servings,
            CreatedAt = now
        };
    }

    public void ChangeServings(int servings)
    {
        if (servings <= 0)
        {
            throw new DomainException("Liczba porcji musi być większa niż 0.");
        }

        Servings = servings;
    }
}
```

Zasady encji:
- Wszystkie właściwości `private set`. Zmiana stanu tylko przez metody encji.
- Tworzenie tylko przez statyczne `Create(...)`. Prywatny konstruktor bez parametrów dla EF Core.
- Identyfikatory: `Guid.CreateVersion7()`.
- Czas: przekazywany z zewnątrz (`TimeProvider` w handlerze). Nigdy `DateTime.Now`/`UtcNow` w encji. Typ: `DateTimeOffset`.
- Encja należąca do przestrzeni implementuje `IWorkspaceOwned` — wtedy automatycznie dostaje globalny filtr.

### 8. Konfiguracja EF Core

Plik: `Most.Infrastructure/DAL/Configurations/<Moduł>/<Encja>Configuration.cs`, klasa `internal sealed`, implementuje `IEntityTypeConfiguration<T>`.
Długości tekstów zawsze jawnie (`HasMaxLength`). Nazwy tabel w liczbie mnogiej, w schemacie modułu (`content.recipes`).

### 9. Wyjątki

W `Most.Core/Exceptions/`, wszystkie dziedziczą po `CustomException`:
`DomainException` (400), `NotFoundException<T>` (404), `ForbiddenException` (403), `UnauthorizedException` (401), `ConflictException` (409).
`ExceptionMiddleware` zamienia je na odpowiedź:
`{ "code": "...", "reason": "...", "errors": { "pole": ["..."] }, "traceId": "...", "statusCode": 400 }`.
Naruszenie unikalności w PostgreSQL (kod `23505`) → 409 `duplicate`.

### 10. Pomocnicze rozszerzenia (używaj zamiast ręcznych warunków)

```csharp
// Most.Core/Common/StringExtensions.cs
public static bool IsSet([NotNullWhen(true)] this string? value) => !string.IsNullOrWhiteSpace(value);
public static bool IsNotSet([NotNullWhen(false)] this string? value) => string.IsNullOrWhiteSpace(value);
```

- `if (name.IsSet())` zamiast `if (!string.IsNullOrWhiteSpace(name))`.
- `WhereIf(warunek, predykat)`, `ToPagedResultAsync(page, pageSize, ct)` — `Most.Application/Common/`.

### 11. Zadania w tle (Hangfire)

- Zadanie cykliczne implementuje `IRecurringJob` (`Id`, `Cron`, `Queue`, `ExecuteAsync`) i rejestruje się automatycznie.
- Zadanie jest idempotentne (ponowne uruchomienie daje ten sam wynik).
- Zadanie dotyczące przestrzeni dostaje `workspaceId` w parametrach; filtr ustawia kontekst (`ActorKind.System`).
- Kolejki: `default`, `publishing`, `video`. Nowa kolejka tylko po decyzji w `docs/adr/`.

## Konwencje

- **Język:** kod, nazwy i komentarze po angielsku. Komunikaty dla użytkownika (walidacja, wyjątki domenowe) po polsku, pełnym zdaniem, z wielkiej litery, z kropką.
- **Nazwy plików i klas:** `<Akcja><Obiekt>` dla komend (`CreateRecipe`, `PublishPost`), `Get<Obiekt>` / `Get<Obiekty>` dla zapytań, `<Obiekt>Dto`, `<Obiekt>ListItemDto`, `<Obiekty>Controller`, `<Encja>Configuration`.
- **Jedna klasa publiczna na plik.** Nazwa pliku = nazwa klasy.
- Bez repozytoriów per encja — handler używa `IAppDbContext` bezpośrednio.
- Bez AutoMappera — projekcje ręczne przez `AsDto`.
- `sealed` wszędzie, gdzie klasa nie jest bazowa.
- Async zawsze z `CancellationToken` jako ostatnim parametrem.
- Brak literówek w nazwach folderów i klas — agent powiela wszystko, co zobaczy.

## Komendy

```bash
docker compose up -d                      # PostgreSQL (+ później Umami)
dotnet build                              # build całej solucji
dotnet test                               # wszystkie testy
dotnet test tests/Most.ArchitectureTests  # tylko architektura
dotnet ef migrations add <Nazwa> -p src/Most.Infrastructure -s src/Most.Api -o DAL/Migrations
dotnet run --project src/Most.Api
cd web/admin && npm install && npm run dev
```

## Testy — wymagane przy każdej zmianie

- **Jednostkowe** dla logiki encji (`Most.UnitTests/Domain/<Moduł>/`).
- **Integracyjne** dla każdej komendy i zapytania (`Most.IntegrationTests/Features/<Moduł>/`) na prawdziwym PostgreSQL (Testcontainers).
- **Architektury** — nie wolno ich wyłączać ani osłabiać. Obejmują m.in.:
  - zależności między projektami,
  - handlery `internal sealed`, komendy i zapytania `sealed record`,
  - każda akcja kontrolera ma `[RequiresPermission]` albo `[AllowAnonymous]`,
  - encje `IWorkspaceOwned` mają globalny filtr,
  - `IgnoreQueryFilters()` używane wyłącznie w `Features/Operator/`,
  - wyjątki dziedziczą po `CustomException`.
- Test izolacji: użytkownik przestrzeni A nie widzi danych przestrzeni B — dla każdego nowego zasobu.

## Czego NIE wolno bez pytania

- Dodawać paczek NuGet/npm.
- Zmieniać istniejących migracji (tylko nowe).
- Wyłączać lub osłabiać testów, analizatorów, `TreatWarningsAsErrors`.
- Zmieniać plików w `.github/`, `Directory.Build.props`, `Directory.Packages.props`.
- Wpisywać sekretów do repozytorium (tylko `dotnet user-secrets` i zmienne środowiskowe).
- Używać `IgnoreQueryFilters()` poza `Features/Operator/`.
- Zmieniać rzeczy niezwiązane z zadaniem („przy okazji”).

## Gałęzie, commity i pull requesty

```
feature/<nr>-<opis>  ──PR──►  develop  ──►  release/vX.Y.Z  ──PR──►  master (+ tag vX.Y.Z)
fix/<nr>-<opis>      ──PR──►  develop
hotfix/<opis>        ──PR──►  master (+ scalenie z powrotem do develop)
```

- `develop` — gałąź domyślna, codzienna praca. `release/vX.Y.Z` — tylko poprawki do wydania. `master` — produkcja.
- Każde zadanie na osobnej gałęzi od `develop`: `feature/001-workspaces`, `fix/014-recipe-validation` (numer = numer specyfikacji lub zgłoszenia).
- Commity w stylu Conventional Commits, po angielsku, w trybie rozkazującym:
  `feat: add workspace membership`, `fix: reject empty recipe title`, `docs: ...`, `test: ...`, `refactor: ...`, `chore: ...`, `ci: ...`.
  Opcjonalny zakres modułu: `feat(content): add recipe servings scaling`.
- Jeden commit = jedna logiczna zmiana. Build i testy muszą przechodzić na każdym commicie.
- PR opisuje: co i dlaczego, link do specyfikacji, jak sprawdzić, co zostało otwarte.
- Nigdy nie pushuj bezpośrednio do `develop`, `release/*` ani `master`.

## Sposób pracy

1. Przeczytaj `docs/vision.md` i specyfikację zadania.
2. Przedstaw **plan**: pliki do dodania/zmiany, encje, migracje, testy. Poczekaj na akceptację.
3. Implementuj według wzorców z tego pliku.
4. Uruchom `dotnet build` i `dotnet test`. Napraw wszystko, co czerwone.
5. Podsumuj: co zrobione, co odbiega od specyfikacji i dlaczego, co zostało otwarte.

Jeśli wzorca brakuje — zaproponuj go i poczekaj na decyzję, zanim powielisz go w wielu miejscach.
