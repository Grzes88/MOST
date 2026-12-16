# Backend MOST — obowiązujące wzorce

Przeczytaj ten plik w całości przed każdą zmianą w `src/` (i w `tests/`, gdy dotyczy tego kodu). Zasady ogólne
repozytorium (struktura, zależności między projektami, testy, gałęzie, zakazy) — `AGENTS.md`.

Kopiuj te wzorce, nie wymyślaj nowych. Gdy wzorca brakuje — zaproponuj go i poczekaj na decyzję.

## 1. Komenda (zmiana stanu)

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
                .NotEmpty().WithErrorCode(ContentErrors.RecipeTitleRequired)
                .Length(3, 80).WithErrorCode(ContentErrors.RecipeTitleLength);

            RuleFor(x => x.Servings)
                .GreaterThan(0).WithErrorCode(ContentErrors.RecipeServingsInvalid);

            RuleFor(x => x.Ingredients)
                .NotEmpty().WithErrorCode(ContentErrors.RecipeIngredientsRequired);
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
- Walidator: każda reguła ma `.WithErrorCode(<Moduł>Errors.X)`. **Nigdy** `.WithMessage("tekst")` (zob. wzorzec 12).
- Komenda zwraca `Guid` nowego obiektu albo nic (`IRequest`).

## 2. Zapytanie o jeden obiekt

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

## 3. Zapytanie o listę (stronicowane)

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
                .GreaterThan(0).WithErrorCode(CommonErrors.PageInvalid);
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100).WithErrorCode(CommonErrors.PageSizeInvalid);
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
                 .ToPagedResultAsync(RecipeListItemDto.AsDto, query.Page, query.PageSize, ct);
    }
}
```

Zasady zapytań:
- Zawsze `AsNoTracking()` i projekcja przez `Dto.AsDto` (`Expression<Func<TEntity, TDto>>`). Nigdy nie zwracamy encji.
- Filtr po przestrzeni **nie** jest pisany w handlerze — działa globalnie w `DbContext`.
- Lista zawsze stronicowana (`PagedResult<T>`), maksymalnie 100 elementów na stronę.
- `ToPagedResultAsync(Dto.AsDto, page, pageSize, ct)` działa tylko na posortowanym zapytaniu (`IOrderedQueryable`):
  najpierw `OrderBy...` na encji, projekcja jest argumentem i obejmuje tylko pobraną stronę.

## 4. DTO

Plik: `.../Models/<Obiekt>Dto.cs`

```csharp
namespace Most.Application.Features.Content.Recipes.Models;

public sealed record RecipeDto(Guid Id, string Title, string Steps, int Servings, DateTimeOffset CreatedAt)
{
    public static Expression<Func<Recipe, RecipeDto>> AsDto =>
        r => new RecipeDto(r.Id, r.Title, r.Steps, r.Servings, r.CreatedAt);
}
```

## 5. Kontroler i uprawnienia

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
- **Delivery API** (publiczne, tylko GET, `docs/api/delivery.md`): trasy `api/delivery/{workspaceSlug}/...`,
  kontrolery w `Controllers/<Moduł>/Delivery/` z `[AllowAnonymous]` na każdej akcji oraz
  `[EnableRateLimiting(RateLimitPolicies.Delivery)]`, `[DisableCors]` i `[DeliveryCache]` na klasie; zapytania
  w `Features/<Moduł>/Delivery/` z osobnymi DTO (bez id użytkowników i wersji). Przestrzeń ze slugu ustawia
  `DeliveryContextMiddleware` (czytelnik anonimowy) — handlery Delivery nie używają `context.Actor`, a filtr
  przestrzeni działa jak wszędzie. `[AllowAnonymous]` poza Delivery tylko przy logowaniu, odświeżaniu sesji i health.

## 6. Kontekst wykonania (`IExecutionContext`)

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

## 7. Encja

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
            throw new DomainException(ContentErrors.RecipeServingsInvalid);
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
            throw new DomainException(ContentErrors.RecipeServingsInvalid);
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

## 8. Konfiguracja EF Core

Plik: `Most.Infrastructure/DAL/Configurations/<Moduł>/<Encja>Configuration.cs`, klasa `internal sealed`, implementuje `IEntityTypeConfiguration<T>`.
Długości tekstów zawsze jawnie (`HasMaxLength`). Nazwy tabel w liczbie mnogiej, w schemacie modułu (`content.recipes`).

## 9. Wyjątki

W `Most.Core/Exceptions/`, wszystkie dziedziczą po `CustomException`:
`DomainException` (400), `NotFoundException<T>` (404), `ForbiddenException` (403), `UnauthorizedException` (401), `ConflictException` (409).
Wyjątek przechowuje **kod komunikatu** i argumenty, nigdy gotowy tekst: `throw new DomainException(ContentErrors.RecipeTitleLength, new { Max = 80 });`.
`ExceptionMiddleware` tłumaczy kod na język użytkownika i zwraca:
`{ "code": "content.recipe_title_length", "reason": "Tytuł może mieć najwyżej 80 znaków.", "errors": { "pole": ["..."] }, "traceId": "...", "statusCode": 400 }`.
Naruszenie unikalności w PostgreSQL (kod `23505`) → 409 `common.duplicate`.

## 10. Pomocnicze rozszerzenia (używaj zamiast ręcznych warunków)

```csharp
// Most.Core/Common/StringExtensions.cs
public static bool IsSet([NotNullWhen(true)] this string? value) => !string.IsNullOrWhiteSpace(value);
public static bool IsNotSet([NotNullWhen(false)] this string? value) => string.IsNullOrWhiteSpace(value);
```

- `if (name.IsSet())` zamiast `if (!string.IsNullOrWhiteSpace(name))`.
- `WhereIf(warunek, predykat)`, `ToPagedResultAsync(page, pageSize, ct)` — `Most.Application/Common/`.

## 11. Zadania w tle (Hangfire)

- Zadanie cykliczne implementuje `IRecurringJob` (`Id`, `Cron`, `Queue`, `ExecuteAsync`) i rejestruje się automatycznie.
- Zadanie jest idempotentne (ponowne uruchomienie daje ten sam wynik).
- Zadanie dotyczące przestrzeni dostaje `workspaceId` w parametrach; filtr ustawia kontekst (`ActorKind.System`).
- Kolejki: `default`, `publishing`, `video`. Nowa kolejka tylko po decyzji w `docs/adr/`.
- **Stan (006b):** Hangfire działa w schemacie `hangfire` tej samej bazy (`Infrastructure/Jobs/JobsExtensions.cs`,
  opcje `BackgroundJobs`), bez dashboardu. Pierwsze zadanie to jednorazowe zadanie opóźnione: `SiteRebuildJob`.
  `IRecurringJob` i filtr kontekstu jeszcze nie istnieją — dochodzą z pierwszym zadaniem, które ich potrzebuje.
- **Wzór zadania wyzwalanego zmianą** (`Integrations/SiteRebuild/`): handler woła abstrakcję z Application
  (`ISiteRebuildTrigger.RequestAsync`) **po** `SaveChangesAsync`; implementacja w Infrastructure planuje zadanie
  Hangfire (`IBackgroundJobClient.Schedule`), łączy powtórzenia blokadą rozproszoną i wpisem w hashu Hangfire,
  a błąd planowania tylko loguje (zmiana w bazie już zapisana). Klasa zadania jest `public sealed` (Hangfire
  tworzy ją z DI), ma `[Queue]` i `[AutomaticRetry]`; bez konfiguracji integracji nic nie robi. W testach
  integracyjnych abstrakcję podmienia atrapa (`RecordingSiteRebuildTrigger`), a prawdziwą ścieżkę sprawdza test
  z własnym schematem Hangfire i atrapą HTTP.

## 12. Lokalizacja (i18n)

Szczegóły: `docs/specs/001-lokalizacja.md`. Języki: `pl` (domyślny), `en`. Nieobsługiwany język → `en`; brak języka → `pl`.

**Backend:**
- Kody komunikatów jako stałe w `Most.Core/Errors/<Moduł>Errors.cs`, format `<moduł>.<opis_snake_case>`:
  ```csharp
  public static class ContentErrors
  {
      public const string RecipeTitleRequired = "content.recipe_title_required";
      public const string RecipeTitleLength = "content.recipe_title_length";
      public const string RecipeServingsInvalid = "content.recipe_servings_invalid";
  }
  ```
- Teksty tylko w `Most.Infrastructure/Localization/Resources/Messages.resx` (polski) i `Messages.<język>.resx`.
  Nowy kod = wpis w **każdym** pliku `.resx` w tym samym commicie (pilnuje test kompletności).
- Placeholdery w tłumaczeniach: `{MaxLength}`, `{Resource}` itd. — nazwy z FluentValidation albo z argumentów wyjątku.
- Tłumaczenie odbywa się wyłącznie w `ExceptionMiddleware` (i później w e-mailach/raportach) przez `IMessageLocalizer`.
- Logi zawsze z kodami, nie z przetłumaczonym tekstem.
