# infra — infrastruktura Azure (Bicep)

Realizuje sekcję 003a z [`docs/specs/003-wdrozenie-azure.md`](../docs/specs/003-wdrozenie-azure.md).
Kroki ręczne (jednorazowe) i uruchomienie: [`docs/deploy.md`](../docs/deploy.md).

Infrastrukturę wdraża **wyłącznie** workflow [`.github/workflows/infra.yml`](../.github/workflows/infra.yml)
(ręcznie, `workflow_dispatch`), na poziomie grupy zasobów `rg-most-prod`.

## Pliki

| Plik | Co |
|---|---|
| `main.bicep` | Punkt wejścia: parametry, nazwy, moduły, outputy |
| `main.prod.bicepparam` | Parametry produkcji (bez sekretów i identyfikatorów; wartości zmienne czytane ze zmiennych środowiskowych) |
| `modules/monitoring.bicep` | Log Analytics (retencja 30 dni, dzienny limit) + środowisko Container Apps (Consumption) |
| `modules/identity.bicep` | Managed identity `id-most-api` (user-assigned) |
| `modules/container-app.bicep` | Container App `ca-most-api` (ingress zewnętrzny HTTPS, 0–1 replik) |
| `modules/postgres.bicep` | PostgreSQL Flexible Server 17, B1ms, 32 GB, baza `most`, TLS wymuszone, reguła „Allow Azure services” |
| `modules/key-vault.bicep` | Key Vault (RBAC, soft delete, purge protection), role, sekrety bazy |
| `modules/backup-storage.bicep` | Konto Storage na kopie logiczne, kontener `pg-backups`, lifecycle 84 dni |
| `modules/static-web-app.bicep` | Static Web App `swa-most-panel` (Free, `westeurope`) |
| `scripts/prepare-deployment.sh` | Ustala hasło administratora bazy i bieżący obraz API przed what-if/deploy |

## Zasoby i nazwy

| Zasób | Nazwa | Uwagi |
|---|---|---|
| Log Analytics | `log-most-prod` | PerGB2018, 30 dni, limit `logAnalyticsDailyQuotaGb` (domyślnie 0,1 GB/dzień) |
| Środowisko Container Apps | `cae-most-prod` | Tylko Consumption (bez profili), logi → Log Analytics |
| Managed identity | `id-most-api` | Key Vault Secrets User, Storage Blob Data Contributor (kontener `pg-backups`) |
| Container App | `ca-most-api` | `minReplicas: 0`, `maxReplicas: 1`, 0,25 vCPU / 0,5 GiB |
| PostgreSQL Flexible Server | `psql-most-<sufiks>` | Login `mostadmin`, PITR 7 dni, bez HA i geo-redundancji, auto-grow wyłączony |
| Key Vault | `kv-most-<sufiks>` | 21 znaków (limit 24) |
| Konto Storage | `stmost<sufiks>` | 19 znaków (limit 24, tylko małe litery i cyfry), bez kluczy współdzielonych |
| Static Web App | `swa-most-panel` | Bez wdrażania kodu (003c) |

`<sufiks>` = `uniqueString(resourceGroup().id)` — 13 znaków, stały dla tej grupy zasobów.

Outputy wdrożenia: `containerAppFqdn`, `keyVaultName`, `keyVaultUri`, `postgresServerFqdn`,
`staticWebAppDefaultHostname`, `storageAccountName` (workflow wypisuje je w podsumowaniu joba).

Poza Bicepem (ręcznie, raz): grupa zasobów, rejestracja dostawców zasobów, budżet kosztów, aplikacja
w Entra ID z federated credential i rolami — zob. `docs/deploy.md`.

## Jak to działa w workflow

1. **validate** — `az bicep build` + `az bicep lint`, potem `az deployment group what-if`; wynik trafia
   do podsumowania joba.
2. **deploy** — `az deployment group create` z tymi samymi parametrami, outputy w podsumowaniu.

Oba joby używają environmentu `production`, bo federated credential w Entra ID ufa tylko podmiotowi
`repo:Grzes88/MOST:environment:production` (job bez environmentu nie dostałby tokenu do what-if). Skutek:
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

### Obraz API nie jest nadpisywany

Obraz ustawia od 003c wdrożenie aplikacji (`az containerapp update --image …`). Żeby ponowne uruchomienie
`infra.yml` nie cofnęło go do obrazu zastępczego, skrypt odczytuje obraz bieżącej rewizji
(`properties.template.containers[0].image` przez `az resource show`) i przekazuje go jako `containerImage`.
Gdy Container App jeszcze nie istnieje, używany jest domyślny `mcr.microsoft.com/k8se/quickstart:latest`.

Pozostałe ustawienia kontenera (port, zmienne środowiskowe, zasoby, skalowanie) należą do Bicepa:
każde wdrożenie infra ustawia je według parametrów. Zmieniamy je więc w `main.prod.bicepparam`
(003b), a nie przez `az containerapp update --set-env-vars`, bo kolejne uruchomienie `infra.yml` by je usunęło.

### Connection string i użytkownik bazy

Sekret `ConnectionStrings--Default` (w .NET: `ConnectionStrings:Default`) ma postać
`Host=<fqdn>;Port=5432;Database=most;Username=mostadmin;Password=…;SSL Mode=Require`.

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
`az bicep build-params` lokalnie zadziała tylko z ustawionymi (dowolnymi) wartościami.
