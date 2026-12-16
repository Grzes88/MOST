---
name: nowy-endpoint-api
description: Dodanie endpointu do API MOST (.NET) — komenda/zapytanie, DTO, kontroler z uprawnieniem, kody błędów w .resx, testy. Skrót wzorców z docs/backend.md; użyj przed napisaniem handlera albo kontrolera.
---

# Nowy endpoint API

Źródło prawdy to `docs/backend.md` (przeczytaj w całości) i `AGENTS.md`; tu tylko kolejność i pułapki.
API ASP.NET Core, EF Core i .NET sprawdzaj w serwerze MCP `microsoft-learn`, zamiast zgadywać.

## Kolejność

1. **Encja** (gdy nowa) — `docs/backend.md`, wzorzec 7: `Most.Core/Entities/<Moduł>/`, `private set`, `Create(...)`,
   `Guid.CreateVersion7()`, czas z zewnątrz, `IWorkspaceOwned` dla danych przestrzeni. Logika i walidacja domenowa
   w encji (`DomainException` z kodem).
2. **Konfiguracja EF** — wzorzec 8: `internal sealed`, `HasMaxLength` jawnie, tabela w liczbie mnogiej w schemacie
   modułu. Migracja: `dotnet ef migrations add <Nazwa> -p src/Most.Infrastructure -s src/Most.Api -o DAL/Migrations`
   (nigdy nie zmieniaj istniejących).
3. **Komenda / zapytanie** — wzorce 1–3: statyczna klasa `<Akcja><Obiekt>` / `Get<Obiekt>`, `sealed record`,
   `Validator` z `.WithErrorCode(...)` (nigdy `WithMessage`), `internal sealed class Handler`, `SaveChangesAsync`
   raz na końcu, zapytania `AsNoTracking()` + `Dto.AsDto`, listy stronicowane (`PagedResult`, ≤ 100).
4. **DTO** — wzorzec 4: `Models/<Obiekt>Dto.cs` z `AsDto`. Delivery: osobne DTO w `Features/<Moduł>/Delivery/`.
5. **Kontroler** — wzorzec 5: cienki, każda akcja `[RequiresPermission(Area.X, PermissionAction.Y)]` albo
   `[AllowAnonymous]` (tylko Delivery, logowanie, health). Trasa `api/workspaces/{workspaceId:guid}/…`; operator:
   `api/operator/…` z `[RequiresOperator]`. Uprawnienia sprawdza **tylko** kontroler; domyślna macierz:
   `DefaultRolePermissions`.
6. **Kody błędów** — wzorzec 12: stała w `Most.Core/Errors/<Moduł>Errors.cs` (`<moduł>.<opis_snake_case>`), tekst
   w **każdym** `Most.Infrastructure/Localization/Resources/Messages*.resx` w tym samym commicie, pełnym zdaniem.
7. **Testy** (sekcja „Testy — wymagane przy każdej zmianie”): jednostkowe encji (`Most.UnitTests/Domain/<Moduł>/`),
   integracyjne każdej komendy i zapytania (`Most.IntegrationTests/Features/<Moduł>/`), w tym **izolacja
   przestrzeni A/B** i odmowa bez uprawnienia. Testów architektury nie osłabiamy.
8. **Dokumentacja** — `docs/api/<plik>.md` (trasy, przykładowe JSON, kody błędów); dla Delivery `docs/api/delivery.md`
   (tylko dodawanie pól, tabela wersji).
9. `dotnet build` i `dotnet test` — zielone przed commitem. Potem skill `przed-pr`.
