# MOST

**M**arketing, **O**bsługa, **S**tatystyki, **T**reści — system, w którym jedna osoba prowadzi
obecność w internecie wielu małych firm z jednego miejsca.

- Cel, zasady i zakres: [`docs/vision.md`](docs/vision.md)
- Instrukcja pracy (także dla agentów AI): [`AGENTS.md`](AGENTS.md)
- Praca z narzędziami AI (co gdzie działa): [`docs/agents.md`](docs/agents.md)
- Specyfikacje zadań: [`docs/specs/`](docs/specs/)

## Gałęzie

| Gałąź | Rola |
|---|---|
| `develop` | Gałąź domyślna, bieżąca praca |
| `release/vX.Y.Z` | Przygotowanie wydania |
| `master` | Produkcja |

PR-y do `develop` i `release/**` scalamy przez **Squash and merge**, PR `release/vX.Y.Z` → `master` przez
**Create a merge commit** ([`AGENTS.md`](AGENTS.md), [`docs/deploy.md`](docs/deploy.md), krok 9).

## Uruchomienie lokalne

Wymagane: .NET 10 SDK, Node.js 24, Docker.

Raz w każdym klonie włącz hooki gita (`.githooks/`):

```bash
npm run agents:setup
```

Sprawdzają autora i wiadomość commita oraz blokują push na `develop`/`master` i wymuszony push. Obowiązują też przy
ręcznej pracy; te same reguły commitów sprawdza w PR job „Agent rules”.

1. Baza i API:

   ```bash
   docker compose up -d                 # PostgreSQL i Azurite (zdjęcia: kontener media)
   dotnet run --project src/Most.Api    # http://localhost:5080
   ```

   Pierwszy operator i inne ustawienia lokalne: `dotnet user-secrets` projektu `src/Most.Api`
   (sekcja `Bootstrap:Operator`), nigdy w plikach repozytorium.

2. Panel (`web/admin`, Nuxt 4 + Nuxt UI):

   ```bash
   cd web/admin
   npm install
   npm run dev                          # http://localhost:3000
   ```

   Panel woła API ścieżkami względnymi `/api/...`, a serwer deweloperski przekazuje je do
   `http://localhost:5080` (proxy, ten sam origin — ciasteczko odświeżania działa bez CORS). Inny adres API:
   zmienna `MOST_DEV_API_URL` (zob. `web/admin/.env.example`).

   Sprawdzenia przed PR: `npm run lint`, `npm run check:locales`, `npm run test`, `npm run typecheck`,
   `npm run generate` (szczegóły: [`docs/frontend.md`](docs/frontend.md)).
