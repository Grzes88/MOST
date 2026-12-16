# Wdrożenie na Azure — kroki ręczne

Instrukcja do specyfikacji [003](specs/003-wdrozenie-azure.md). Opisuje jednorazowe kroki, których nie robi Bicep,
oraz pierwsze uruchomienie infrastruktury (003a) i aplikacji (003c), przepływ wydania, a od 003d także domeny,
zmianę hasła operatora, kopie logiczne bazy i próbę odtworzenia, a od 005b konto na zdjęcia. Szczegóły infrastruktury
i workflowu wdrożenia: [`infra/README.md`](../infra/README.md).

Polecenia są dla PowerShella z zainstalowanym Azure CLI (`az`). Wykonuje je właściciel subskrypcji, lokalnie.

> **Sekrety i identyfikatory** (hasła, klucze, id subskrypcji i tenanta) wpisujesz wyłącznie lokalnie w terminalu
> albo w ustawieniach GitHuba/Azure. Nigdy do repozytorium, plików w repo ani do czatu.

Kolejność:

1. [Logowanie i rejestracja dostawców zasobów](#1-logowanie-i-rejestracja-dostawców-zasobów)
2. [Grupa zasobów `rg-most-prod`](#2-grupa-zasobów-rg-most-prod)
3. [Aplikacja w Entra ID dla GitHuba (OIDC)](#3-aplikacja-w-entra-id-dla-githuba-oidc)
4. [Role aplikacji](#4-role-aplikacji)
5. [Environment `production`, zmienne i sekrety w GitHubie](#5-environment-production-zmienne-i-sekrety-w-githubie)
6. [Uruchomienie `infra.yml`](#6-uruchomienie-infrayml)
7. [Pozostałe sekrety w Key Vault](#7-pozostałe-sekrety-w-key-vault)
8. [Pierwsze wdrożenie aplikacji (003c)](#8-pierwsze-wdrożenie-aplikacji-003c)
9. [Wydanie: `develop` → `release/vX.Y.Z` → `master`](#9-wydanie-develop--releasevxyz--master)
10. [Szacunek kosztów](#10-szacunek-kosztów)
11. [Domeny i DNS (003d)](#11-domeny-i-dns-003d)
12. [Pierwsze wydanie `v0.3.0`](#12-pierwsze-wydanie-v030)
13. [Sprawdzenie, zmiana hasła operatora, usunięcie sekretów Bootstrap](#13-sprawdzenie-zmiana-hasła-operatora-usunięcie-sekretów-bootstrap)
14. [Kopie logiczne bazy](#14-kopie-logiczne-bazy)
15. [Próba odtworzenia](#15-próba-odtworzenia)
16. [Media: pierwsze wdrożenie ze zdjęciami (005b)](#16-media-pierwsze-wdrożenie-ze-zdjęciami-005b)
17. [Delivery API: sprawdzenie po wdrożeniu v0.5.0 (005d)](#17-delivery-api-sprawdzenie-po-wdrożeniu-v050-005d)
18. [Blog: zadania w tle, klucz budowania i token GitHuba (006b)](#18-blog-zadania-w-tle-klucz-budowania-i-token-githuba-006b)
19. [Blog: hosting, sekrety i domena (006d)](#19-blog-hosting-sekrety-i-domena-006d)

Od 003d kolejność kroków ręcznych przy pierwszym wydaniu: **DNS (11) → zmienna `API_BASE_URL` i wydanie (12) →
sprawdzenie, hasło operatora, sekrety Bootstrap (13) → kopia (14) → próba odtworzenia (15)**.

Budżet kosztów (5 USD/mies., alerty 50% / 100% / prognoza 100%) jest już ustawiony ręcznie i nie jest częścią Bicepa.

## 1. Logowanie i rejestracja dostawców zasobów

Pracuj w katalogu domowym: PowerShell uruchomiony jako administrator startuje w `C:\Windows\System32`, gdzie
zwykły użytkownik nie ma prawa zapisu (krok 3 zapisuje plik tymczasowy).

```powershell
Set-Location $HOME
az login
az account show --query '{name:name, subscription:id, tenant:tenantId}' --output table
```

Jeśli aktywna jest inna subskrypcja niż „Azure subscription 1”: `az account set --subscription '<nazwa>'`.
Identyfikatory bierzemy z bieżącego logowania (nie przepisujemy ich ręcznie):

```powershell
$tenantId = az account show --query tenantId --output tsv
$subscriptionId = az account show --query id --output tsv
```

Service principal GitHuba ma role tylko na grupie zasobów, więc nie może sam rejestrować dostawców — robimy to raz.
Bez `--wait` (rejestracja trwa kilka minut na dostawcę, a `--wait` blokuje terminal po kolei na każdym):

```powershell
'Microsoft.App', 'Microsoft.OperationalInsights', 'Microsoft.DBforPostgreSQL', 'Microsoft.KeyVault',
'Microsoft.Storage', 'Microsoft.Web', 'Microsoft.ManagedIdentity' |
    ForEach-Object { az provider register --namespace $_ }
```

Sprawdzenie — powtarzaj, aż wszystkie mają `Registered` (zwykle kilka minut):

```powershell
az provider list --query "[?contains(['Microsoft.App','Microsoft.OperationalInsights','Microsoft.DBforPostgreSQL','Microsoft.KeyVault','Microsoft.Storage','Microsoft.Web','Microsoft.ManagedIdentity'], namespace)].{ns:namespace, state:registrationState}" --output table
```

## 2. Grupa zasobów `rg-most-prod`

```powershell
az group create --name rg-most-prod --location polandcentral --tags workload=most environment=prod
```

## 3. Aplikacja w Entra ID dla GitHuba (OIDC)

Aplikacja bez hasła ani certyfikatu — GitHub loguje się tokenem OIDC, któremu Entra ID ufa dzięki federated credential.

```powershell
$appId = az ad app create --display-name 'github-most-infra' --query appId --output tsv
$spId = az ad sp create --id $appId --query id --output tsv
```

Jeśli aplikacja i service principal już istnieją (ponowne wykonanie kroku, nowy terminal):

```powershell
$appId = az ad app list --display-name 'github-most-infra' --query '[0].appId' --output tsv
$spId = az ad sp show --id $appId --query id --output tsv
```

**Podmiot (`subject`) tokenu GitHuba.** GitHub wysyła teraz podmiot z niezmiennymi identyfikatorami właściciela
i repozytorium (odporny na zmianę nazwy konta lub repo):

```
repo:Grzes88@98987181/MOST@1477041256:environment:production
```

Starsze repozytoria i dokumentacja używają formatu z samymi nazwami: `repo:Grzes88/MOST:environment:production`.
Federated credential musi mieć **dokładnie** ten podmiot, który przysyła GitHub, dlatego mamy dwa — po jednym na format
(Entra ID pozwala na 20 na aplikację, a nadmiarowy nie szkodzi). Dokładną wartość widać w logu kroku
**Azure login** workflowa (`subject claim`); przy błędzie `AADSTS700213` porównaj ją z listą
`az ad app federated-credential list --id $appId --query '[].subject'`.

```powershell
function Add-FederatedCredential([string]$Name, [string]$Subject) {
    @{
        name = $Name
        issuer = 'https://token.actions.githubusercontent.com'
        subject = $Subject
        description = 'GitHub Actions jobs in the production environment of Grzes88/MOST'
        audiences = @('api://AzureADTokenExchange')
    } | ConvertTo-Json | Out-File -Encoding ascii federated-credential.json
    az ad app federated-credential create --id $appId --parameters federated-credential.json
    Remove-Item federated-credential.json
}

Add-FederatedCredential 'github-environment-production' 'repo:Grzes88/MOST:environment:production'
Add-FederatedCredential 'github-environment-production-ids' 'repo:Grzes88@98987181/MOST@1477041256:environment:production'
```

Plik tymczasowy powstaje w bieżącym katalogu — stąd `Set-Location $HOME` w kroku 1.

`$appId` (client id) i `$spId` (object id service principal) są potrzebne w krokach 4 i 5 — nie zamykaj terminala.

## 4. Role aplikacji

Prawa do zmian tylko na `rg-most-prod`, na subskrypcji wyłącznie odczyt:

- **Contributor** na `rg-most-prod` — tworzenie i zmiana zasobów,
- **Role Based Access Control Administrator** na `rg-most-prod` — przypisania ról w Bicepie (Key Vault Secrets
  User / Officer, Storage Blob Data Contributor),
- **Reader** na subskrypcji — odczyt statusów operacji asynchronicznych. Niektórzy dostawcy zasobów zapisują je
  na poziomie subskrypcji, a nie grupy zasobów, np. Static Web Apps przy dodawaniu domeny:
  `/subscriptions/…/providers/Microsoft.Web/locations/eastus2/staticSitesOperationStatuses/…`
  (akcja `Microsoft.Web/locations/staticSitesOperationStatuses/read`). Bez tej roli Azure Resource Manager nie może
  odczytać wyniku operacji i wdrożenie czeka godzinami (wydanie `v0.3.0`: 3 h 27 min), choć sama domena się dodaje.
  Reader niczego nie zmienia i nie czyta sekretów (ani sekretów Key Vault, ani kluczy kont Storage — to akcje
  `listKeys`/`dataActions`, których Reader nie ma).

```powershell
$rgId = az group show --name rg-most-prod --query id --output tsv
$subscriptionScope = "/subscriptions/$subscriptionId"   # $subscriptionId z kroku 1
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal `
    --role 'Contributor' --scope $rgId
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal `
    --role 'Role Based Access Control Administrator' --scope $rgId
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal `
    --role 'Reader' --scope $subscriptionScope
```

Sprawdzenie — trzy role, dwie na `rg-most-prod` i Reader na subskrypcji (`--all` pokazuje przypisania na każdym
poziomie, nie tylko na bieżącej subskrypcji):

```powershell
az role assignment list --assignee $spId --all --query '[].{role:roleDefinitionName, scope:scope}' --output table
```

Opcjonalne utwardzenie: w portalu (grupa zasobów → Access control (IAM) → przypisanie roli RBAC Administrator →
*Conditions*) można ograniczyć przypisywane role do trzech używanych przez Bicep: Key Vault Secrets User,
Key Vault Secrets Officer, Storage Blob Data Contributor.

## 5. Environment `production`, zmienne i sekrety w GitHubie

W repozytorium: **Settings → Environments → New environment** → `production`:

- **Required reviewers**: Grzegorz,
- **Deployment branches**: `develop` i `master` (workflow uruchamiamy z `develop`, od 003c także z `master`;
  po pierwszym wdrożeniu aplikacji zostaje sam `master` — krok 8.6).

W tym environmencie dodaj dwie **Environment variables** (identyfikatory aplikacji, nie hasła):

| Zmienna | Wartość |
|---|---|
| `AZURE_CLIENT_ID` | `$appId` z kroku 3 |
| `DEPLOYER_PRINCIPAL_ID` | `$spId` z kroku 3 (object id service principal; parametr Bicepa `deployerPrincipalId`) |

i dwa **Environment secrets**:

| Sekret | Wartość |
|---|---|
| `AZURE_TENANT_ID` | id tenanta |
| `AZURE_SUBSCRIPTION_ID` | id subskrypcji |

Z GitHub CLI (`gh`; `$tenantId` i `$subscriptionId` z kroku 1):

```powershell
gh variable set AZURE_CLIENT_ID --env production --repo Grzes88/MOST --body $appId
gh variable set DEPLOYER_PRINCIPAL_ID --env production --repo Grzes88/MOST --body $spId
gh secret set AZURE_TENANT_ID --env production --repo Grzes88/MOST --body $tenantId
gh secret set AZURE_SUBSCRIPTION_ID --env production --repo Grzes88/MOST --body $subscriptionId
```

**Id subskrypcji i tenanta przechowujemy wyłącznie jako sekrety.** Repozytorium jest publiczne, więc logi Actions
też. Sekrety GitHub maskuje wszędzie, także w nagłówku pierwszego kroku joba, który wypisuje swoje zmienne
środowiskowe, zanim zadziała `::add-mask::`. Workflowy czytają najpierw sekret (`secrets.X || vars.X`); zmienna
o tej samej nazwie byłaby nieużywana, a widoczna w ustawieniach i — gdyby sekret zniknął — w logu. Dodatkowo
workflowy maskują oba id (`::add-mask::`) w pierwszym kroku każdego joba z logowaniem do Azure, a w podsumowaniach
zamieniają je na `<subscription>` / `<tenant>` (`infra/scripts/redact-azure-ids.sh`).

Jeśli wcześniej (według starszej wersji tej instrukcji) zapisałeś je także jako zmienne — najpierw upewnij się, że
sekrety istnieją, potem usuń zmienne:

```powershell
gh secret list --env production --repo Grzes88/MOST
gh variable delete AZURE_SUBSCRIPTION_ID --env production --repo Grzes88/MOST
gh variable delete AZURE_TENANT_ID --env production --repo Grzes88/MOST
gh variable list --env production --repo Grzes88/MOST
```

`gh secret list` musi pokazać `AZURE_SUBSCRIPTION_ID` i `AZURE_TENANT_ID`, a `gh variable list` — już ich nie
pokazywać (zostają `AZURE_CLIENT_ID`, `DEPLOYER_PRINCIPAL_ID` i od kroku 8.1 `API_BASE_URL`).

## 6. Uruchomienie `infra.yml`

Workflow jest dostępny po scaleniu 003a do `develop`.

> **Po scaleniu 003b pierwsze wdrożenie robi `deploy.yml` (krok 8), nie `infra.yml`.** Bicep ustawia teraz port
> 8080, sondy `/health/*` i referencje do sekretów Key Vault; z obrazem zastępczym nowa rewizja byłaby niezdrowa.
> `deploy.yml` stosuje ten sam Bicep i od razu podmienia obraz. `infra.yml` uruchamiaj potem tylko przy zmianach
> samej infrastruktury. Przed pierwszym wdrożeniem po 003b muszą istnieć wszystkie sekrety z kroku 7.

1. **Actions → Infra → Run workflow** (gałąź `develop`) albo `gh workflow run infra.yml --ref develop --repo Grzes88/MOST`.
2. Zatwierdź job **Validate (what-if)** — tylko odczyt; przy pierwszym uruchomieniu what-if pokazuje same zasoby do utworzenia (`+ Create`).
3. Przejrzyj wynik what-if w podsumowaniu joba.
4. Zatwierdź job **Deploy**. Pierwsze wdrożenie trwa ok. 10–15 minut (najdłużej PostgreSQL).
5. Sprawdź outputy w podsumowaniu joba:
   - `containerAppFqdn` — `https://<fqdn>` pokazuje stronę obrazu zastępczego,
   - `keyVaultName`, `keyVaultUri`, `migrationsJobName`, `postgresServerFqdn`, `staticWebAppDefaultHostname`, `storageAccountName`.

**„Re-run jobs” uruchamia ponownie ten sam, stary commit** (ten, z którego wystartował pierwotny przebieg). Po zmianach
w repozytorium zawsze uruchamiaj **nowy** przebieg (**Run workflow** / `gh workflow run`), inaczej wdrożysz poprzednią
wersję Bicepa.

Kontrola z terminala:

```powershell
az resource list --resource-group rg-most-prod --query '[].{name:name, type:type, location:location}' --output table
```

Kolejne uruchomienia są bezpieczne: hasło bazy jest czytane z Key Vault, a obrazy API i joba migracji — z bieżących zasobów.

Typowe problemy:

- `PrincipalNotFound` przy przypisaniu roli w pierwszym wdrożeniu — świeża managed identity nie zdążyła się zreplikować; uruchom workflow ponownie.
- Konflikt nazwy Key Vault po usunięciu i ponownym utworzeniu grupy zasobów — vault jest w soft delete (purge protection),
  odzyskaj go: `az keyvault recover --name <kv-most-…>`, potem uruchom workflow.
- `RequestDisallowedByAzure` dla Static Web App — region `westeurope` odrzuca nowe subskrypcje; SWA jest w `eastus2`
  (parametr `staticWebAppLocation`; zasób jest globalny, region to tylko metadane).
- `AADSTS700213` (brak pasującego federated credential) — porównaj `subject claim` z logu kroku **Azure login**
  z podmiotami z kroku 3.

## 7. Pozostałe sekrety w Key Vault

Bicep tworzy tylko `postgres-admin-password` i `ConnectionStrings--Default`. Pozostałe sekrety dodajesz ręcznie.
Od 003b Container App ma do nich **referencje Key Vault** (mapowanie nazw: `infra/README.md`, „Sekrety”), więc
**muszą istnieć przed pierwszym uruchomieniem `infra.yml` po 003b** — referencja do brakującego sekretu kończy się
błędem rewizji. Wymagane: `Jwt--SigningKey`, `MediatR--LicenseKey` oraz — dopóki `bootstrapOperatorEnabled = true`
w `infra/main.prod.bicepparam` — `Bootstrap--Operator--Email`, `Bootstrap--Operator--DisplayName`,
`Bootstrap--Operator--Password`.

Key Vault używa RBAC, więc najpierw nadaj sobie rolę na tym jednym vaulcie:

```powershell
$kv = Read-Host 'Key Vault name (output keyVaultName)'
$me = az ad signed-in-user show --query id --output tsv
$kvId = az keyvault show --name $kv --query id --output tsv
az role assignment create --assignee-object-id $me --assignee-principal-type User `
    --role 'Key Vault Secrets Officer' --scope $kvId
```

Rola działa po kilku minutach. Wartości wpisujesz **lokalnie**, w ukrytym polu — nie trafiają do historii poleceń,
repozytorium ani czatu:

```powershell
function Set-VaultSecret([string]$Name) {
    $secure = Read-Host -AsSecureString "Value for $Name"
    $plain = [Net.NetworkCredential]::new('', $secure).Password
    az keyvault secret set --vault-name $kv --name $Name --value $plain --output none
    Remove-Variable plain, secure
}

Set-VaultSecret 'MediatR--LicenseKey'
Set-VaultSecret 'Bootstrap--Operator--Email'
Set-VaultSecret 'Bootstrap--Operator--DisplayName'
Set-VaultSecret 'Bootstrap--Operator--Password'
```

Klucz JWT (co najmniej 32 znaki) najlepiej wygenerować, a nie wymyślać:

```powershell
$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
az keyvault secret set --vault-name $kv --name 'Jwt--SigningKey' --value ([Convert]::ToBase64String($bytes)) --output none
Remove-Variable bytes
```

Uwagi:

- `--` w nazwie sekretu to `:` w konfiguracji .NET (`Jwt--SigningKey` → `Jwt:SigningKey`).
- W Windows PowerShell 5.1 unikaj cudzysłowu `"` w wartościach (przekazywanie argumentów do `az` go psuje).
- Bez licencji MediatR sekret i tak musi istnieć — wpisz wartość zastępczą (np. `none`) i po pierwszym starcie sprawdź
  w logach, że jest tylko ostrzeżenie o licencji (pusty klucz daje ostrzeżenie; wartości zastępczej nie sprawdzaliśmy).
- Sekrety `Bootstrap--Operator--*` usuwamy po pierwszym logowaniu operatora i zmianie hasła (003d), w kolejności:
  `bootstrapOperatorEnabled = false` w `infra/main.prod.bicepparam` → wdrożenie (`deploy.yml` albo `infra.yml`) →
  usunięcie sekretów z Key Vault. Odwrotna kolejność zostawiłaby referencje do nieistniejących sekretów.
  Od 003d parametr ma już wartość `false` — wydanie `v0.3.0` usuwa referencje, a sekrety kasujesz w kroku 13.3.

## 8. Pierwsze wdrożenie aplikacji (003c)

Wdrożenie aplikacji robi workflow [`deploy.yml`](../.github/workflows/deploy.yml): testy → obrazy w GHCR →
Bicep → migracje → nowy obraz API z testem dymnym → panel. Szczegóły kolejności i wycofania: `infra/README.md`,
„Wdrożenie aplikacji (`deploy.yml`)”. Warunki wstępne: kroki 1–7 (infrastruktura z 003a i wszystkie sekrety w Key Vault).

### 8.1. Zmienna `API_BASE_URL`

Adres API wkompilowywany w panel (`NUXT_PUBLIC_API_BASE` przy `npm run generate`) i jedyny adres, z którym panel może się łączyć (CSP
`connect-src`). Do czasu domeny (003d) — domyślny adres Container App; w 003d zmieniamy na `https://api.goodpages.eu`
(krok 12.1).

```powershell
$fqdn = az containerapp show --name ca-most-api --resource-group rg-most-prod --query properties.configuration.ingress.fqdn --output tsv
gh variable set API_BASE_URL --env production --repo Grzes88/MOST --body "https://$fqdn"
```

(Albo w GitHubie: **Settings → Environments → production → Environment variables**.) Bez tej zmiennej job
**Deploy panel** kończy się błędem.

### 8.2. Uruchomienie z `develop`

Po scaleniu 003c do `develop`:

```powershell
gh workflow run deploy.yml --ref develop --repo Grzes88/MOST
```

(Albo **Actions → Deploy → Run workflow**, gałąź `develop`.) Joby **Test** i **Images** idą bez zatwierdzenia.
Zatwierdzenia environmentu `production` wymagają dwa joby: **Deploy API**, a po nim **Deploy panel** (każdy job
z environmentem z recenzentem czeka osobno).

### 8.3. Widoczność pakietów GHCR — przy pierwszym wdrożeniu

Pierwszy push tworzy pakiety `most-api` i `most-migrate` jako **prywatne**, a Container Apps pobiera obrazy bez
poświadczeń (`infra/README.md`, „Obrazy (GHCR)”). Zmiany widoczności nie da się zrobić z workflowa
(`GITHUB_TOKEN` nie ma do tego uprawnień), więc robisz ją ręcznie, **raz na pakiet**:

1. Po zakończeniu joba **Images** (zanim zatwierdzisz **Deploy API**) otwórz
   `https://github.com/users/Grzes88/packages/container/package/most-api`.
2. **Package settings → Danger Zone → Change visibility → Public**, potwierdź nazwą pakietu.
3. To samo dla `https://github.com/users/Grzes88/packages/container/package/most-migrate`.
4. Dopiero teraz zatwierdź **Deploy API**.

Jeśli zatwierdzisz wcześniej, job migracji nie pobierze obrazu (wykonanie `Failed`) i workflow zatrzyma się przed
zmianą obrazu API. Wtedy zmień widoczność i uruchom **nowy** przebieg (**Run workflow** / `gh workflow run`, nie
„Re-run” — zob. krok 6).

### 8.4. Sprawdzenie

- Podsumowanie przebiegu (**Summary**): sha, obrazy, wynik migracji, rewizja API, wynik testów dymnych, adresy API
  i panelu, log joba migracji (rozwijany).
- API:

  ```powershell
  Invoke-WebRequest "https://$fqdn/health/ready" | Select-Object StatusCode, Content
  ```

- Wykonania joba migracji: `az containerapp job execution list --name caj-most-migrate --resource-group rg-most-prod --output table`;
  log w podsumowaniu przebiegu albo w portalu (Log Analytics `log-most-prod` → Logs):

  ```kusto
  ContainerAppConsoleLogs_CL
  | where ContainerGroupName_s startswith 'caj-most-migrate'
  | project TimeGenerated, ContainerGroupName_s, Log_s
  | order by TimeGenerated desc
  ```

- Operator utworzony przy pierwszym starcie API (`Bootstrap:Operator:*`) — w logach API komunikat
  „Bootstrap operator … created”:

  ```kusto
  ContainerAppConsoleLogs_CL
  | where ContainerAppName_s == 'ca-most-api' and Log_s has 'Bootstrap operator'
  | project TimeGenerated, Log_s
  ```

  Logi trafiają do Log Analytics z kilkuminutowym opóźnieniem.

### 8.5. Pierwsze logowanie operatora (przez API)

Pełny przepływ w panelu (odświeżanie sesji) **nie zadziała przed 003d**: ciasteczko refresh ma `SameSite=Strict`,
a `*.azurestaticapps.net` i `*.azurecontainerapps.io` to różne „site”, więc przeglądarka nie wyśle ciasteczka
do API (spec 003, „Domena a ciasteczko refresh”). Do czasu domen logowanie sprawdzamy samym API:

```powershell
$api = "https://$fqdn"
$cred = Get-Credential -Message 'Operator: e-mail and password'
$body = @{ email = $cred.UserName; password = $cred.GetNetworkCredential().Password } | ConvertTo-Json
$token = (Invoke-RestMethod -Method Post -Uri "$api/api/account/sign-in" -ContentType 'application/json' -Body $body).accessToken
Invoke-RestMethod -Uri "$api/api/account/me" -Headers @{ Authorization = "Bearer $token" }
Remove-Variable cred, body, token
```

Zmiana hasła operatora i usunięcie sekretów `Bootstrap--Operator--*` — krok 13 (003d).

### 8.6. Environment tylko dla `master`

Po udanym pierwszym wdrożeniu: **Settings → Environments → production → Deployment branches and tags** — zostaw
**tylko** `master`. Od tej chwili wdrożenia (i `infra.yml`, który używa tego samego environmentu) uruchamiasz
wyłącznie z `master`: automatycznie po scaleniu wydania albo `gh workflow run <plik> --ref master`.

## 9. Wydanie: `develop` → `release/vX.Y.Z` → `master`

1. Zadania trafiają do `develop` przez PR (`AGENTS.md`, „Gałęzie, commity i pull requesty”).
2. Wydanie: gałąź `release/vX.Y.Z` od `origin/develop` (na commicie z zielonym CI), push, PR `release/vX.Y.Z` →
   `master`. Ruleset obejmuje też `release/**` i `master`: PR wymaga checków **Backend (.NET)**,
   **Admin panel (Vue)** i **Agent rules**, a utworzenie gałęzi `release/**` wymaga, żeby jej commit już je przeszedł (dlatego tip
   `develop` po zielonym CI). Bezpośrednie pushe do `release/*` są zablokowane — poprawki do wydania idą PR-em.
   Gałęzi `release/*` nie da się usunąć (reguła `deletion`) i zostają jako historia wydań.
3. **Scalenie do `master` samo uruchamia `deploy.yml`** — testy i obrazy od razu, wdrożenie po zatwierdzeniu
   **Deploy API** i **Deploy panel** w environmencie `production`.
4. **Tag wydania tworzysz ręcznie, po udanym wdrożeniu** — wtedy tag oznacza to, co naprawdę działa na produkcji.
   Workflow go nie tworzy: `deploy.yml` ma tylko `contents: read` (minimalne uprawnienia), a nieudane wdrożenie nie
   powinno zostawiać tagu. Polecenie (tag + GitHub Release z listą zmian, na sha wdrożonego commita):

   ```powershell
   $sha = gh api repos/Grzes88/MOST/commits/master --jq .sha
   gh release create vX.Y.Z --repo Grzes88/MOST --target $sha --title 'vX.Y.Z' --generate-notes
   ```

   Wdrażamy zawsze po sha (`ghcr.io/grzes88/most-api:<sha>`); etykieta `org.opencontainers.image.version`
   pochodzi z `git describe --tags --always` w chwili budowania obrazu — tag dodany po scaleniu nie trafi do
   etykiety tego wdrożenia (zobaczysz sam sha albo np. `v0.3.0-12-g<sha>` przy kolejnym wydaniu).
5. **Sposób scalania (decyzja).** PR-y do `develop` i `release/**` — tylko **Squash and merge**; PR
   `release/vX.Y.Z` → `master` — **Create a merge commit** (osobne rulesety „develop-release” i „Master”, tytuł
   merge commitu = tytuł PR, np. `chore(release): v0.4.0`). Merge commit zapisuje obu rodziców, więc `master`
   zawiera historię `develop`, a baza scalenia przesuwa się z każdym wydaniem: PR następnego wydania pokazuje tylko
   nowe zmiany, bez konfliktów w liniach zmienionych w poprzednim wydaniu. Tak scalono już `v0.3.0`.
6. **`master` → `develop` po wydaniu nie scalamy.** `master` dostaje tylko merge commit, którego treść jest już
   w `develop`; scalenie zwrotne nic by nie wniosło. Zasada: **`develop` zawiera wszystko, co jest w `master`**.
   Dlatego hotfix: `hotfix/<opis>` → PR do `master` (merge commit, wdrożenie jak wyżej), a **ta sama zmiana**
   osobnym PR `fix/<opis>` → `develop` (np. `git cherry-pick`, squash), zanim powstanie następne wydanie.

## 10. Szacunek kosztów

Szacunki orientacyjne (ceny USD, region Poland Central) — do porównania z kosztem pierwszego miesiąca (kryterium 7).

| Zasób | Darmowe | Płatne | Spodziewany koszt |
|---|---|---|---|
| Container Apps (Consumption, 0–1 replik) | Stały limit miesięczny: 180 000 vCPU-s, 360 000 GiB-s, 2 mln żądań | Powyżej limitu | 0 |
| Środowisko Container Apps (Consumption) | Bez opłaty stałej | — | 0 |
| PostgreSQL Flexible B1ms, 32 GB | 12 mies. (do ok. XI 2027): 750 h B1ms, 32 GB danych, 32 GB kopii | Po 12 mies.: compute B1ms + 32 GB storage (ok. 15–20 USD/mies.) | 0 w pierwszym roku |
| Log Analytics | Pierwsze 5 GB/mies. na konto rozliczeniowe | Ok. 2,3–2,8 USD/GB powyżej | 0 — limit 0,1 GB/dzień to maks. ok. 3 GB/mies. |
| Key Vault (Standard) | — | 0,03 USD / 10 000 operacji | Grosze |
| Storage (Standard_LRS, kopie logiczne) | — | Ok. 0,02 USD/GB/mies. + operacje | Grosze (dumpy małej bazy, 12 tygodni) |
| Storage (Standard_LRS Hot, media, 005b) | — | Ok. 0,02 USD/GB/mies. + operacje | Grosze (krok 16.4) |
| Job kopii `caj-most-backup` (raz w tygodniu, kilka minut, 0,25 vCPU) | W stałym limicie Container Apps | — | 0 |
| Certyfikaty zarządzane (Container Apps, Static Web Apps) | Bez opłat | — | 0 |
| Próba odtworzenia PITR (drugi serwer B1ms na 1–2 h, krok 15.1) | Liczy się do tych samych 750 h B1ms | Po 12 mies.: stawka godzinowa B1ms | ~0 — o ile serwer testowy zostanie usunięty |
| Static Web Apps (Free) | Plan Free | — | 0 |
| Managed identity | Bez opłat | — | 0 |
| Ruch wychodzący | Pierwsze 100 GB/mies. | Powyżej | 0 |

Razem na start: poniżej 1 USD/mies. (praktycznie Key Vault i Storage). Ryzyka kosztowe: wyłączenie limitu
Log Analytics, `minReplicas: 1` (opłata za bezczynne repliki), koniec darmowych kwot PostgreSQL — przegląd
kosztów przed XI 2027.

## 11. Domeny i DNS (003d)

`api.goodpages.eu` → Container App `ca-most-api`, `panel.goodpages.eu` → Static Web App `swa-most-panel`. Domeny
i certyfikaty zakłada Bicep (parametry `apiCustomDomain`, `panelCustomDomain` w `infra/main.prod.bicepparam`;
szczegóły: `infra/README.md`, „Własne domeny”). Azure sprawdza rekordy DNS **w chwili wdrożenia**, dlatego rekordy
muszą istnieć i być widoczne, **zanim** wdrożysz wydanie z domenami (krok 12).

Domena główna `goodpages.eu` jest poza zakresem 003 (strona o usłudze — przed spec 008).

### 11.1. Odczyt wartości

Container App i Static Web App istnieją od 003a/003c, więc wartości są dostępne przed wdrożeniem 003d:

```powershell
$fqdn = az containerapp show --name ca-most-api --resource-group rg-most-prod --query properties.configuration.ingress.fqdn --output tsv
$verificationId = az containerapp show --name ca-most-api --resource-group rg-most-prod --query properties.customDomainVerificationId --output tsv
$swaHost = az staticwebapp show --name swa-most-panel --resource-group rg-most-prod --query defaultHostname --output tsv
"CNAME  api        -> $fqdn"
"TXT    asuid.api  -> $verificationId"
"CNAME  panel      -> $swaHost"
```

Te same wartości wypisuje każde wdrożenie Bicepa (outputy `containerAppFqdn`, `customDomainVerificationId`,
`staticWebAppDefaultHostname`). `customDomainVerificationId` nie jest sekretem, ale nie wpisujemy go do repo
(zmienia się razem z subskrypcją).

### 11.2. Rekordy u rejestratora (Spaceship)

**Spaceship → Domains → `goodpages.eu` → DNS** (domena musi używać serwerów nazw Spaceship, ustawienie domyślne) →
**Add record**. W polu *Host* wpisujesz samą subdomenę (bez `.goodpages.eu`):

| Typ | Host | Wartość | TTL |
|---|---|---|---|
| `CNAME` | `api` | `$fqdn` (np. `ca-most-api.<…>.polandcentral.azurecontainerapps.io`) | 5 min |
| `TXT` | `asuid.api` | `$verificationId` | 5 min |
| `CNAME` | `panel` | `$swaHost` (np. `<…>.azurestaticapps.net`) | 5 min |

- Krótki TTL (5 min) na czas konfiguracji — pomyłkę poprawisz szybko. Po udanym wydaniu można go podnieść (np. 1 h).
- `TXT asuid.api` dowodzi Container Apps, że domena jest nasza; `CNAME panel` wystarcza Static Web Apps
  (walidacja `cname-delegation`).
- Jeśli kiedyś dodasz rekordy `CAA`, muszą zezwalać na `digicert.com` (wystawca certyfikatów zarządzanych obu usług).
- **Opcjonalnie** — domena główna: w Spaceship przekierowanie URL (*URL Redirect*) `goodpages.eu` →
  `https://panel.goodpages.eu` (301). Przekierowanie po HTTPS zależy od tego, czy Spaceship wystawia certyfikat
  dla przekierowania; po HTTP działa zawsze.

### 11.3. Sprawdzenie

Przez publiczny resolver (pomija pamięć podręczną systemu):

```powershell
Resolve-DnsName api.goodpages.eu -Type CNAME -Server 1.1.1.1 -DnsOnly
Resolve-DnsName asuid.api.goodpages.eu -Type TXT -Server 1.1.1.1 -DnsOnly
Resolve-DnsName panel.goodpages.eu -Type CNAME -Server 1.1.1.1 -DnsOnly
```

`NameHost` rekordów `CNAME` musi być równy `$fqdn` i `$swaHost`, a `Strings` rekordu `TXT` — `$verificationId`.
Zwykle widać je po kilku minutach. Dopiero potem krok 12.

## 12. Pierwsze wydanie `v0.3.0`

Pierwsze wydanie przez `master` (environment `production` przyjmuje już tylko `master`, krok 8.6). Wchodzą w nie
domeny, CORS tylko dla `https://panel.goodpages.eu`, zmiana hasła (`POST /api/account/password`), wyłączenie
sekretów startowych operatora i job kopii.

### 12.1. Zmienna `API_BASE_URL`

Panel i jego CSP budują się z tej zmiennej (krok 8.1), więc zmieniasz ją **przed** scaleniem wydania:

```powershell
gh variable set API_BASE_URL --env production --repo Grzes88/MOST --body 'https://api.goodpages.eu'
```

Od tego wydania panel na domyślnym hoście SWA nie zaloguje się (CORS przyjmuje tylko `https://panel.goodpages.eu`,
a ciasteczko `SameSite=Strict` i tak tam nie działało) — używamy wyłącznie `https://panel.goodpages.eu`.

### 12.2. Gałąź wydania i PR

```powershell
git fetch origin
git switch -c release/v0.3.0 origin/develop
git push -u origin release/v0.3.0
gh pr create --repo Grzes88/MOST --base master --head release/v0.3.0 --title 'chore(release): v0.3.0' --body 'Wydanie v0.3.0: spec 003 (003a–003d).'
```

Zasady gałęzi wydania, tagu i braku scalania `master` → `develop`: krok 9.

### 12.3. Scalenie i wdrożenie

1. Poczekaj na checki PR (**Backend (.NET)**, **Admin panel (Vue)**), scal przez **Create a merge commit** (krok 9, pkt 5).
2. `deploy.yml` startuje sam (push do `master`). Joby **Test** i **Images** idą bez zatwierdzenia.
3. **Po jobie Images, przed zatwierdzeniem Deploy API**: ustaw widoczność nowego pakietu `most-backup` na
   **Public** (krok 14.1) — jak przy `most-api` i `most-migrate` w kroku 8.3.
4. Zatwierdź **Deploy API**. Bicep przy pierwszym wdrożeniu z domeną robi trzy fazy (domena bez certyfikatu →
   certyfikat zarządzany → powiązanie `SniEnabled`); wystawienie certyfikatu trwa zwykle kilka minut, więc
   krok **Apply Bicep** jest dłuższy niż zwykle. Potem migracje i obraz API jak dotąd.
5. Zatwierdź **Deploy panel**.
6. Po udanym wdrożeniu — tag i GitHub Release (krok 9, pkt 4):

   ```powershell
   $sha = gh api repos/Grzes88/MOST/commits/master --jq .sha
   gh release create v0.3.0 --repo Grzes88/MOST --target $sha --title 'v0.3.0' --generate-notes
   ```

Typowe problemy w **Apply Bicep**:

- błąd walidacji domeny (`InvalidCustomHostNameValidation`, brak rekordu `asuid`/`CNAME`) — rekordy z kroku 11
  jeszcze niewidoczne; sprawdź 11.3 i uruchom **nowy** przebieg: `gh workflow run deploy.yml --ref master`
  (nie „Re-run”, krok 6). Ponowienie jest bezpieczne: jeśli certyfikat zdążył powstać, kolejne wdrożenie od razu go
  powiąże, a jeśli nie — trzy fazy powtórzą się;
- Static Web App: `CNAME` dla `panel` nie wskazuje na `$swaHost` — jw.;
- **wdrożenie wisi godzinami na domenie Static Web App** (operacja `Microsoft.Web/staticSites/customDomains`
  w stanie `Running`, domena w portalu już dodana), a w końcu błąd `AuthorizationFailed` dla
  `Microsoft.Web/locations/staticSitesOperationStatuses/read` — brak roli **Reader na subskrypcji** (krok 4).
  Od tej wersji krok kończy się po 45 min (`infra/scripts/deploy-bicep.sh`) i wypisuje operacje, które się nie
  zakończyły. Dodaj rolę, sprawdź listę ról (krok 4), poczekaj, aż poprzednie wdrożenie się skończy
  (`az deployment group list --resource-group rg-most-prod --query "[?properties.provisioningState=='Running'].name"`),
  i uruchom **nowy** przebieg;
- `AADSTS700024: Client assertion is not within its valid time range` po ok. godzinie — logowanie OIDC wygasło
  w trakcie długiego wdrożenia. Od tej wersji `deploy-bicep.sh` odświeża logowanie co 4 min; jeśli błąd wraca,
  sprawdź, czy job ma `id-token: write` i czy krok dostaje `AZURE_CLIENT_ID` (infra/README.md, „Lekcje z v0.3.0”).

## 13. Sprawdzenie, zmiana hasła operatora, usunięcie sekretów Bootstrap

### 13.1. Sprawdzenie

Jeśli **Deploy API** nie skończył się sukcesem (np. **Apply Bicep** przerwany po 45 min albo
`AADSTS700024`) — najpierw „Typowe problemy” w kroku 12.3 (rola Reader na subskrypcji, krok 4).

```powershell
Invoke-WebRequest https://api.goodpages.eu/health/ready | Select-Object StatusCode, Content
```

`200` i `Healthy` (certyfikat jest poprawny, inaczej polecenie kończy się błędem TLS). W przeglądarce:

1. `https://panel.goodpages.eu` → logowanie operatora,
2. **odświeżenie strony (F5)** — sesja wraca bez ponownego logowania (ciasteczko refresh `api.goodpages.eu`,
   `SameSite=Strict`, jest teraz wysyłane: `panel.` i `api.` to ten sam „site”); w DevTools → Application →
   Cookies ciasteczko `most_refresh_token` ma host `api.goodpages.eu`, bez `Domain`, `SameSite=Strict`,
3. przełącznik przestrzeni i Centrum operatora,
4. **wylogowanie** → po F5 strona logowania.

Odświeżenie po wygaśnięciu access tokenu (60 min, kryterium 3 spec 003) — zostaw kartę otwartą ponad godzinę
i wykonaj dowolną akcję.

### 13.2. Zmiana hasła operatora

Operator ma hasło z sekretu `Bootstrap--Operator--Password`. Zmieniasz je w panelu (menu użytkownika →
„Zmień hasło”, od spec 004) albo przez API, jak niżej. Nowe hasło: co najmniej 8 znaków, mała i wielka litera, cyfra, znak specjalny,
inne niż obecne. Zapisz je od razu w menedżerze haseł.

```powershell
$api = 'https://api.goodpages.eu'
$cred = Get-Credential -Message 'Operator: e-mail and CURRENT password'
$current = $cred.GetNetworkCredential().Password
$signIn = @{ email = $cred.UserName; password = $current } | ConvertTo-Json
$token = (Invoke-RestMethod -Method Post -Uri "$api/api/account/sign-in" -ContentType 'application/json' `
    -Body $signIn -SessionVariable session).accessToken

$new1 = [Net.NetworkCredential]::new('', (Read-Host -AsSecureString 'New password')).Password
$new2 = [Net.NetworkCredential]::new('', (Read-Host -AsSecureString 'New password (again)')).Password
if ($new1 -cne $new2) { Write-Error 'The passwords differ.' }
else {
    $change = @{ currentPassword = $current; newPassword = $new1 } | ConvertTo-Json
    try {
        Invoke-RestMethod -Method Post -Uri "$api/api/account/password" -ContentType 'application/json' `
            -Body $change -Headers @{ Authorization = "Bearer $token" } -WebSession $session | Out-Null
        'Password changed.'
    }
    catch { $_.ErrorDetails.Message }
}
Remove-Variable cred, current, signIn, token, session, new1, new2, change -ErrorAction SilentlyContinue
```

- Błąd jest zwracany z kodem i tłumaczeniem, np. `identity.current_password_invalid` (złe obecne hasło),
  `identity.password_invalid` (polityka haseł), `identity.new_password_same_as_current`.
- Złe obecne hasło liczy się do blokady konta jak nieudane logowanie (5 prób → 15 min); limit 10 żądań/min na IP.
- Po zmianie **wszystkie inne sesje** operatora (np. otwarty panel w przeglądarce) kończą się przy najbliższym
  odświeżeniu tokenu; wydane już access tokeny działają do wygaśnięcia (do 60 min — znane ograniczenie).

Sprawdzenie: wyloguj się w panelu i zaloguj **nowym** hasłem; stare hasło daje „Nieprawidłowy e-mail lub hasło”.

### 13.3. Usunięcie sekretów `Bootstrap--Operator--*`

Wydanie `v0.3.0` wdrożyło `bootstrapOperatorEnabled = false`, więc Container App nie ma już referencji do tych
sekretów. Sprawdź (na liście nie może być `bootstrap-operator-*`):

```powershell
az containerapp show --name ca-most-api --resource-group rg-most-prod --query 'properties.configuration.secrets[].name' --output tsv
```

Usunięcie (rola *Key Vault Secrets Officer* z kroku 7):

```powershell
$kv = az keyvault list --resource-group rg-most-prod --query "[?starts_with(name, 'kv-most-')].name | [0]" --output tsv
'Bootstrap--Operator--Email', 'Bootstrap--Operator--DisplayName', 'Bootstrap--Operator--Password' |
    ForEach-Object { az keyvault secret delete --vault-name $kv --name $_ --output none }
az keyvault secret list --vault-name $kv --query '[].name' --output tsv
az keyvault secret list-deleted --vault-name $kv --query '[].{name:name, deleted:deletedDate, purge:scheduledPurgeDate}' --output table
```

**Co znaczy soft delete + purge protection.** `az keyvault secret delete` nie kasuje sekretu od razu: trafia on
do stanu *usunięty* na **90 dni** (`softDeleteRetentionInDays`), niewidoczny dla aplikacji i zwykłych odczytów,
ale możliwy do przywrócenia (`az keyvault secret recover --vault-name $kv --name <nazwa>`). **Purge protection**
oznacza, że w tym czasie nikt — także właściciel subskrypcji — nie może go trwale usunąć (`purge` jest
odrzucane); Azure wyczyści go sam po `scheduledPurgeDate`. Skutki: stare hasło startowe fizycznie istnieje jeszcze
90 dni (dlatego najpierw zmiana hasła w 13.2 — po niej jest bezużyteczne), a nazwy tych sekretów nie da się
ponownie użyć, dopóki sekret nie zostanie odzyskany albo wyczyszczony.

Bicep nie odtworzy tych sekretów i nie odwołuje się już do nich — ponowne włączenie `bootstrapOperatorEnabled`
wymagałoby wcześniejszego `recover` albo nowych wartości.

## 14. Kopie logiczne bazy

Job `caj-most-backup` (`infra/README.md`, „Kopie logiczne”) co tydzień w nocy z niedzieli na poniedziałek
(poniedziałek 02:00 UTC = 03:00 zimą / 04:00 latem czasu PL) robi `pg_dump -Fc` bazy `most` i zapisuje
`most-<UTC>.dump` w kontenerze `pg-backups` konta `stmost<sufiks>`. Pliki starsze niż 84 dni usuwa reguła
cyklu życia. Uzupełnia to automatyczne kopie PITR serwera (7 dni).

### 14.1. Widoczność pakietu `most-backup` — przy pierwszym wydaniu

Jak w kroku 8.3: po jobie **Images** (zanim zatwierdzisz **Deploy API**) otwórz
`https://github.com/users/Grzes88/packages/container/package/most-backup` → **Package settings → Danger Zone →
Change visibility → Public**. Bez tego job nie pobierze obrazu (wykonanie `Failed`).

### 14.2. Uruchomienie ręczne i wynik

```powershell
az containerapp job start --name caj-most-backup --resource-group rg-most-prod
az containerapp job execution list --name caj-most-backup --resource-group rg-most-prod `
    --query '[].{name:name, status:properties.status, start:properties.startTime, end:properties.endTime}' --output table
```

`Succeeded` po ok. minucie. Log wykonania (Log Analytics `log-most-prod` → Logs, kilka minut opóźnienia) —
ostatnia linia to `Uploaded most-<UTC>.dump (<bajty> bytes) …`:

```kusto
ContainerAppConsoleLogs_CL
| where ContainerGroupName_s startswith 'caj-most-backup'
| project TimeGenerated, ContainerGroupName_s, Log_s
| order by TimeGenerated desc
```

### 14.3. Lista plików w Storage

Konto przyjmuje tylko Entra ID (bez kluczy), więc potrzebujesz roli z dostępem do danych. Rola tylko do odczytu,
tylko na kontener `pg-backups` (raz; działa po kilku minutach):

```powershell
$st = az storage account list --resource-group rg-most-prod --query "[?starts_with(name, 'stmost')].name | [0]" --output tsv
$stId = az storage account show --name $st --resource-group rg-most-prod --query id --output tsv
$me = az ad signed-in-user show --query id --output tsv
az role assignment create --assignee-object-id $me --assignee-principal-type User `
    --role 'Storage Blob Data Reader' --scope "$stId/blobServices/default/containers/pg-backups"

az storage blob list --account-name $st --container-name pg-backups --auth-mode login `
    --query '[].{name:name, bytes:properties.contentLength, created:properties.creationTime}' --output table
```

Kontrola co tydzień (np. we wtorek): nowy plik z poniedziałku i wykonanie `Succeeded`. Porażka joba nie wysyła
dziś alertu — do rozważenia alert na metrykę wykonań joba.

## 15. Próba odtworzenia

Wykonuje Grzegorz, raz po pierwszym wydaniu (kryterium 6 spec 003), potem np. raz na kwartał. Wynik wpisz
w tabeli na końcu (15.3).

### 15.1. PITR do nowego serwera

Przywrócenie stanu sprzed godziny do **nowego** serwera `psql-most-restore-test` (serwer produkcyjny nie jest
zmieniany). Trwa zwykle 10–20 minut.

```powershell
$source = az postgres flexible-server list --resource-group rg-most-prod --query "[?starts_with(name, 'psql-most-') && name != 'psql-most-restore-test'].name | [0]" --output tsv
$restoreTime = (Get-Date).ToUniversalTime().AddHours(-1).ToString('yyyy-MM-ddTHH:mm:ssZ')
az postgres flexible-server restore --resource-group rg-most-prod --name psql-most-restore-test `
    --source-server $source --restore-time $restoreTime
```

Serwer przywrócony ma tego samego administratora (`mostadmin`) i hasło co źródło w chwili `$restoreTime`
(sekret `postgres-admin-password`). Dostęp z Twojego komputera — reguła zapory tylko dla Twojego IP
(`api.ipify.org` zwraca publiczny adres, nic nie wysyłamy):

```powershell
$myIp = Invoke-RestMethod https://api.ipify.org
az postgres flexible-server firewall-rule create --resource-group rg-most-prod --name psql-most-restore-test `
    --rule-name restore-test-client --start-ip-address $myIp --end-ip-address $myIp
```

Liczby wierszy w kilku tabelach — na serwerze testowym i dla porównania na produkcji (produkcja może mieć nowsze
dane z ostatniej godziny). `psql` 17 z obrazu Dockera, hasło w zmiennej środowiskowej (nie w poleceniu); do
produkcji też potrzebna reguła zapory dla Twojego IP — dodaj ją tylko na czas sprawdzenia albo porównaj z danymi
z panelu:

```powershell
$kv = az keyvault list --resource-group rg-most-prod --query "[?starts_with(name, 'kv-most-')].name | [0]" --output tsv
$env:PGPASSWORD = az keyvault secret show --vault-name $kv --name postgres-admin-password --query value --output tsv
$restoreHost = az postgres flexible-server show --resource-group rg-most-prod --name psql-most-restore-test --query fullyQualifiedDomainName --output tsv
$counts = "select 'identity.users' as t, count(*) from identity.users " +
    "union all select 'identity.refresh_tokens', count(*) from identity.refresh_tokens " +
    "union all select 'workspaces.workspaces', count(*) from workspaces.workspaces " +
    "union all select 'workspaces.workspace_memberships', count(*) from workspaces.workspace_memberships " +
    "union all select 'workspaces.role_permissions', count(*) from workspaces.role_permissions"
docker run --rm -e PGPASSWORD postgres:17-alpine psql "host=$restoreHost dbname=most user=mostadmin sslmode=require" -c $counts
Remove-Item Env:PGPASSWORD
```

**Usunięcie serwera testowego — koniecznie tego samego dnia** (drugi serwer zużywa darmowe godziny B1ms,
a po 12 miesiącach kosztuje):

```powershell
az postgres flexible-server delete --resource-group rg-most-prod --name psql-most-restore-test --yes
az postgres flexible-server list --resource-group rg-most-prod --query '[].name' --output tsv
```

Bicep nie wie o serwerze testowym (wdrożenia są przyrostowe), więc nie trzeba niczego zmieniać w `infra/`.

### 15.2. Kopia logiczna do lokalnego PostgreSQL

Najnowszy plik z `pg-backups` (rola z kroku 14.3) → `pg_restore` do osobnej bazy w kontenerze z
`docker-compose.yml` (PostgreSQL 17, jak produkcja). Plik zawiera dane osobowe (e-maile, skróty haseł) — trzymaj go
tylko na czas próby i usuń na końcu.

```powershell
$st = az storage account list --resource-group rg-most-prod --query "[?starts_with(name, 'stmost')].name | [0]" --output tsv
$latest = az storage blob list --account-name $st --container-name pg-backups --auth-mode login `
    --query 'sort_by(@, &properties.creationTime)[-1].name' --output tsv
$dump = Join-Path $HOME $latest
az storage blob download --account-name $st --container-name pg-backups --name $latest --file $dump --auth-mode login --output none

# W katalogu repozytorium:
docker compose up -d postgres
docker cp $dump most-postgres:/tmp/most.dump
docker exec most-postgres createdb -U most most_restore
docker exec most-postgres pg_restore -U most -d most_restore --no-owner --no-privileges /tmp/most.dump
docker exec most-postgres psql -U most -d most_restore -c "select count(*) as users from identity.users"
docker exec most-postgres psql -U most -d most_restore -c "select count(*) as workspaces from workspaces.workspaces"
docker exec most-postgres psql -U most -d most_restore -c "select count(*) as memberships from workspaces.workspace_memberships"
```

`--no-owner --no-privileges`: role z Azure (`mostadmin`, `azure_pg_admin`) nie istnieją lokalnie; obiekty dostają
właściciela `most`. Ostrzeżenia o rozszerzeniach dostępnych tylko w Azure można pominąć, jeśli tabele i dane są.

Sprzątanie:

```powershell
docker exec most-postgres dropdb -U most most_restore
docker exec most-postgres rm /tmp/most.dump
Remove-Item $dump
```

### 15.3. Dziennik prób

| Data | Próba | Wynik | Uwagi |
|---|---|---|---|
| | PITR → `psql-most-restore-test` | | |
| | Kopia logiczna → lokalny PostgreSQL | | |

## 16. Media: pierwsze wdrożenie ze zdjęciami (005b)

Od 005b Bicep tworzy osobne konto `stmedia<sufiks>` z publicznym (tylko odczyt pojedynczych plików) kontenerem
`media` i daje tożsamości `id-most-api` rolę *Storage Blob Data Contributor* na tym koncie
(`infra/README.md`, „Media”). Przed wdrożeniem nic nie robisz ręcznie: konto powstaje w kroku **Apply Bicep**
joba **Deploy API**, a job **Deploy panel** odczytuje jego adres do CSP (`img-src`). Po pierwszym wdrożeniu z 005b
(wydanie `v0.5.0` albo `workflow_dispatch` z `develop`) sprawdź poniższe.

### 16.1. Konto, kontener i rola

```powershell
$media = az storage account list --resource-group rg-most-prod --query "[?starts_with(name, 'stmedia')].name | [0]" --output tsv
az storage account show --name $media --resource-group rg-most-prod `
    --query '{publicBlob:allowBlobPublicAccess, sharedKey:allowSharedKeyAccess, tls:minimumTlsVersion, httpsOnly:enableHttpsTrafficOnly, tier:accessTier}' --output table
az storage container-rm show --storage-account $media --resource-group rg-most-prod --name media --query publicAccess --output tsv

$mediaId = az storage account show --name $media --resource-group rg-most-prod --query id --output tsv
$apiPrincipal = az identity show --name id-most-api --resource-group rg-most-prod --query principalId --output tsv
az role assignment list --assignee $apiPrincipal --scope $mediaId --query '[].roleDefinitionName' --output tsv

# Konto kopii bazy bez zmian: nadal bez dostępu publicznego.
az storage account list --resource-group rg-most-prod --query "[?starts_with(name, 'stmost')].allowBlobPublicAccess | [0]" --output tsv

az containerapp show --name ca-most-api --resource-group rg-most-prod `
    --query "properties.template.containers[0].env[?starts_with(name, 'Media__')].{name:name, value:value}" --output table
```

Oczekiwane: `publicBlob` `True`, `sharedKey` `False`, `TLS1_2`, `httpsOnly` `True`, `Hot`; kontener `Blob`
(nie `Container`); rola `Storage Blob Data Contributor`; konto `stmost…` — `false`; cztery zmienne `Media__*`
(adres konta `stmedia…`, kontener `media`, client id tożsamości). W jobie **Deploy panel** krok **Get media origin**
kończy się sukcesem.

### 16.2. Wgranie zdjęcia przez API

Token jak w kroku 8.5 (adres `https://api.goodpages.eu`), id przestrzeni z `GET api/account/me`. Windows
PowerShell 5.1 nie ma `Invoke-RestMethod -Form`, więc `curl.exe` (jest w Windows):

```powershell
$api = 'https://api.goodpages.eu'
$ws = '<id przestrzeni>'
$upload = curl.exe --silent --show-error -X POST "$api/api/workspaces/$ws/media" `
    -H "Authorization: Bearer $token" -F 'file=@C:\Users\<ty>\Pictures\test.jpg' -F 'altText=Zdjecie testowe' | ConvertFrom-Json
$upload.variants | Format-Table width, height, url
```

Oczekiwane: odpowiedź z `id` i 1–3 wariantami pod adresami
`https://stmedia<sufiks>.blob.core.windows.net/media/<id przestrzeni>/<id zdjęcia>/<szerokość>.webp`. Najlepszy test
to zdjęcie z telefonu z lokalizacją: po wgraniu nie może mieć EXIF (16.3, punkt 4).

### 16.3. Plik otwiera się w przeglądarce, kontenera nie da się listować

1. Otwórz w przeglądarce (bez logowania) adres jednego z wariantów — wyświetla się zdjęcie, poprawnie obrócone.
2. Nagłówki pliku — `image/webp` i `public, max-age=31536000, immutable`:

   ```powershell
   (Invoke-WebRequest -Method Head -Uri $upload.variants[0].url -UseBasicParsing).Headers |
       Select-Object 'Content-Type', 'Cache-Control'
   ```
3. Listowanie kontenera musi się **nie** udać (kod `403` albo `404`, nie `200` z listą plików):

   ```powershell
   curl.exe --silent --output NUL --write-out '%{http_code}' "https://$media.blob.core.windows.net/media?restype=container&comp=list"
   ```
4. Brak metadanych — wariant nie zawiera tekstu `Exif` (wynik `False`):

   ```powershell
   Invoke-WebRequest -Uri $upload.variants[-1].url -OutFile "$env:TEMP\variant.webp" -UseBasicParsing
   Select-String -Path "$env:TEMP\variant.webp" -Pattern 'Exif' -SimpleMatch -Quiet
   ```
5. Sprzątanie — usunięcie zdjęcia (204) usuwa też pliki; adres wariantu zwraca potem `404`:

   ```powershell
   Invoke-RestMethod -Method Delete -Uri "$api/api/workspaces/$ws/media/$($upload.id)" -Headers @{ Authorization = "Bearer $token" }
   Remove-Variable token
   ```

Miniatury w panelu dochodzą w 005c; wtedy konsola przeglądarki nie może pokazywać naruszeń CSP `img-src`.

### 16.4. Szacunek kosztu mediów

Na zdjęcie zapisujemy 1–3 warianty WebP, łącznie zwykle 150–600 KB (oryginału nie przechowujemy). Ceny orientacyjne
(USD, Standard_LRS, Hot, Poland Central):

| Pozycja | Założenie | Koszt |
|---|---|---|
| Przechowywanie (ok. 0,02 USD/GB/mies.) | 1 000 zdjęć ≈ 0,5 GB | ok. 0,01 USD/mies. |
| Zapis (ok. 0,05 USD / 10 000 operacji) | 3 zapisy na zdjęcie, 1 000 zdjęć | ok. 0,02 USD jednorazowo |
| Odczyt (ok. 0,004 USD / 10 000 operacji) | 100 000 pobrań plików/mies. | ok. 0,04 USD/mies. |
| Ruch wychodzący | 100 000 × ok. 100 KB ≈ 10 GB/mies. | 0 (pierwsze 100 GB/mies. bez opłat) |

Razem: poniżej 0,10 USD/mies. przy obecnej skali. Ryzyko kosztowe to ruch wychodzący powyżej 100 GB/mies.
(popularny blog) — wtedy CDN z własną domeną `media.goodpages.eu` (spec 005, „później”). Przeglądarki trzymają
pliki do roku (`immutable`), więc powracający czytelnicy nie generują kolejnych odczytów.

## 17. Delivery API: sprawdzenie po wdrożeniu v0.5.0 (005d)

Delivery API (`docs/api/delivery.md`) nie wymaga żadnych zmian w infrastrukturze. Limit 120 żądań/min na IP to
wartość domyślna, więc Bicep jej nie ustawia. Inny limit można wpisać zmienną `RateLimiting__Delivery__PermitLimit`
w Container App. Po wdrożeniu wydania `v0.5.0` sprawdź poniższe w Windows PowerShell 5.1.

### 17.1. Przepis z panelu widoczny publicznie

1. W panelu (`https://panel.goodpages.eu`) w przestrzeni `rondelek` dodaj przepis, uzupełnij go (opis, kategoria,
   porcje, składnik, krok, zdjęcie z tekstem alternatywnym) i **Opublikuj**. Zapisz jego slug, np. `zurek-na-zakwasie`.
2. Dodaj drugi przepis i zostaw go jako **szkic**, np. `szkic-testowy`.
3. Bez logowania (Delivery API jest publiczne):

   ```powershell
   $delivery = 'https://api.goodpages.eu/api/delivery/rondelek'
   $recipe = Invoke-WebRequest -Uri "$delivery/recipes/zurek-na-zakwasie" -UseBasicParsing
   $recipe.StatusCode
   $recipe.Headers['Cache-Control']
   $recipe.Headers['ETag']
   $json = $recipe.Content | ConvertFrom-Json
   $json.title
   $json.times.totalTime
   $json.ingredients | Format-Table key, quantity, unit, name, group, text
   $json.image.variants | Format-Table width, url
   ```

   Oczekiwane: `200`, `public, max-age=60`, `ETag` w cudzysłowie, tytuł przepisu, czas w formacie `PT…`, składniki
   z kluczami i tekstem, 1–3 warianty zdjęcia. W treści nie ma pól `version` ani `createdBy`:

   ```powershell
   $recipe.Content -match '"version"|"createdBy"'
   ```

   Oczekiwane: `False`.

### 17.2. Szkic i nieznana przestrzeń dają ten sam 404, ETag daje 304

`Invoke-WebRequest` w PowerShell 5.1 rzuca wyjątek dla 304 i 404, dlatego status jest odczytywany z wyjątku:

```powershell
function Get-DeliveryStatus([string]$Uri, [hashtable]$Headers = @{}) {
    try { (Invoke-WebRequest -Uri $Uri -Headers $Headers -UseBasicParsing -MaximumRedirection 0).StatusCode }
    catch { [int]$_.Exception.Response.StatusCode }
}

Get-DeliveryStatus "$delivery/recipes/szkic-testowy"
Get-DeliveryStatus 'https://api.goodpages.eu/api/delivery/nie-ma-takiej-przestrzeni/recipes/zurek-na-zakwasie'
Get-DeliveryStatus "$delivery/recipes/zurek-na-zakwasie" @{ 'If-None-Match' = $recipe.Headers['ETag'] }
Get-DeliveryStatus "$delivery/categories?type=Recipe"
```

Oczekiwane: `404`, `404`, `304`, `200`. Treść obu 404 jest taka sama (`content.delivery_not_found`,
„Nie znaleziono strony.”).

### 17.3. Sprzątanie

W panelu usuń szkic testowy. Opublikowany przepis wycofaj albo zostaw, jeśli ma zostać na blogu.

## 18. Blog: zadania w tle, klucz budowania i token GitHuba (006b)

Od 006b API ma zadania w tle (Hangfire) i dwa nowe sekrety. Bez sekretów API działa jak wcześniej: Delivery ma
tylko limit na IP, a zmiany w treści niczego nie przebudowują (wyzwalacz nic nie robi).

### 18.1. Hangfire w bazie aplikacji

- Hangfire trzyma kolejkę w tej samej bazie PostgreSQL, w osobnym schemacie **`hangfire`**. Tworzy go sam przy
  starcie API (`PrepareSchemaIfNecessary`), tak jak potrzebuje, i aktualizuje przy nowszej wersji paczki.
- Uprawnienia: API łączy się tym samym sekretem `ConnectionStrings--Default` (użytkownik administratora serwera)
  co zadanie migracji, więc może utworzyć schemat. Gdy API dostanie osobnego użytkownika bez prawa `CREATE`
  (issue #53), schemat trzeba założyć wcześniej albo nadać temu użytkownikowi `CREATE` na bazie — inaczej Hangfire
  nie wystartuje, a przebudowy nie będą wysyłane.
- Bez panelu (dashboardu): nie jest mapowany pod żadnym adresem. Stan zadań da się sprawdzić zapytaniem do tabel
  `hangfire.job` i `hangfire.state`.
- Obciążenie bazy B1ms: 2 wątki robocze, odpytywanie co 15 s (`BackgroundJobs__WorkerCount`,
  `BackgroundJobs__PollInterval`; domyślne wartości są w kodzie, Bicep ich nie ustawia).
- **Łączenie przebudów:** zmiany jednej przestrzeni w ciągu 2 minut dają jedną przebudowę. Pierwsza zmiana planuje
  zadanie za 2 minuty; kolejne go nie dublują, dopóki czeka. Zadanie wysyła `workflow_dispatch` dla `blog.yml` na
  `master` z wejściem `workspace` (slug), ponawiane do 3 razy przy błędzie GitHuba innym niż 401/403.
- **Skalowanie do zera:** replika żyje jeszcze ok. 5 minut po ostatnim żądaniu, więc zaplanowane zadanie zwykle
  wykona się na tej samej replice. Jeśli replika zgaśnie wcześniej, zadanie czeka w bazie i wykona się po następnym
  starcie; dodatkowo `blog.yml` ma przebudowę według harmonogramu (19.6).

### 18.2. Token GitHuba `SiteRebuild--GitHubToken`

GitHub → **Settings → Developer settings → Personal access tokens → Fine-grained tokens → Generate new token**:

| Pole | Wartość |
|---|---|
| Resource owner | `Grzes88` |
| Expiration | konkretna data (np. 90 dni) — zapisz w kalendarzu przypomnienie o wymianie |
| Repository access | **Only select repositories** → `Grzes88/MOST` |
| Permissions → Repository | **Actions: Read and write**; nic więcej (`Metadata: Read` GitHub dodaje sam) |

Token kopiujesz raz, prosto do Key Vault (funkcja `Set-VaultSecret` z kroku 7), bez wklejania go gdziekolwiek
indziej:

```powershell
Set-VaultSecret 'SiteRebuild--GitHubToken'
```

API nigdy nie zapisuje tokenu w logach ani odpowiedziach. Gdy GitHub odrzuci token (401/403 — wygasł, został
cofnięty albo nie ma `Actions: write`), w logach jest błąd `GitHub refused the site rebuild of …` i przebudowa nie
jest ponawiana. Wymiana: nowy token → `Set-VaultSecret` → restart rewizji (`az containerapp revision restart`) →
usunięcie starego tokenu w GitHubie.

### 18.3. Klucz budowania `Delivery--BuildKey`

Klucz daje budowaniu bloga osobny limit Delivery (1200 żądań/min zamiast 120/min na IP); nie daje dostępu do
żadnych dodatkowych danych. Co najmniej 32 znaki, najlepiej wygenerowany:

```powershell
$bytes = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
$buildKey = [Convert]::ToBase64String($bytes)
az keyvault secret set --vault-name $kv --name 'Delivery--BuildKey' --value $buildKey --output none
```

Ta sama wartość trafia do sekretu environmentu GitHuba `blog-production`, z którego korzysta `blog.yml` jako
`MOST_BUILD_KEY`. Wpisz ją przez `gh secret set` z `$buildKey` (19.2, punkt 3), a potem usuń zmienne:

```powershell
Remove-Variable bytes, buildKey
```

Zły albo brakujący klucz daje odpowiedź taką samą jak bez klucza (limit na IP). Klucza nie ma w logach API.

### 18.4. Włączenie

Przy pierwszym uruchomieniu bloga robisz to razem z domeną, w kolejności z kroku 19.

1. Oba sekrety istnieją w Key Vault (18.2, 18.3).
2. W `infra/main.prod.bicepparam` ustaw `blogSecretsEnabled = true` (PR jak każda zmiana), potem wdrożenie
   (`deploy.yml` albo `infra.yml`). Kolejność ma znaczenie: referencja do brakującego sekretu kończy się błędem
   rewizji.
3. Sprawdzenie: zapisz ustawienia bloga w panelu, po ok. 2 minutach w logach API powinien być wpis
   `Site rebuild of <slug> started (blog.yml on master).`, a w zakładce Actions repozytorium — uruchomienie
   `blog.yml`.

Wyłączenie: `blogSecretsEnabled = false` → wdrożenie → dopiero wtedy usunięcie sekretów z Key Vault.

## 19. Blog: hosting, sekrety i domena (006d)

Blogi są w `infra/blogs.json` (jeden wpis = jedna Static Web App Free i jedna przestrzeń). Bicep tworzy z niego zasoby,
a workflow `blog.yml` buduje i wdraża strony. Szczegóły: [`infra/README.md`](../infra/README.md), „Blogi”.

Sekrety i domena wymagają zasobu, który najpierw musi powstać, dlatego uruchomienie zajmuje **dwa wydania**.
Environment `production` przez cały czas dopuszcza **tylko `master`** (krok 8.6):

| Krok | Co | Stan `infra/` |
|---|---|---|
| 19.1 | Wydanie **v0.6.1**: Infra tworzy Static Web App, potem wdrożenie API i panelu | `blogSecretsEnabled = false`, `customDomainEnabled: false` |
| 19.2 | DNS, Key Vault, token GitHuba, environment `blog-production` | bez zmian |
| 19.3 | PR włączający: `blogSecretsEnabled = true`, `customDomainEnabled: true` | zmiana w `develop` |
| 19.4 | Wydanie **v0.6.2**: API dostaje sekrety, Static Web App domenę | włączone |
| 19.5 | Domena w Centrum operatora, pierwsza budowa, sprawdzenie | — |

Do 19.4 blog się nie buduje: uruchomienia z harmonogramu pomijają blogi z `customDomainEnabled: false`, a API bez
sekretów nie wysyła `workflow_dispatch`.

### 19.1. Wydanie v0.6.1

Wydanie jak w kroku 9, z jedną różnicą: `what-if` pokazuje tylko `infra.yml`, więc uruchamiasz go **przed** wdrożeniem
aplikacji. `infra.yml` i `deploy.yml` mają wspólną kolejkę (`deploy-production`), a scalenie do `master` samo startuje
`deploy.yml`, dlatego:

1. Scal PR `release/v0.6.1` → `master`.
2. **Nie zatwierdzaj** `deploy.yml`, tylko go anuluj. Przed zatwierdzeniem niczego nie zmienił na produkcji:

   ```powershell
   gh run list --workflow deploy.yml --branch master --limit 1 --repo Grzes88/MOST
   gh run cancel <id> --repo Grzes88/MOST
   ```

3. Uruchom Infra i zatwierdź **Validate (what-if)**:

   ```powershell
   gh workflow run infra.yml --ref master --repo Grzes88/MOST
   ```

4. W podsumowaniu `what-if` jedynym **nowym** zasobem (`+`) ma być `swa-most-blog-rondelek`. Nic nie może być usuwane
   (`-`). Gdy widzisz coś innego, nie zatwierdzaj **Deploy**.
5. Zatwierdź **Deploy**. Output `blogStaticWebApps` zawiera `defaultHostname` bloga, czyli cel rekordu `CNAME`.
6. Wdróż aplikację i zatwierdź **Deploy API** oraz **Deploy panel**:

   ```powershell
   gh workflow run deploy.yml --ref master --repo Grzes88/MOST
   ```

7. Tag i GitHub Release `v0.6.1` (krok 9, punkt 4).

### 19.2. DNS i sekrety

Zmienna `$kv` i funkcja `Set-VaultSecret` — krok 7.

1. **Spaceship** — odczytaj host i dodaj rekord (pola jak w 11.2):

   ```powershell
   $blogHost = az staticwebapp show --name swa-most-blog-rondelek --resource-group rg-most-prod --query defaultHostname --output tsv
   $blogHost
   ```

   | Typ | Host | Wartość | TTL |
   |---|---|---|---|
   | `CNAME` | `rondelek` | `$blogHost` | 5 min |

   Sprawdzenie (`NameHost` = `$blogHost`):

   ```powershell
   Resolve-DnsName rondelek.goodpages.eu -Type CNAME -Server 1.1.1.1 -DnsOnly
   ```

2. **GitHub** — **Settings → Environments → New environment** → `blog-production`:
   - **bez** Required reviewers (inaczej każda publikacja przepisu czekałaby na kliknięcie);
   - **Deployment branches and tags**: `develop` i `master`. `develop` jest potrzebny, bo uruchomienia z harmonogramu
     idą z gałęzi domyślnej; kod i lista blogów i tak pochodzą zawsze z `master`.
3. **Key Vault i GitHub** — klucz budowania: wygeneruj i zapisz `Delivery--BuildKey` (18.3), a przed usunięciem zmiennych
   wpisz tę samą wartość do GitHuba:

   ```powershell
   gh secret set MOST_BUILD_KEY --env blog-production --repo Grzes88/MOST --body $buildKey
   ```

4. **GitHub i Key Vault** — token fine-grained zapisz jako `SiteRebuild--GitHubToken` (18.2). Przypomnienie o wymianie
   ustaw 2 tygodnie przed datą wygaśnięcia.
5. **GitHub** — token wdrożenia Static Web App:

   ```powershell
   $swaToken = az staticwebapp secrets list --name swa-most-blog-rondelek --resource-group rg-most-prod --query properties.apiKey --output tsv
   gh secret set SWA_TOKEN_RONDELEK --env blog-production --repo Grzes88/MOST --body $swaToken
   Remove-Variable swaToken
   ```

6. **GitHub** — zmienna z adresem zdjęć (trafia do CSP bloga; nie jest sekretem, ale nazwy konta nie trzymamy w repo):

   ```powershell
   $media = az storage account list --resource-group rg-most-prod --query "[?starts_with(name, 'stmedia')].primaryEndpoints.blob | [0]" --output tsv
   gh variable set MOST_MEDIA_ORIGIN --env blog-production --repo Grzes88/MOST --body $media.TrimEnd('/')
   ```

7. Kontrola samych nazw, bez wartości:

   ```powershell
   az keyvault secret list --vault-name $kv --query '[].name' --output tsv
   gh secret list --env blog-production --repo Grzes88/MOST
   gh variable list --env blog-production --repo Grzes88/MOST
   ```

   Key Vault: `Delivery--BuildKey`, `SiteRebuild--GitHubToken`. GitHub: sekrety `MOST_BUILD_KEY`, `SWA_TOKEN_RONDELEK`
   i zmienna `MOST_MEDIA_ORIGIN`.

### 19.3. PR włączający

Dopiero gdy 19.2 jest gotowe w całości. PR do `develop`:

- `infra/main.prod.bicepparam`: `blogSecretsEnabled = true`;
- `infra/blogs.json`: `"customDomainEnabled": true`.

Za wcześnie wdrożone kończą się błędem: brak sekretu w Key Vault psuje rewizję API, a brak `CNAME` — walidację domeny.

### 19.4. Wydanie v0.6.2

Zwykłe wydanie (krok 9): scalenie do `master` uruchamia `deploy.yml`, który stosuje Bicep (sekrety API, domena bloga,
certyfikat) i wdraża aplikację. Błędy domeny Static Web App — „Typowe problemy” w kroku 12.3.

### 19.5. Pierwsza budowa i sprawdzenie

1. **Centrum operatora** → przestrzeń → domena bloga `rondelek.goodpages.eu`. Bez niej blog nie ma `sitemap.xml` ani
   adresów kanonicznych.
2. **Panel** → „Ustawienia bloga”: nazwa, kolor, „O blogu”, polityka prywatności.
3. Pierwsza budowa:

   ```powershell
   gh workflow run blog.yml --ref master --repo Grzes88/MOST -f workspace=rondelek
   ```

4. Sprawdź:
   - `https://rondelek.goodpages.eu` otwiera się bez ostrzeżenia o certyfikacie, `/sitemap.xml` i `/robots.txt` działają;
   - kilka zapisów opublikowanego przepisu pod rząd: po ok. 2 minutach startuje `blog.yml`, najwyżej jedna budowa
     w toku i jedna oczekująca. Starsza oczekująca ma stan *Cancelled* — to poprawne, nowsza pobierze wszystkie zmiany;
   - przepis zaplanowany za ok. 20 minut pojawia się sam;
   - log `blog.yml` ma `***` zamiast klucza i tokenu.

### 19.6. Harmonogram i typowe problemy

- **Harmonogram:** co 15 minut `blog.yml` czyta `https://<domena>/build-info.json` i buduje blog, gdy minął
  `nextPublishAt`; raz w nocy (01:41 UTC) przebudowuje wszystkie. GitHub nie gwarantuje punktualności: przy dużym
  obciążeniu uruchomienie może się spóźnić albo wypaść, wtedy zadziała następne.
- **60 dni bez aktywności w publicznym repo:** GitHub wyłącza harmonogram. Włączenie: **Actions → Blog → Enable
  workflow**.
- **Nowa wersja szablonu** po wydaniu trafia na blog przy najbliższej budowie (najpóźniej w nocy); od razu — poleceniem
  z 19.5.
- **`Missing in the environment "blog-production"`** — brakuje sekretu albo zmiennej z 19.2.
- **`An image of the blog is not on the media origin`** — zła wartość `MOST_MEDIA_ORIGIN`.
- **`Delivery API: site answered 404`** — przestrzeń nie istnieje, jest zawieszona albo demonstracyjna.
- **Zmiana w panelu nie uruchamia budowy** — w logach API szukaj `GitHub refused the site rebuild` (token wygasł, 18.2).
- **Wymiana tokenu wdrożenia:** `az staticwebapp secrets reset-api-key --name <nazwa> --resource-group rg-most-prod`,
  potem punkt 5 z 19.2.

### 19.7. Kolejny blog i usuwanie

Kolejny blog: wpis w `infra/blogs.json` z `customDomainEnabled: false` i własnym `tokenSecret` (`SWA_TOKEN_…`), wydanie,
`CNAME` i token (19.2, punkty 1 i 5), potem `customDomainEnabled: true` i następne wydanie. Plan Free pozwala na
10 Static Web Apps w subskrypcji, razem z panelem.

Usuwanie: **najpierw rekord DNS, potem zasób**. `CNAME` wskazujący usuniętą Static Web App pozwala obcej osobie przejąć
subdomenę. Usunięcie wpisu z `infra/blogs.json` nie kasuje zasobu w Azure (wdrożenie jest przyrostowe).
