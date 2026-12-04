# infra — infrastruktura Azure (Bicep)

Realizuje sekcje 003a i 003b (konfiguracja aplikacji) z [`docs/specs/003-wdrozenie-azure.md`](../docs/specs/003-wdrozenie-azure.md).
Kroki ręczne (jednorazowe) i uruchomienie: [`docs/deploy.md`](../docs/deploy.md).

Infrastrukturę wdraża **wyłącznie** workflow [`.github/workflows/infra.yml`](../.github/workflows/infra.yml)
(ręcznie, `workflow_dispatch`), na poziomie grupy zasobów `rg-most-prod`.

> **Nie uruchamiaj `infra.yml` przed 003c.** Od 003b Container App ma port 8080, sondy `/health/*` i referencje
> do sekretów Key Vault. Obraz zastępczy (`quickstart`, port 80) takich sond nie przejdzie, więc nowa rewizja byłaby
> niezdrowa. Pierwsze uruchomienie po 003b — razem z pierwszym obrazem aplikacji z 003c, po dodaniu sekretów
> (`docs/deploy.md`, krok 7).

## Zasada: wszystko poza obrazem jest w Bicepie

Bicep jest właścicielem całej konfiguracji Container App, joba migracji i Static Web App **poza obrazami**:
port, zmienne środowiskowe, **sekrety** (referencje Key Vault), **sondy**, zasoby, skalowanie, a w przyszłości
**domeny i certyfikaty** (003d). Zmieniamy je w `main.bicep` / `main.prod.bicepparam`, nigdy przez
`az containerapp update --set-env-vars` / `az containerapp secret set` ani w portalu — kolejne uruchomienie
`infra.yml` by je cofnęło. Obrazy ustawia wdrożenie aplikacji (003c), a `infra.yml` przejmuje obrazy bieżące
(niżej).

## Pliki

| Plik | Co |
|---|---|
| `main.bicep` | Punkt wejścia: parametry, nazwy, zmienne i sekrety API, moduły, outputy |
| `main.prod.bicepparam` | Parametry produkcji (bez sekretów i identyfikatorów; wartości zmienne czytane ze zmiennych środowiskowych) |
| `modules/monitoring.bicep` | Log Analytics (retencja 30 dni, dzienny limit) + środowisko Container Apps (Consumption) |
| `modules/identity.bicep` | Managed identity `id-most-api` (user-assigned) |
| `modules/container-app.bicep` | Container App `ca-most-api` (ingress zewnętrzny HTTPS, 0–1 replik, sondy, sekrety z Key Vault) |
| `modules/migrations-job.bicep` | Container Apps Job `caj-most-migrate` (bundle migracji EF Core, wyzwalany ręcznie) |
| `modules/postgres.bicep` | PostgreSQL Flexible Server 17, B1ms, 32 GB, baza `most`, TLS wymuszone, reguła „Allow Azure services” |
| `modules/key-vault.bicep` | Key Vault (RBAC, soft delete, purge protection), role, sekrety bazy |
| `modules/backup-storage.bicep` | Konto Storage na kopie logiczne, kontener `pg-backups`, lifecycle 84 dni |
| `modules/static-web-app.bicep` | Static Web App `swa-most-panel` (Free, `eastus2`) |
| `scripts/prepare-deployment.sh` | Ustala hasło administratora bazy oraz bieżące obrazy API i joba migracji przed what-if/deploy |

## Zasoby i nazwy

| Zasób | Nazwa | Uwagi |
|---|---|---|
| Log Analytics | `log-most-prod` | PerGB2018, 30 dni, limit `logAnalyticsDailyQuotaGb` (domyślnie 0,1 GB/dzień) |
| Środowisko Container Apps | `cae-most-prod` | Tylko Consumption (bez profili), logi → Log Analytics |
| Managed identity | `id-most-api` | Key Vault Secrets User, Storage Blob Data Contributor (kontener `pg-backups`); używana przez API i job migracji |
| Container App | `ca-most-api` | Port 8080, `minReplicas: 0`, `maxReplicas: 1`, 0,25 vCPU / 0,5 GiB, sondy `/health/*`, sekrety z Key Vault |
| Container Apps Job | `caj-most-migrate` | Wyzwalanie ręczne, timeout 600 s, 1 ponowienie, 0,25 vCPU / 0,5 GiB, connection string z Key Vault |
| PostgreSQL Flexible Server | `psql-most-<sufiks>` | Login `mostadmin`, PITR 7 dni, bez HA i geo-redundancji, auto-grow wyłączony |
| Key Vault | `kv-most-<sufiks>` | 21 znaków (limit 24) |
| Konto Storage | `stmost<sufiks>` | 19 znaków (limit 24, tylko małe litery i cyfry), bez kluczy współdzielonych |
| Static Web App | `swa-most-panel` | Region `eastus2` (`westeurope` odrzuca nowe subskrypcje: `RequestDisallowedByAzure`); bez wdrażania kodu (003c) |

`<sufiks>` = `uniqueString(resourceGroup().id)` — 13 znaków, stały dla tej grupy zasobów.

Outputy wdrożenia: `containerAppFqdn`, `migrationsJobName`, `keyVaultName`, `keyVaultUri`, `postgresServerFqdn`,
`staticWebAppDefaultHostname`, `storageAccountName` (workflow wypisuje je w podsumowaniu joba).

Poza Bicepem (ręcznie, raz): grupa zasobów, rejestracja dostawców zasobów, budżet kosztów, aplikacja
w Entra ID z federated credential i rolami, sekrety aplikacji w Key Vault — zob. `docs/deploy.md`.

## Konfiguracja API (Container App)

### Zmienne środowiskowe

| Zmienna | Wartość | Po co |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | `appsettings.Production.json`: logi JSON, bez migracji przy starcie, HSTS i przekierowanie na HTTPS |
| `ForwardedHeaders__Enabled` | `true` | Ingress ustawia `X-Forwarded-For`/`X-Forwarded-Proto`: limity per IP klienta, rozpoznanie HTTPS |
| `Cors__AllowedOrigins__0` | `https://panel.goodpages.eu` | Panel na własnej domenie (parametr `panelOrigins`) |
| `Cors__AllowedOrigins__1` | `https://<staticWebAppDefaultHostname>` | Domyślny host Static Web App — do czasu domeny (003d) |
| `containerEnvironmentVariables` | — | Dodatkowe zmienne jawne (parametr, domyślnie pusty) |

`ASPNETCORE_HTTP_PORTS=8080` ustawia sam obraz (`src/Most.Api/Dockerfile`); `containerTargetPort` musi mu odpowiadać.

### Sekrety (referencje Key Vault)

Wartości nie trafiają do Bicepa, ARM ani GitHuba: Container App trzyma tylko adres sekretu
(`keyVaultUrl`, bez wersji = zawsze najnowsza) i odczytuje go tożsamością `id-most-api`. Nazwy sekretów
Container App mogą mieć tylko małe litery, cyfry i `-`, dlatego są mapowane:

| Sekret Container App | Sekret Key Vault | Zmienna środowiskowa | Kto tworzy |
|---|---|---|---|
| `postgres-connection-string` | `ConnectionStrings--Default` | `Postgres__ConnectionString` | Bicep (`key-vault.bicep`) |
| `jwt-signing-key` | `Jwt--SigningKey` | `Jwt__SigningKey` | ręcznie (`docs/deploy.md`, krok 7) |
| `mediatr-license-key` | `MediatR--LicenseKey` | `MediatR__LicenseKey` | ręcznie |
| `bootstrap-operator-email` | `Bootstrap--Operator--Email` | `Bootstrap__Operator__Email` | ręcznie, tylko gdy `bootstrapOperatorEnabled` |
| `bootstrap-operator-display-name` | `Bootstrap--Operator--DisplayName` | `Bootstrap__Operator__DisplayName` | jw. |
| `bootstrap-operator-password` | `Bootstrap--Operator--Password` | `Bootstrap__Operator__Password` | jw. |

- **Wszystkie sekrety muszą istnieć w Key Vault przed wdrożeniem** — referencja do brakującego sekretu kończy
  się błędem rewizji.
- `bootstrapOperatorEnabled` (w `main.prod.bicepparam` na start `true`): po pierwszym logowaniu operatora i zmianie
  hasła ustaw `false`, uruchom `infra.yml`, a dopiero potem usuń sekrety `Bootstrap--Operator--*` z Key Vault.
- Zmiana wartości sekretu w Key Vault dociera do aplikacji przy nowej rewizji/restarcie repliki (Container Apps
  odświeża referencje okresowo, ale proces .NET czyta zmienne tylko przy starcie).

### Sondy

| Sonda | Ścieżka | Ustawienia |
|---|---|---|
| Startup | `/health/live` | co 3 s, do 20 prób (≈60 s na zimny start) |
| Liveness | `/health/live` | co 30 s, 3 porażki = restart |
| Readiness | `/health/ready` (baza) | co 15 s, 3 porażki = brak ruchu do repliki |

Sondy idą po HTTP bezpośrednio do kontenera (bez `X-Forwarded-Proto`), dlatego aplikacja nie przekierowuje
`/health/*` na HTTPS; pozostałe ścieżki przekierowuje (port 443, `appsettings.Production.json`), a ingress
i tak ma `allowInsecure: false`. Sondy nie liczą się jako ruch — nie przeszkadzają w skalowaniu do zera.

## Job migracji `caj-most-migrate`

Obraz z `src/Most.Api/Dockerfile.migrations`: samodzielny bundle EF Core (`efbundle`) na `runtime-deps`, użytkownik
nie-root. Connection string dostaje z Key Vault (`ConnectionStrings--Default` → `Postgres__ConnectionString`)
i nie wypisuje go w logach. API w produkcji **nie** migruje bazy przy starcie (`Database:MigrateOnStartup: false`).

Uruchomienie ręczne (od 003c robi to workflow wdrożenia przed nową rewizją API):

```powershell
az containerapp job start --name caj-most-migrate --resource-group rg-most-prod
az containerapp job execution list --name caj-most-migrate --resource-group rg-most-prod --output table
```

## Obrazy (GHCR)

Obrazy `ghcr.io/grzes88/most-api` i `ghcr.io/grzes88/most-migrate` (od 003c) są **publiczne**: repozytorium jest
publiczne, a w obrazach nie ma sekretów ani `appsettings.Development.json` (`.dockerignore`). Dlatego Container App
i job **nie mają skonfigurowanego rejestru** (`registries`) ani poświadczeń do niego.

## Jak to działa w workflow

1. **validate** — `az bicep build` + `az bicep lint`, potem `az deployment group what-if`; wynik trafia
   do podsumowania joba.
2. **deploy** — `az deployment group create` z tymi samymi parametrami, outputy w podsumowaniu.

Oba joby używają environmentu `production`, bo federated credential w Entra ID ufa tylko podmiotowi tego
environmentu (job bez environmentu nie dostałby tokenu do what-if; format podmiotu — `docs/deploy.md`, krok 3). Skutek:
GitHub prosi o zatwierdzenie dwa razy — pierwsze uruchamia tylko odczytowy what-if, drugie (po obejrzeniu
wyniku what-if) wdraża. Jeśli to przeszkadza: osobny environment bez recenzentów (np. `production-plan`)
z własnym federated credential i zmiennymi dla joba `validate`.

Oba joby przed wywołaniem `az deployment` wczytują `scripts/prepare-deployment.sh` (w tym samym kroku, więc
hasło nie wychodzi poza krok), który eksportuje zmienne czytane przez `main.prod.bicepparam`
(`readEnvironmentVariable`):

| Zmienna | Skąd |
|---|---|
| `DEPLOYER_PRINCIPAL_ID` | Zmienna GitHuba w environmencie `production` (object id service principal) |
| `POSTGRES_ADMIN_PASSWORD` | Key Vault albo nowo wygenerowane (niżej) |
| `CONTAINER_IMAGE` | Obraz bieżącej rewizji Container App (niżej) |
| `MIGRATIONS_IMAGE` | Obraz joba `caj-most-migrate` (niżej) |

### Hasło administratora bazy

Hasło nie leży w repo ani w sekretach GitHuba i nie zmienia się przy kolejnych wdrożeniach:

- jeśli w grupie zasobów jest Key Vault `kv-most-*` z sekretem `postgres-admin-password` — skrypt go odczytuje;
- jeśli Key Vault nie istnieje albo nie ma sekretu (pierwsze wdrożenie) — skrypt generuje 32 znaki z
  `openssl rand` (litery i cyfry, bez znaków wymagających cytowania w connection stringu);
- każdy inny błąd odczytu (np. brak dostępu) **zatrzymuje** workflow — nowe hasło nadpisałoby to używane przez aplikację;
- wartość jest od razu maskowana (`::add-mask::`) i trafia do Bicepa jako parametr `@secure()`; Bicep ustawia
  ją na serwerze i zapisuje w Key Vault (`postgres-admin-password` i `ConnectionStrings--Default`).

W jobie `validate` przy pierwszym wdrożeniu hasło jest generowane tylko na potrzeby what-if i przepada;
job `deploy` generuje własne i to ono trafia do Key Vault.

### Obrazy API i joba nie są nadpisywane

Obrazy ustawia od 003c wdrożenie aplikacji (`az containerapp update --image …`, `az containerapp job update --image …`).
Żeby ponowne uruchomienie `infra.yml` nie cofnęło ich do obrazów zastępczych, skrypt odczytuje obraz bieżącej
rewizji API i joba (`properties.template.containers[0].image` przez `az resource show`) i przekazuje je jako
`containerImage` i `migrationsImage`. Gdy zasób jeszcze nie istnieje, używane są domyślne
`mcr.microsoft.com/k8se/quickstart:latest` (API) i `mcr.microsoft.com/k8se/quickstart-jobs:latest` (job).
Nazwa joba: `MIGRATIONS_JOB_NAME`, domyślnie `caj-most-migrate`.

Cała reszta należy do Bicepa (zob. „Zasada: wszystko poza obrazem jest w Bicepie”).

### Connection string i użytkownik bazy

Sekret Key Vault `ConnectionStrings--Default` ma postać
`Host=<fqdn>;Port=5432;Database=most;Username=mostadmin;Password=…;SSL Mode=Require`.
Aplikacja czyta go jako `Postgres:ConnectionString` (zmienna `Postgres__ConnectionString` z referencji
`postgres-connection-string`), a nie `ConnectionStrings:Default` — nazwa sekretu w Key Vault została z 003a.

**Na później:** aplikacja łączy się jako administrator serwera. Osobny użytkownik aplikacyjny z minimalnymi
uprawnieniami (i osobny dla migracji) to temat na kolejne zadanie — wymaga utworzenia roli w samej bazie,
czego Bicep nie robi.

## Uwagi

- **Key Vault z purge protection**: usunięty vault (i jego sekrety) zostaje w stanie soft delete przez 90 dni
  i nie da się go wcześniej trwale usunąć. Nazwa zależy od id grupy zasobów, więc po usunięciu i ponownym
  utworzeniu `rg-most-prod` wdrożenie trafi na konflikt nazwy — trzeba wtedy odzyskać vault
  (`az keyvault recover --name kv-most-<sufiks>`) przed ponownym uruchomieniem workflowa.
- **PostgreSQL**: operacje na podzasobach serwera (konfiguracja, firewall, baza) są celowo szeregowane
  (`dependsOn`), bo równoległe kończą się błędem `ServerIsBusy`.
- **Storage**: `allowSharedKeyAccess: false` — dostęp tylko przez Entra ID (managed identity), bez kluczy konta.
- **Wersje API**: najnowsze stabilne dostępne w Bicep 0.49 (bez `-preview`). Przy aktualizacji warto
  sprawdzić regułę lintera `use-recent-api-versions` (domyślnie wyłączona).
- **Lint**: `main.bicep` buduje się bez ostrzeżeń; job CI „Infra (Bicep)” traktuje ostrzeżenie jak błąd.
  Ewentualne wyjątki od reguł — w `infra/bicepconfig.json` z uzasadnieniem.

## Lokalnie

Bez logowania do Azure:

```powershell
az bicep build --file infra/main.bicep --stdout > $null
az bicep lint --file infra/main.bicep
```

`main.prod.bicepparam` wymaga zmiennych `DEPLOYER_PRINCIPAL_ID` i `POSTGRES_ADMIN_PASSWORD`, więc
`az bicep build-params` lokalnie zadziała tylko z ustawionymi (dowolnymi) wartościami:

```powershell
$env:DEPLOYER_PRINCIPAL_ID = [guid]::Empty.ToString(); $env:POSTGRES_ADMIN_PASSWORD = "dummy-password-0123456789"
az bicep build-params --file infra/main.prod.bicepparam --stdout > $null
```

Obrazy Dockera lokalnie (kontekst = katalog główny repo):

```powershell
docker build -f src/Most.Api/Dockerfile -t most-api .
docker build -f src/Most.Api/Dockerfile.migrations -t most-migrate .
```
