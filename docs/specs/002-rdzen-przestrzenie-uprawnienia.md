# 002 — Rdzeń: konta, przestrzenie, role i uprawnienia

**Cel:** fundament, na którym stoi cały system — kto jest kim, w której przestrzeni i co może zrobić.
Wymaga: spec 000 i 001 (lokalizacja). Wszystkie komunikaty jako kody z `WorkspacesErrors` / `IdentityErrors` z tłumaczeniami `pl` i `en`.

## Pojęcia

| Pojęcie | Opis |
|---|---|
| **Użytkownik** (`User`) | Osoba z kontem (ASP.NET Core Identity). Może należeć do wielu przestrzeni |
| **Operator** | Użytkownik z flagą `IsOperator`. Ma pełny dostęp do wszystkich przestrzeni i Centrum operatora |
| **Przestrzeń** (`Workspace`) | Klient. Wszystkie jego dane są do niej przypisane |
| **Członkostwo** (`WorkspaceMembership`) | Użytkownik × przestrzeń × rola |
| **Rola** (`WorkspaceRole`) | `Owner` (Właściciel), `Editor` (Redaktor), `Viewer` (Podgląd) |
| **Obszar** (`Area`) | `Content`, `Publications`, `Channels`, `Videos`, `Analytics`, `Reports`, `Partners`, `Members`, `Settings`, `Site` |
| **Akcja** (`PermissionAction`) | `View`, `Create`, `Edit`, `Publish`, `Delete` |
| **Uprawnienie** (`RolePermission`) | Rola × obszar × akcja → dozwolone / niedozwolone |

## Model danych (moduł `Workspaces`, schemat `workspaces`)

### `Workspace`
- `Id`, `Name` (3–80), `Slug` (unikalny, a–z, 0–9, `-`), `Industry` (opcjonalne, do 80), `DefaultLanguage` (`pl` / `en`, domyślnie `pl`), `IsDemo`, `IsSuspended`, `CreatedAt`.
- Metody: `Create(...)`, `Rename(...)`, `Suspend()`, `Resume()`.

### `WorkspaceMembership`
- `Id`, `WorkspaceId`, `UserId`, `Role`, `RequiresPublishApproval` (bool), `CreatedAt`.
- Unikalność: (`WorkspaceId`, `UserId`).
- Metody: `Create(...)`, `ChangeRole(...)`.
- Przestrzeń musi mieć zawsze co najmniej jednego `Owner` — usunięcie lub zmiana roli ostatniego właściciela → `DomainException`.

### `RolePermission`
- `Role`, `Area`, `Action`, `IsAllowed`. Klucz złożony (`Role`, `Area`, `Action`).
- Dane startowe (seed w migracji) zgodnie z tabelą niżej. Edycja przez API jest w zakresie tej specyfikacji; UI później.

### `User` (moduł `Identity`, schemat `identity`)
- Encja domenowa w `Most.Core/Entities/Identity/User.cs` (bez zależności od ASP.NET Core Identity):
  `Id`, `Email`, `DisplayName` (2–80), `IsOperator`, `PreferredLanguage` (opcjonalny, `pl` / `en`), `CreatedAt`.
- Dane logowania (hasło, blokada konta) w `UserAccount : IdentityUser<Guid>` w `Most.Infrastructure/Auth/`,
  z tym samym `Id` i kluczem obcym do `identity.users`. `User` i `UserAccount` powstają w jednej transakcji.
- Application korzysta z kont przez abstrakcję `IIdentityService` (`Most.Application/Abstractions/`).

### Interfejs `IWorkspaceOwned`
- `Guid WorkspaceId { get; }`. Każda encja implementująca go automatycznie dostaje globalny filtr
  `e => e.WorkspaceId == context.Workspace.Id` w `MostDbContext`.
- `Workspace` i `WorkspaceMembership` **nie** implementują `IWorkspaceOwned` — z natury dotyczą wielu przestrzeni
  (np. `GET me`), więc zapytania o nie filtrują jawnie po użytkowniku lub przestrzeni.

## Domyślne uprawnienia

| Obszar | Owner | Editor | Viewer |
|---|---|---|---|
| Content | View, Create, Edit, Publish, Delete | View, Create, Edit | View |
| Publications | View, Create, Edit, Publish, Delete | View, Create, Edit | View |
| Channels | View, Edit | — | — |
| Videos | View, Create, Edit, Publish, Delete | View, Create, Edit | — |
| Analytics | View | View | View |
| Reports | View, Create, Publish | — | View |
| Partners | View, Create, Edit, Delete | — | — |
| Members | View, Create, Edit, Delete | — | — |
| Settings | View, Edit | — | — |
| Site | View, Create, Edit, Publish | View, Edit | — |

Operator nie jest rolą w tabeli — ma wszystko zawsze.

## Kontekst wykonania

- `IExecutionContext` (w `Most.Application/Abstractions/`) zgodnie z `CLAUDE.md`.
- Implementacja w `Most.Infrastructure/Context/`:
  - `ExecutionContextAccessor` (scoped) przechowuje kontekst dla bieżącego żądania lub zadania.
  - `ExecutionContextMiddleware` po uwierzytelnieniu:
    1. odczytuje identyfikator użytkownika z tokenu, a `IsOperator`, `DisplayName` i `PreferredLanguage` — z bazy (cache w pamięci, 5 min; **nie** z claimów JWT),
    2. jeśli trasa zawiera `workspaceId` — wczytuje członkostwo i uprawnienia roli (cache w pamięci, 5 min, czyszczony przy zmianie członkostwa lub uprawnień),
    3. brak członkostwa i brak `IsOperator` → 403 `workspace_access_denied`,
    4. przestrzeń zawieszona → 403 `workspace_suspended` (operator ma dostęp).
  - Dla operatora w przestrzeni: `Workspace.Role = Owner`, `Can(...)` zawsze `true`.
  - Poza trasą przestrzeni `Workspace` = `WorkspaceScope.None`; odwołanie do `context.Workspace.Id` wtedy → `InvalidOperationException` (błąd programisty).
- Filtr Hangfire ustawiający `ActorKind.System` i przestrzeń z parametru zadania — **przeniesiony** do specyfikacji zadań w tle (wymaga paczek Hangfire). Tu tylko `ActorKind.System` w kontekście.

## Język użytkownika

Rozszerzenie łańcucha ze spec 001 — kolejność ustalania języka:
1. `User.PreferredLanguage` zalogowanego użytkownika (z kontekstu wykonania, czyli z bazy),
2. `Accept-Language`,
3. `Workspace.DefaultLanguage`, gdy żądanie dotyczy przestrzeni,
4. `pl`.
`GET me` zwraca `PreferredLanguage`; `PUT api/account/preferences` pozwala go zmienić (panel zapisuje wybór języka na koncie).

## Uprawnienia na kontrolerach

- `[RequiresPermission(Area, PermissionAction)]` — filtr autoryzacji: `context.Can(area, action)`, w przeciwnym razie 403 `permission_denied`.
- `[RequiresOperator]` — tylko `ActorKind.Operator`, w przeciwnym razie 403 `operator_only`.
- Polityka awaryjna: każde żądanie wymaga zalogowania, chyba że akcja ma `[AllowAnonymous]`.
- Akcje dostępne dla każdego zalogowanego (np. `GET me`) mają jawne `[Authorize]`, żeby każda akcja deklarowała dostęp.

## API

### Konto (`api/account`)
| Metoda | Trasa | Dostęp | Opis |
|---|---|---|---|
| POST | `sign-in` | `[AllowAnonymous]` | E-mail + hasło → JWT w treści (ważny 60 min) + refresh token w ciasteczku (14 dni) |
| POST | `refresh` | `[AllowAnonymous]` | Nowy JWT na podstawie refresh tokena z ciasteczka (rotacja) |
| POST | `sign-out` | `[Authorize]` | Unieważnia refresh token i usuwa ciasteczko |
| GET | `me` | `[Authorize]` | Użytkownik, `IsOperator`, `PreferredLanguage`, lista przestrzeni z rolą |
| PUT | `preferences` | `[Authorize]` | Zmiana `PreferredLanguage` |

Rejestracji publicznej **nie ma**. Pierwszy operator tworzony przy starcie aplikacji z user-secrets (`Bootstrap:Operator:*`), tylko gdy w bazie nie ma żadnego operatora.

Bezpieczeństwo logowania:
- Refresh token wyłącznie w ciasteczku `HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/api/account`; w bazie tylko jego skrót. Ponowne użycie unieważnionego tokena unieważnia wszystkie tokeny użytkownika.
- Access token zwracany w treści; panel trzyma go wyłącznie w pamięci. Panel i API działają pod jednym originem (lokalnie proxy Vite).
- Blokada konta Identity: 5 nieudanych prób → 15 minut. Limit żądań (wbudowany rate limiter ASP.NET Core) na `sign-in` i `refresh`.
- Każde nieudane logowanie (zły e-mail, złe hasło, blokada) zwraca ten sam kod `identity.invalid_credentials`.

### Centrum operatora (`api/operator/workspaces`, `[RequiresOperator]`)
| Metoda | Trasa | Opis |
|---|---|---|
| GET | `` | Lista wszystkich przestrzeni (stronicowana, wyszukiwanie po nazwie) |
| POST | `` | Utworzenie przestrzeni + członkostwo `Owner` dla wskazanego użytkownika |
| POST | `{id}/suspend`, `{id}/resume` | Zawieszenie / wznowienie |
| GET / PUT | `api/operator/role-permissions` | Odczyt / zmiana macierzy uprawnień |
| POST | `api/operator/users` | Utworzenie konta użytkownika (e-mail, nazwa, hasło tymczasowe) |

### Przestrzeń (`api/workspaces/{workspaceId}`)
| Metoda | Trasa | Uprawnienie | Opis |
|---|---|---|---|
| GET | `` | `Settings.View` | Dane przestrzeni |
| PUT | `` | `Settings.Edit` | Zmiana nazwy i branży |
| GET | `members` | `Members.View` | Członkowie |
| POST | `members` | `Members.Create` | Dodanie istniejącego użytkownika z rolą |
| PUT | `members/{membershipId}` | `Members.Edit` | Zmiana roli / `RequiresPublishApproval` |
| DELETE | `members/{membershipId}` | `Members.Delete` | Usunięcie członkostwa |

## Pliki (przykładowe nazwy według wzorców)

- `Features/Workspaces/Workspaces/Commands/CreateWorkspace.cs`, `SuspendWorkspace.cs`, `ResumeWorkspace.cs`, `UpdateWorkspace.cs`
- `Features/Workspaces/Workspaces/Queries/GetWorkspace.cs`, `GetWorkspaces.cs`
- `Features/Workspaces/Members/Commands/AddMember.cs`, `ChangeMemberRole.cs`, `RemoveMember.cs`
- `Features/Workspaces/Members/Queries/GetMembers.cs`
- `Features/Workspaces/Permissions/Queries/GetRolePermissions.cs`, `Commands/UpdateRolePermissions.cs`
- `Features/Identity/Account/Commands/SignIn.cs`, `RefreshToken.cs`, `SignOut.cs`; `Queries/GetMe.cs`
- `Features/Operator/Users/Commands/CreateUser.cs`
- `Controllers/Identity/AccountController.cs`, `Controllers/Operator/OperatorWorkspacesController.cs`, `Controllers/Workspaces/WorkspaceController.cs`, `Controllers/Workspaces/MembersController.cs`

## Panel (`web/admin`) — minimum

- Logowanie, wylogowanie, odświeżanie tokena.
- Przełącznik przestrzeni (z `GET me`) w górnym pasku, zgodnie z makietą.
- Operator: lista przestrzeni + formularz nowej przestrzeni.
- Strona „Członkowie” przestrzeni z dodawaniem i zmianą roli.
- Menu ukrywa pozycje, do których brak `View` (dane z `GET me` lub osobnego `GET .../my-permissions`).

## Kryteria akceptacji

- [ ] Operator loguje się, tworzy przestrzeń i przypisuje do niej właściciela.
- [ ] Właściciel widzi tylko swoje przestrzenie w `GET me`.
- [ ] Redaktor dostaje 403 `permission_denied` przy `DELETE members/...`.
- [ ] Użytkownik spoza przestrzeni dostaje 403 `workspace_access_denied` na każdej trasie `api/workspaces/{id}/...`.
- [ ] Operator ma dostęp do każdej przestrzeni, także zawieszonej.
- [ ] Nie da się usunąć ani zdegradować ostatniego właściciela przestrzeni.
- [ ] Zmiana macierzy uprawnień działa bez restartu (cache czyszczony).
- [ ] Test izolacji: encja testowa `IWorkspaceOwned` zapisana w przestrzeni A nie jest widoczna z kontekstu przestrzeni B.
- [ ] Testy architektury: każda akcja kontrolera ma `[RequiresPermission]`, `[RequiresOperator]`, `[Authorize]` albo `[AllowAnonymous]`; `IgnoreQueryFilters()` tylko w `Features/Operator/`.
- [ ] Testy integracyjne dla każdej komendy i zapytania, w tym ścieżki 401/403.
- [ ] Hasła i klucze JWT wyłącznie w user-secrets / zmiennych środowiskowych.

## Poza zakresem (kolejne specyfikacje)

2FA dla operatora, zaproszenia e-mailem, reset hasła, dziennik zdarzeń (audit log), moduły przestrzeni (włączanie/wyłączanie),
UI macierzy uprawnień, reguły dodatkowe ról (limit AI, „tylko własne treści”).

## Odchylenia uzgodnione przy realizacji

Specyfikacja realizowana w czterech PR-ach: 002a (konta i logowanie), 002b (przestrzenie i członkostwa),
002c (uprawnienia), 002d (panel). Względem pierwotnej wersji:

- `User` jest encją w `Most.Core` bez zależności od ASP.NET Core Identity; logowanie obsługuje `UserAccount : IdentityUser<Guid>`
  w `Most.Infrastructure` (ten sam `Id`, klucz obcy, jedna transakcja przy tworzeniu).
- Refresh token w ciasteczku `HttpOnly` zamiast w treści odpowiedzi; access token tylko w pamięci panelu.
- `IsOperator` i `PreferredLanguage` czytane z bazy (z cache) w kontekście wykonania, nie z claimów JWT.
- Filtr Hangfire przeniesiony do specyfikacji zadań w tle.
- Nowy moduł `Operator` (`Features/Operator/`, `Controllers/Operator/`) dla Centrum operatora.
- Akcje dla każdego zalogowanego oznaczone jawnie `[Authorize]`.
- Język przestrzeni (`Workspace.DefaultLanguage`) jest w łańcuchu po `Accept-Language`, więc w panelu zwykle wygrywa język przeglądarki; język przestrzeni jest dla miejsc bez przeglądarki (e-maile, raporty, zadania w tle) i klientów bez tego nagłówka.
