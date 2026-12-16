# infra — infrastruktura Azure (Bicep)

Realizuje sekcje 003a, 003b (konfiguracja aplikacji), 003c (wdrożenie aplikacji) i 003d (domeny, kopie logiczne) z
[`docs/specs/003-wdrozenie-azure.md`](../docs/specs/003-wdrozenie-azure.md).
Kroki ręczne (jednorazowe) i uruchomienie: [`docs/deploy.md`](../docs/deploy.md).

Bicep stosują dwa workflowy, oba na poziomie grupy zasobów `rg-most-prod`, z tymi samymi plikami i skryptem
`scripts/prepare-deployment.sh`:

- [`.github/workflows/deploy.yml`](../.github/workflows/deploy.yml) — **wdrożenie aplikacji** (push do `master`
  i `workflow_dispatch`): najpierw Bicep, potem migracje i nowy obraz API, na końcu panel
  (niżej, „Wdrożenie aplikacji”);
- [`.github/workflows/infra.yml`](../.github/workflows/infra.yml) — **zmiany samej infrastruktury** (ręcznie,
  `workflow_dispatch`), z what-if przed wdrożeniem; obrazów nie zmienia.

> **Pierwsze wdrożenie po 003b robi `deploy.yml`**, nie `infra.yml`. Od 003b Container App ma port 8080, sondy
> `/health/*` i referencje do sekretów Key Vault; obraz zastępczy (`quickstart`, port 80) takich sond nie przejdzie.
> `deploy.yml` stosuje tę konfigurację razem z pierwszym prawdziwym obrazem (`docs/deploy.md`, krok 8).

## Zasada: wszystko poza obrazem jest w Bicepie

Bicep jest właścicielem całej konfiguracji Container App, jobów (migracje, kopie) i Static Web App **poza
obrazami**: port, zmienne środowiskowe, **sekrety** (referencje Key Vault), **sondy**, zasoby, skalowanie,
**harmonogram kopii** oraz **domeny i certyfikaty** (003d). Zmieniamy je w `main.bicep` / `main.prod.bicepparam`,
nigdy przez `az containerapp update --set-env-vars` / `az containerapp secret set` / `az containerapp hostname`
ani w portalu — kolejne uruchomienie Bicepa (`infra.yml` albo `deploy.yml`) by je cofnęło. Obrazy ustawia wdrożenie aplikacji (003c),
a `infra.yml` przejmuje obrazy bieżące (niżej).

## Pliki

| Plik | Co |
|---|---|
| `main.bicep` | Punkt wejścia: parametry, nazwy, zmienne i sekrety API, moduły, outputy |
| `main.prod.bicepparam` | Parametry produkcji (bez sekretów i identyfikatorów; wartości zmienne czytane ze zmiennych środowiskowych) |
| `modules/monitoring.bicep` | Log Analytics (retencja 30 dni, dzienny limit) + środowisko Container Apps (Consumption) |
| `modules/identity.bicep` | Managed identity `id-most-api` (user-assigned) |
| `modules/container-app.bicep` | Container App `ca-most-api` (ingress zewnętrzny HTTPS, 0–1 replik, sondy, sekrety z Key Vault, domeny); ustawienia jako jeden typowany obiekt `ContainerAppSettings` |
| `modules/managed-certificate.bicep` | Certyfikat zarządzany środowiska Container Apps dla domeny API (walidacja `CNAME`) |
| `modules/migrations-job.bicep` | Container Apps Job `caj-most-migrate` (bundle migracji EF Core, wyzwalany ręcznie) |
| `modules/backup-job.bicep` | Container Apps Job `caj-most-backup` (kopia logiczna `pg_dump`, harmonogram + ręcznie) |
| `backup/Dockerfile`, `backup/backup.sh` | Obraz `ghcr.io/grzes88/most-backup`: klient PostgreSQL 17, `pg_dump -Fc` → Blob Storage przez managed identity |
| `modules/postgres.bicep` | PostgreSQL Flexible Server 17, B1ms, 32 GB, baza `most`, TLS wymuszone, reguła „Allow Azure services” |
| `modules/key-vault.bicep` | Key Vault (RBAC, soft delete, purge protection), role, sekrety bazy |
| `modules/backup-storage.bicep` | Konto Storage na kopie logiczne, kontener `pg-backups`, lifecycle 84 dni |
| `modules/media-storage.bicep` | Konto Storage na media (005b), kontener `media` publiczny na poziomie **Blob**, rola dla API |
| `blogs.json` | Lista blogów (006d); czytają ją Bicep i `blog.yml` — zob. „Blogi” |
| `modules/static-web-app.bicep` | Static Web App (Free, `eastus2`) z opcjonalną domeną (`cname-delegation`): `swa-most-panel` i po jednej na blog |
| `scripts/prepare-deployment.sh` | Ustala hasło administratora bazy, bieżące obrazy API i obu jobów oraz wystawione certyfikaty zarządzane przed what-if/deploy |
| `scripts/deploy-bicep.sh` | `az deployment group create --no-wait`, odpytywanie stanu (limit 45 min), odświeżanie logowania OIDC, przy porażce lista nieudanych operacji (`deploy.yml`, `infra.yml`) |
| `scripts/run-migrations.sh` | Uruchamia job migracji, czeka na wynik, pobiera jego log z Log Analytics (`deploy.yml`) |
| `scripts/deploy-api-image.sh` | Zmienia obraz API, czeka na rewizję, test dymny `/health/ready`, w razie porażki powrót do poprzedniego obrazu (`deploy.yml`) |
| `scripts/redact-azure-ids.sh` | Filtr: id subskrypcji i tenanta → `<subscription>` / `<tenant>` przed zapisem do podsumowania joba |

## Zasoby i nazwy

| Zasób | Nazwa | Uwagi |
|---|---|---|
| Log Analytics | `log-most-prod` | PerGB2018, 30 dni, limit `logAnalyticsDailyQuotaGb` (domyślnie 0,1 GB/dzień) |
| Środowisko Container Apps | `cae-most-prod` | Tylko Consumption (bez profili), logi → Log Analytics |
| Managed identity | `id-most-api` | Key Vault Secrets User, Storage Blob Data Contributor (kontener `pg-backups`, konto `stmedia…`); używana przez API i oba joby |
| Container App | `ca-most-api` | Port 8080, `minReplicas: 0`, `maxReplicas: 1`, 0,25 vCPU / 0,5 GiB, sondy `/health/*`, sekrety z Key Vault, domena `api.goodpages.eu` (`SniEnabled`) |
| Certyfikat zarządzany | `mc-api-goodpages-eu` | Podzasób `cae-most-prod`, dla `api.goodpages.eu`, wystawia i odnawia Azure (DigiCert), bez opłat |
| Container Apps Job | `caj-most-migrate` | Wyzwalanie ręczne, timeout 600 s, 1 ponowienie, 0,25 vCPU / 0,5 GiB, connection string z Key Vault |
| Container Apps Job | `caj-most-backup` | Harmonogram `0 2 * * 1` (UTC) + ręcznie, timeout 1800 s, 1 ponowienie, 0,25 vCPU / 0,5 GiB, hasło bazy z Key Vault |
| PostgreSQL Flexible Server | `psql-most-<sufiks>` | Login `mostadmin`, PITR 7 dni, bez HA i geo-redundancji, auto-grow wyłączony |
| Key Vault | `kv-most-<sufiks>` | 21 znaków (limit 24) |
| Konto Storage | `stmost<sufiks>` | 19 znaków (limit 24, tylko małe litery i cyfry), bez kluczy współdzielonych; kopie bazy, **prywatne** |
| Konto Storage (media) | `stmedia<sufiks>` | 20 znaków, StorageV2, Standard_LRS, Hot, TLS 1.2, tylko HTTPS, bez kluczy współdzielonych; kontener `media` z odczytem anonimowym pojedynczych plików (zob. „Media”) |
| Static Web App | `swa-most-panel` | Region `eastus2` (`westeurope` odrzuca nowe subskrypcje: `RequestDisallowedByAzure`); kod panelu wdraża `deploy.yml`; domena `panel.goodpages.eu` z certyfikatem SWA (Free: do 2 domen) |
| Static Web App (blog) | `swa-most-blog-<slug>` | Jedna na wpis w `blogs.json`, Free, `eastus2`; strony wdraża `blog.yml` |

`<sufiks>` = `uniqueString(resourceGroup().id)` — 13 znaków, stały dla tej grupy zasobów.

Outputy wdrożenia (workflow wypisuje je w podsumowaniu joba):

| Output | Po co |
|---|---|
| `containerAppFqdn` | Domyślny host API — cel `CNAME api` |
| `customDomainVerificationId` | Wartość rekordu `TXT asuid.api` (dowód własności domeny dla Container Apps) |
| `staticWebAppDefaultHostname` | Domyślny host panelu — cel `CNAME panel` |
| `blogStaticWebApps` | Slug i domyślny host każdego bloga — cel `CNAME` jego domeny |
| `apiUrl`, `panelUrl` | Adresy publiczne (własne domeny albo domyślne hosty, gdy parametr domeny jest pusty) |
| `migrationsJobName`, `backupJobName` | Nazwy jobów |
| `keyVaultName`, `keyVaultUri`, `postgresServerFqdn`, `storageAccountName` | Pozostałe zasoby |
| `mediaStorageAccountName`, `mediaPublicBaseUrl` | Konto mediów i publiczny adres kontenera `media` (podstawa adresów zdjęć w API) |

Wartości do DNS da się też odczytać przed wdrożeniem 003d poleceniami `az` (`docs/deploy.md`, krok 11.1).

Poza Bicepem (ręcznie, raz): grupa zasobów, rejestracja dostawców zasobów, budżet kosztów, aplikacja
w Entra ID z federated credential i rolami, sekrety aplikacji w Key Vault — zob. `docs/deploy.md`.

## Konfiguracja API (Container App)

### Zmienne środowiskowe

| Zmienna | Wartość | Po co |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | `appsettings.Production.json`: logi JSON, bez migracji przy starcie, HSTS i przekierowanie na HTTPS |
| `ForwardedHeaders__Enabled` | `true` | Ingress ustawia `X-Forwarded-For`/`X-Forwarded-Proto`: limity per IP klienta, rozpoznanie HTTPS |
| `Cors__AllowedOrigins__0` | `https://panel.goodpages.eu` | Panel na własnej domenie (parametr `panelOrigins`) — jedyny origin od 003d; domyślny host SWA usunięty, bo tam logowanie i tak nie działa (ciasteczko `SameSite=Strict`) |
| `Media__BlobServiceUri` | `https://stmedia<sufiks>.blob.core.windows.net/` | Zapis wariantów zdjęć (output modułu `media-storage`) |
| `Media__ContainerName` | `media` | Parametr `mediaContainerName` |
| `Media__PublicBaseUrl` | `https://stmedia<sufiks>.blob.core.windows.net/media` | Podstawa absolutnych adresów zdjęć w odpowiedziach API |
| `Media__ManagedIdentityClientId` | client id `id-most-api` | API łączy się z kontem tożsamością zarządzaną (`ManagedIdentityCredential`), bez kluczy — jak job kopii (`AZURE_CLIENT_ID`) |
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
| `delivery-build-key` | `Delivery--BuildKey` | `Delivery__BuildKey` | ręcznie, tylko gdy `blogSecretsEnabled` (`docs/deploy.md`, „Blog”) |
| `site-rebuild-github-token` | `SiteRebuild--GitHubToken` | `SiteRebuild__GitHubToken` | jw. |

- **Wszystkie sekrety muszą istnieć w Key Vault przed wdrożeniem** — referencja do brakującego sekretu kończy
  się błędem rewizji.
- `bootstrapOperatorEnabled` (w `main.prod.bicepparam` na start `true`, od 003d `false` — operator już istnieje):
  najpierw wdrożenie z `false` (usuwa referencje), dopiero potem usunięcie sekretów `Bootstrap--Operator--*`
  z Key Vault (`docs/deploy.md`, krok 13.3).
- `blogSecretsEnabled` (domyślnie `false`): włącz dopiero, gdy oba sekrety bloga są w Key Vault. Bez nich API
  działa normalnie: limit Delivery tylko na IP, wyzwalacz przebudowy nic nie robi.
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

Uruchomienie ręczne (przy każdym wdrożeniu robi to `deploy.yml` przed zmianą obrazu API):

```powershell
az containerapp job start --name caj-most-migrate --resource-group rg-most-prod
az containerapp job execution list --name caj-most-migrate --resource-group rg-most-prod --output table
```

## Własne domeny (003d)

Parametry `apiCustomDomain` (`api.goodpages.eu`) i `panelCustomDomain` (`panel.goodpages.eu`) w
`main.prod.bicepparam`; pusty parametr = bez domeny (moduły da się wdrożyć bez DNS). **Rekordy DNS muszą istnieć
przed wdrożeniem** — Azure sprawdza je w chwili dodawania domeny (`docs/deploy.md`, krok 11):
`CNAME api` → `containerAppFqdn`, `TXT asuid.api` → `customDomainVerificationId`, `CNAME panel` →
`staticWebAppDefaultHostname`.

### API (Container App): certyfikat zarządzany, wzorzec dwufazowy

Certyfikat zarządzany środowiska (`Microsoft.App/managedEnvironments/managedCertificates`, walidacja `CNAME`,
bezpłatny, odnawiany przez Azure) można utworzyć dopiero dla nazwy, która **jest już dodana do aplikacji**,
a powiązanie `SniEnabled` wymaga istniejącego certyfikatu. Stąd przy **pierwszym** wdrożeniu z domeną trzy kroki
w jednym wdrożeniu Bicepa (`main.bicep`, „API custom domain”):

1. moduł `container-app` (wdrożenie `container-app`) z domeną `bindingType: 'Disabled'`,
2. moduł `managed-certificate` (`api-certificate`) — certyfikat `mc-api-goodpages-eu`,
3. ten sam moduł `container-app` drugi raz (`container-app-domain-binding`) z `bindingType: 'SniEnabled'`
   i `certificateId`.

**Te same obrazy i parametry w obu fazach.** Wszystkie ustawienia aplikacji poza domenami są jednym obiektem
`apiAppSettings` typu `ContainerAppSettings` (typ eksportowany z `modules/container-app.bicep`); oba wdrożenia
modułu przekazują tę samą zmienną, różnią się tylko `customDomains`. Druga faza nie może więc zmienić obrazu
(nadal bieżący obraz API z `prepare-deployment.sh`), sekretów ani zmiennych ustawionych w pierwszej.

**Kolejne wdrożenia są idempotentne.** `prepare-deployment.sh` odczytuje wystawione certyfikaty zarządzane
środowiska (`az containerapp env certificate list`, stan `Succeeded`) i przekazuje je jako
`existingManagedCertificates` (zmienna `EXISTING_MANAGED_CERTIFICATES`, JSON `[{ name, subject }]`). Gdy
certyfikat dla `apiCustomDomain` istnieje, **pierwsze** wdrożenie modułu od razu ustawia `SniEnabled` z tym
certyfikatem (także gdy ma inną nazwę), a kroki 2–3 są pomijane (`if`). Skutki:

- certyfikat nie jest tworzony ponownie (ani ponownie walidowany),
- HTTPS na domenie nie jest ani na chwilę wyłączany (bez przejścia przez `Disabled`),
- przerwane pierwsze wdrożenie (np. DNS jeszcze niewidoczny) wystarczy uruchomić ponownie — jeśli certyfikat zdążył
  powstać, zostanie powiązany; jeśli nie, trzy kroki powtórzą się (PUT jest idempotentny).

Rozważane alternatywy: zawsze trzy kroki (każde wdrożenie wyłączałoby na chwilę HTTPS i ponownie wdrażało
certyfikat), certyfikat jako `existing` (Bicep nie umie sprawdzić istnienia zasobu — wdrożenie bez certyfikatu by
padło), osobny parametr w `bicepparam` ustawiany ręcznie po pierwszym wdrożeniu (łatwo zapomnieć). Odczyt stanu
w `prepare-deployment.sh` pasuje do tego, jak już przejmujemy bieżące obrazy.

### Panel (Static Web App)

`Microsoft.Web/staticSites/customDomains` z `validationMethod: 'cname-delegation'`: walidacją jest sam rekord
`CNAME panel` → domyślny host; certyfikat TLS wystawia i odnawia Static Web Apps (w planie Free bez opłat, do dwóch
własnych domen). Ponowne wdrożenie istniejącej domeny niczego nie zmienia.

### CORS i ciasteczko refresh

CORS (`panelOrigins`) przyjmuje tylko `https://panel.goodpages.eu`. Ciasteczko refresh bez zmian: ciasteczko
hosta `api.goodpages.eu` (bez atrybutu `Domain`), `SameSite=Strict`, ścieżka `/api/account`. `panel.goodpages.eu`
i `api.goodpages.eu` to ten sam „site” (`goodpages.eu`), więc przeglądarka wysyła ciasteczko przy odświeżaniu sesji
z panelu — w przeciwieństwie do `*.azurestaticapps.net` → `*.azurecontainerapps.io`.

## Kopie logiczne: job `caj-most-backup` (003d)

Uzupełnienie automatycznych kopii PITR serwera (7 dni): raz w tygodniu `pg_dump -Fc` bazy `most` do kontenera
`pg-backups` konta Storage, plik `most-<UTC, np. 20261207T020013Z>.dump`. Retencja: reguła cyklu życia konta
(`backup-storage.bicep`) usuwa pliki starsze niż 84 dni (12 tygodni).

| | |
|---|---|
| Harmonogram | `backupCronExpression = '0 2 * * 1'` (UTC): poniedziałek 02:00 UTC = noc z niedzieli na poniedziałek w Polsce (03:00 CET zimą, 04:00 CEST latem). Cron Container Apps jest zawsze w UTC. |
| Ręcznie | `az containerapp job start --name caj-most-backup --resource-group rg-most-prod` (`docs/deploy.md`, krok 14) |
| Obraz | `ghcr.io/grzes88/most-backup:<sha>` z `infra/backup/Dockerfile` (Alpine + `postgresql17-client`, `curl`, `jq`; użytkownik nie-root) |
| Baza | `PGHOST`/`PGDATABASE`/`PGUSER` jawnie, `PGPASSWORD` z referencji Key Vault `postgres-admin-password`, `PGSSLMODE=require` |
| Storage | tożsamość `id-most-api` (rola *Storage Blob Data Contributor* na kontenerze — już z 003a); konto nie przyjmuje kluczy |

**Wersja klienta.** `pg_dump` musi mieć tę samą wersję główną co serwer albo nowszą; serwer to PostgreSQL 17,
obraz ma `pg_dump` 17 (`postgresql17-client`). Przy podniesieniu wersji serwera trzeba podnieść też pakiet w obrazie.

**Jak skrypt dostaje się do Storage — REST Blob z tokenem (`curl`).** W Container Apps tożsamość zarządzana nie
działa przez IMDS (`169.254.169.254`), tylko przez endpoint `IDENTITY_ENDPOINT` z nagłówkiem
`X-IDENTITY-HEADER` (`api-version=2019-08-01`, `client_id` wybiera tożsamość przypisaną przez użytkownika).
`backup.sh` pobiera token dla `https://storage.azure.com/` i wysyła plik jednym żądaniem *Put Blob*
(`curl --upload-file`, strumieniowo; limit pojedynczego żądania 5000 MiB — dla tej bazy z dużym zapasem).
Dlaczego nie inaczej:

- `az` w obrazie — kilkaset MB (Python), dłuższy start, a i tak trzeba by logować się tą samą tożsamością;
- `azcopy` — samodzielny plik, ale jego logowanie tożsamością zarządzaną zakłada IMDS albo dodatkową konfigurację
  pod Container Apps; trzeba by go pobierać z zewnątrz i śledzić jego wersje;
- `curl` + `jq` — dwa małe pakiety Alpine, cały przepływ (token, upload, kod odpowiedzi) widoczny w 80 liniach.

**Porażki kończą wykonanie błędem** (`set -eu`, kod wyjścia ≠ 0 → wykonanie joba `Failed`, z jednym ponowieniem):
brak zmiennej, błąd `pg_dump`, pusty plik, plik nieczytelny dla `pg_restore --list`, brak tokenu, upload z kodem
innym niż `201`. Skrypt nie wypisuje hasła ani tokenu (bez `set -x`; przy błędzie uploadu wypisuje tylko treść
odpowiedzi Storage — XML z kodem błędu). Plik roboczy w `/tmp` (pamięć ulotna repliki) jest usuwany na końcu.

## Media: konto `stmedia…` (005b)

Zdjęcia treści (warianty WebP 400/800/1600 px) leżą w kontenerze `media` osobnego konta i przeglądarki pobierają je
bezpośrednio stamtąd (`https://stmedia<sufiks>.blob.core.windows.net/media/{workspaceId}/{assetId}/{width}.webp`),
do czasu CDN i własnej domeny (spec 005, decyzja 2).

**Dlaczego osobne konto i dlaczego publiczne tylko na poziomie Blob.** Odczyt anonimowy wymaga
`allowBlobPublicAccess: true` na **koncie** — ustawienie dotyczy wszystkich jego kontenerów. Na koncie kopii bazy
(`stmost…`) byłoby to ryzyko (jedna pomyłka w kontenerze `pg-backups` = publiczne zrzuty bazy), więc media mają
własne konto, a `stmost…` zostaje bez zmian, z `allowBlobPublicAccess: false`. Kontener `media` ma
`publicAccess: 'Blob'`: anonimowo da się pobrać **pojedynczy plik** o znanej nazwie, ale **nie** listować
kontenera (`Container` by na to pozwalał). Nazwy plików zawierają losowe identyfikatory (UUID v7 przestrzeni
i zdjęcia), więc bez adresu z API plików nie da się znaleźć. Zapis tylko przez Entra ID: `allowSharedKeyAccess: false`
(brak kluczy konta i SAS opartych na kluczu), `defaultToOAuthAuthentication: true`, rola *Storage Blob Data
Contributor* dla `id-most-api` na koncie. Kontener tworzy Bicep; API nie ma uprawnień do jego tworzenia ani zmiany
poziomu dostępu (lokalnie i w testach kontener zakłada API w Azurite, `Media:CreateContainerOnStartup`).

Pliki mają `Content-Type: image/webp` i `Cache-Control: public, max-age=31536000, immutable` — plik pod danym adresem
nigdy się nie zmienia (API zapisuje z warunkiem `If-None-Match: *`, nowe zdjęcie dostaje nowe id). Usunięcie
zdjęcia przez API usuwa jego pliki. Origin konta trafia do `img-src` CSP panelu (`deploy.yml` odczytuje go z Azure,
zob. „Panel: `web/admin/public/staticwebapp.config.json`”).

## Blogi: `blogs.json` i `blog.yml` (006d)

Jeden wpis w `infra/blogs.json` to jeden blog. Uruchomienie krok po kroku: `docs/deploy.md`, krok 19.

| Pole | Znaczenie |
|---|---|
| `slug` | Przestrzeń w MOST (`WORKSPACE_SLUG` budowania, wejście `workspace` workflowu) |
| `domain` | Domena bloga, bez `https://` |
| `staticWebApp` | Nazwa zasobu, `swa-most-blog-<slug>` |
| `tokenSecret` | Nazwa sekretu z tokenem wdrożenia w environmencie `blog-production` (`SWA_TOKEN_…`) |
| `customDomainEnabled` | `false` do czasu, aż istnieje `CNAME`. `true`: Bicep podpina domenę, a harmonogram zaczyna budować blog |

`.github/workflows/blog.yml`:

- **Uruchomienia:** `workflow_dispatch` (API po zmianie treści albo ręcznie), co 15 minut kontrola `build-info.json`
  z domeny bloga (nie budzi API), raz w nocy wszystkie blogi. Wybór blogów: `web/blog/scripts/select-blogs.mjs`.
- **Kod zawsze z `master`**, także gdy harmonogram uruchamia workflow z `develop`. Z `develop` pochodzi wtedy tylko
  sam plik workflowu.
- **Kolejka na przestrzeń** (`concurrency: blog-<slug>`): jedna budowa w toku i najwyżej jedna oczekująca.
- **Sekrety** z environmentu `blog-production` (bez recenzentów, gałęzie `develop` i `master`), tylko w krokach, które
  ich używają; `npm ci` ich nie widzi. Bez logowania do Azure: token wdrożenia dotyczy jednej Static Web App, a OIDC
  z rolami do całej grupy zasobów w environmencie bez zatwierdzania dawałby za dużo. Dlatego inaczej niż w panelu token
  jest zapisany w GitHubie.
- **Przed wdrożeniem** sprawdza, czy klucza budowania nie ma w wygenerowanych plikach; **po nim** — czy blog odpowiada
  i czy `build-info.json` pochodzi z tej budowy.

## Obrazy (GHCR)

Obrazy `ghcr.io/grzes88/most-api`, `ghcr.io/grzes88/most-migrate` (od 003c) i `ghcr.io/grzes88/most-backup`
(od 003d) są **publiczne**: repozytorium jest publiczne, a w obrazach nie ma sekretów ani
`appsettings.Development.json` (`.dockerignore`). Dlatego Container App i joby **nie mają skonfigurowanego rejestru** (`registries`) ani poświadczeń do niego.

Budowane i wypychane przez `deploy.yml` (job **Images**) z tagiem **pełnego sha commita** — wdrażamy zawsze po sha,
nigdy `latest`. Etykiety OCI: `org.opencontainers.image.source` (repozytorium — GHCR łączy z nim pakiet),
`revision` (sha), `version` (`git describe --tags --always`). Pakiety po pierwszym pushu są prywatne: widoczność
**Public** ustawia się raz ręcznie (`docs/deploy.md`, kroki 8.3 i 14.1). CI buduje obrazy bez push (job
„Docker images”): API i migracji przy zmianach w `src/`, `Directory.*.props`, `global.json`, `dotnet-tools.json`,
`.dockerignore`, a obraz kopii przy zmianach w `infra/backup/` (własny kontekst budowania); cache warstw
(`type=gha`) jest wspólny z `deploy.yml`.

## Wdrożenie aplikacji (`deploy.yml`)

Wyzwalacze: push do `master` (scalenie wydania) i `workflow_dispatch` (np. z `develop` przed pierwszym wydaniem).
`concurrency: deploy-production` (ta sama grupa co `infra.yml`): jedna zmiana `rg-most-prod` naraz, trwające
wdrożenie nigdy nie jest anulowane.

| Job | Environment | Co |
|---|---|---|
| **Test** | — | `ci.yml` wywołany jako workflow wielokrotnego użytku (`workflow_call`) — te same checki co w PR |
| **Images** | — | Build i push `most-api:<sha>`, `most-migrate:<sha>` i `most-backup:<sha>` do GHCR (`packages: write` tylko tu) |
| **Deploy API** | `production` (zatwierdzenie) | Kroki 1–5 niżej |
| **Deploy panel** | `production` (zatwierdzenie) | Krok 6 niżej, tylko po udanym **Deploy API** |

**Deploy API**:

1. Maskowanie id subskrypcji i tenanta, logowanie OIDC.
2. **Bicep**: `prepare-deployment.sh` (hasło z Key Vault, bieżące obrazy), potem `MIGRATIONS_IMAGE` i `BACKUP_IMAGE`
   nadpisane nowymi obrazami jobów (`<sha>`), `CONTAINER_IMAGE` zostaje bieżący → `scripts/deploy-bicep.sh`
   (`az deployment group create --no-wait` i odpytywanie stanu, limit 45 min, odświeżanie logowania OIDC —
   „Lekcje z v0.3.0”).
   Dzięki temu konfiguracja Container App (port, sondy, sekrety, domeny) zawsze odpowiada wdrażanemu kodowi.
   Przy pierwszym wdrożeniu z domeną ten krok obejmuje trzy fazy z „Własne domeny”.
3. **Migracje**: `scripts/run-migrations.sh` — `az containerapp job start`, odpytywanie statusu wykonania
   (limit 25 min = dwie próby po 600 s + start), log wykonania z Log Analytics do podsumowania. Porażka kończy
   wdrożenie; **API pozostaje nietknięte**.
4. **Obraz API**: `scripts/deploy-api-image.sh` — zapamiętuje bieżący obraz, `az containerapp update --image
   ghcr.io/grzes88/most-api:<sha>`, czeka, aż nowa rewizja będzie `latestReadyRevisionName` (do 5 min; tryb
   `Single` trzyma ruch na starej rewizji, dopóki nowa nie jest gotowa).
5. **Test dymny**: `GET https://<fqdn>/health/ready` = 200, ponawiany do 3 min (zimny start przy `minReplicas: 0`).
   Porażka (rewizja niegotowa albo test dymny) → **powrót do zapamiętanego obrazu** i job kończy się błędem.

**Deploy panel** (krok 6): `npm ci` + `npm run generate` z `NUXT_PUBLIC_API_BASE` = zmienna `API_BASE_URL`
environmentu `production`; token wdrożeniowy Static Web App **pobierany w locie**
(`az staticwebapp secrets list … --query properties.apiKey`), maskowany, nigdzie nie zapisywany (ani w sekretach
GitHuba, ani w Key Vault); upload gotowego `.output/public/` akcją `Azure/static-web-apps-deploy` (bez budowania Oryx);
test dymny: `/` i `/sign-in` (fallback SPA) na domyślnym hoście = 200.

**Wycofanie.** Migracje nie są cofane automatycznie — dlatego muszą być zgodne wstecz z poprzednią wersją API
(dodawanie kolumn/tabel; usuwanie dopiero w kolejnym wydaniu). Przy nieudanym teście dymnym wraca poprzedni obraz
API, a schemat bazy zostaje nowy. Ręczny powrót do starszej wersji: `az containerapp update --name ca-most-api
--resource-group rg-most-prod --image ghcr.io/grzes88/most-api:<starszy sha>` (konfiguracja z Bicepa się nie
zmienia; przy niezgodności konfiguracji — nowy przebieg `deploy.yml` ze starszego commita).

**Pierwsze wdrożenie po 003b.** Krok 2 stosuje konfigurację z 003b (port 8080, sondy, sekrety) jeszcze z obrazem
zastępczym `quickstart` (port 80), więc przez kilka minut Container App ma niezdrową rewizję. Krok 4 to naprawia.
Jeśli wdrożenie zatrzyma się wcześniej (np. migracje, prywatne pakiety GHCR), API zostaje niezdrowe do czasu
kolejnego udanego przebiegu — przed pierwszym wdrożeniem i tak nie działało.

**Relacja do `infra.yml`.** `deploy.yml` stosuje Bicep przy każdym wdrożeniu, więc zmiany infrastruktury scalone
razem z kodem wchodzą z wydaniem. `infra.yml` służy do zmian samej infrastruktury między wydaniami (z what-if
przed wdrożeniem) i nie zmienia obrazów. `deploy.yml` nie ma kroku what-if — większe zmiany infrastruktury
najpierw przez `infra.yml`.

**Publiczne logi.** Repozytorium jest publiczne, więc logi i podsumowania Actions też. Joby z logowaniem do Azure
(w obu workflowach) zaczynają od `::add-mask::` dla id subskrypcji i tenanta, a wszystko, co trafia do
`$GITHUB_STEP_SUMMARY`, przechodzi przez `scripts/redact-azure-ids.sh` (maskowanie nie obejmuje podsumowań).

### Panel: `web/admin/public/staticwebapp.config.json`

- `navigationFallback` → `/index.html` (trasy panelu Nuxt w trybie SPA), z wyjątkiem `/_nuxt/*` i plików statycznych.
- Nagłówki: `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`,
  `X-Frame-Options: DENY` oraz CSP (`default-src 'self'`, bez `unsafe-inline`/`unsafe-eval`,
  `frame-ancestors 'none'`). `script-src` dopuszcza dodatkowo skróty (sha256) skryptów inline powłoki — wpisuje je
  `npm run generate` w miejsce `__INLINE_SCRIPT_HASHES__` (`docs/frontend.md`, „CSP”).
- `connect-src 'self' __API_ORIGIN__`: placeholder zamieniany w `deploy.yml` na origin z `API_BASE_URL` — tej samej
  zmiennej, z której budowany jest panel, więc CSP nie rozjedzie się z adresem API (także po zmianie adresu w 003d:
  zmiana zmiennej + nowe wdrożenie). Lokalnie plik nie ma znaczenia (`npm run dev` go nie używa).
- `img-src 'self' data: __MEDIA_ORIGIN__`: placeholder zamieniany w `deploy.yml` na origin konta mediów
  (`https://stmedia<sufiks>.blob.core.windows.net`), odczytany przy wdrożeniu z grupy zasobów (`az storage account list`),
  więc nazwa konta nie trafia do repozytorium. Brak konta albo placeholder pozostawiony w pliku przerywa job.

## Jak działa `infra.yml`

1. **validate** — `az bicep build` + `az bicep lint`, potem `az deployment group what-if`; wynik trafia
   do podsumowania joba.
2. **deploy** — `az deployment group create` z tymi samymi parametrami przez `scripts/deploy-bicep.sh`
   (jak w `deploy.yml`), outputy w podsumowaniu.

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
| `BACKUP_IMAGE` | Obraz joba `caj-most-backup` (niżej) |
| `EXISTING_MANAGED_CERTIFICATES` | Wystawione certyfikaty zarządzane środowiska (JSON, „Własne domeny”) |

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

### Obrazy API i jobów nie są nadpisywane

Obrazy ustawia wdrożenie aplikacji (`deploy.yml`: obraz joba przez Bicep, obraz API przez `az containerapp update --image …`).
Żeby ponowne uruchomienie `infra.yml` nie cofnęło ich do obrazów zastępczych, skrypt odczytuje obraz bieżącej
rewizji API i obu jobów (`properties.template.containers[0].image` przez `az resource show`) i przekazuje je jako
`containerImage`, `migrationsImage` i `backupImage`. Gdy zasób jeszcze nie istnieje, używane są domyślne
`mcr.microsoft.com/k8se/quickstart:latest` (API) i `mcr.microsoft.com/k8se/quickstart-jobs:latest` (joby).
Nazwy jobów: `MIGRATIONS_JOB_NAME` (domyślnie `caj-most-migrate`), `BACKUP_JOB_NAME` (domyślnie `caj-most-backup`).

Cała reszta należy do Bicepa (zob. „Zasada: wszystko poza obrazem jest w Bicepie”).

### Connection string i użytkownik bazy

Sekret Key Vault `ConnectionStrings--Default` ma postać
`Host=<fqdn>;Port=5432;Database=most;Username=mostadmin;Password=…;SSL Mode=Require`.
Aplikacja czyta go jako `Postgres:ConnectionString` (zmienna `Postgres__ConnectionString` z referencji
`postgres-connection-string`), a nie `ConnectionStrings:Default` — nazwa sekretu w Key Vault została z 003a.

**Na później:** aplikacja łączy się jako administrator serwera. Osobny użytkownik aplikacyjny z minimalnymi
uprawnieniami (i osobny dla migracji) to temat na kolejne zadanie — wymaga utworzenia roli w samej bazie,
czego Bicep nie robi.

## Lekcje z v0.3.0

**1. Wdrożenie wisiało 3 h 27 min na domenie panelu.**
Objaw: moduł `static-web-app` (dodanie `panel.goodpages.eu`) w stanie `Running` przez godziny, potem
`AuthorizationFailed` dla `Microsoft.Web/locations/staticSitesOperationStatuses/read`; domena mimo to się dodała.
Przyczyna: status operacji asynchronicznej Static Web Apps leży na poziomie **subskrypcji**
(`/subscriptions/…/providers/Microsoft.Web/locations/eastus2/staticSitesOperationStatuses/…`), a
`github-most-infra` miał role tylko na `rg-most-prod`, więc Azure Resource Manager nie mógł odczytać wyniku.
Rozwiązanie: rola **Reader na subskrypcji** dla service principal `github-most-infra` (dodana ręcznie; opis
i sprawdzenie: `docs/deploy.md`, krok 4). Reader niczego nie zmienia i nie czyta sekretów.

**2. „Apply Bicep” padł po 56 min z `AADSTS700024`.**
Objaw: `Client assertion is not within its valid time range` w trakcie `az deployment group create`.
Przyczyna: `azure/login` loguje się raz, tokenem OIDC GitHuba ważnym kilka minut; gdy po ok. godzinie az
potrzebuje nowego tokenu Azure, stary token GitHuba jest już nieważny, a synchroniczne `az deployment group create`
czekało dłużej.
Rozwiązanie: `scripts/deploy-bicep.sh` (oba workflowy) uruchamia wdrożenie z `--no-wait` i odpytuje
`az deployment group show … properties.provisioningState` co 30 s. Co 4 min (i po błędzie uwierzytelnienia)
pobiera nowy token GitHuba (`ACTIONS_ID_TOKEN_REQUEST_URL` / `ACTIONS_ID_TOKEN_REQUEST_TOKEN`, audience
`api://AzureADTokenExchange`, wymaga `id-token: write`) i loguje się ponownie
(`az login --service-principal --federated-token`). Limit 45 min (`DEPLOYMENT_TIMEOUT_SECONDS`) — po nim krok
kończy się błędem, ale **wdrożenia w Azure nie anuluje** (sprawdzenie: `az deployment group show`). Przy porażce
skrypt wypisuje operacje ze stanem innym niż `Succeeded` z kodem i komunikatem błędu, także do podsumowania joba
(przez `redact-azure-ids.sh`). Kolejne kroki `deploy.yml` (migracje, obraz API) startują ze świeżym logowaniem.

## Uwagi

- **Key Vault z purge protection**: usunięty vault (i jego sekrety) zostaje w stanie soft delete przez 90 dni
  i nie da się go wcześniej trwale usunąć. Nazwa zależy od id grupy zasobów, więc po usunięciu i ponownym
  utworzeniu `rg-most-prod` wdrożenie trafi na konflikt nazwy — trzeba wtedy odzyskać vault
  (`az keyvault recover --name kv-most-<sufiks>`) przed ponownym uruchomieniem workflowa.
- **PostgreSQL**: operacje na podzasobach serwera (konfiguracja, firewall, baza) są celowo szeregowane
  (`dependsOn`), bo równoległe kończą się błędem `ServerIsBusy`.
- **Storage**: `allowSharedKeyAccess: false` na obu kontach — dostęp tylko przez Entra ID (managed identity), bez kluczy
  konta. Odczyt anonimowy (`allowBlobPublicAccess`) wyłącznie na koncie mediów, kontener `media`, poziom `Blob`.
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
docker build -f infra/backup/Dockerfile -t most-backup infra/backup
```
