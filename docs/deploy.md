# Wdrożenie na Azure — kroki ręczne

Instrukcja do specyfikacji [003](specs/003-wdrozenie-azure.md). Opisuje jednorazowe kroki, których nie robi Bicep,
oraz pierwsze uruchomienie infrastruktury (003a) i aplikacji (003c), a także przepływ wydania. Szczegóły infrastruktury
i workflowu wdrożenia: [`infra/README.md`](../infra/README.md).

Polecenia są dla PowerShella z zainstalowanym Azure CLI (`az`). Wykonuje je właściciel subskrypcji, lokalnie.

> **Sekrety i identyfikatory** (hasła, klucze, id subskrypcji i tenanta) wpisujesz wyłącznie lokalnie w terminalu
> albo w ustawieniach GitHuba/Azure. Nigdy do repozytorium, plików w repo ani do czatu.

Kolejność:

1. [Logowanie i rejestracja dostawców zasobów](#1-logowanie-i-rejestracja-dostawców-zasobów)
2. [Grupa zasobów `rg-most-prod`](#2-grupa-zasobów-rg-most-prod)
3. [Aplikacja w Entra ID dla GitHuba (OIDC)](#3-aplikacja-w-entra-id-dla-githuba-oidc)
4. [Role aplikacji na grupie zasobów](#4-role-aplikacji-na-grupie-zasobów)
5. [Environment `production` i zmienne w GitHubie](#5-environment-production-i-zmienne-w-githubie)
6. [Uruchomienie `infra.yml`](#6-uruchomienie-infrayml)
7. [Pozostałe sekrety w Key Vault](#7-pozostałe-sekrety-w-key-vault)
8. [Pierwsze wdrożenie aplikacji (003c)](#8-pierwsze-wdrożenie-aplikacji-003c)
9. [Wydanie: `develop` → `release/vX.Y.Z` → `master`](#9-wydanie-develop--releasevxyz--master)
10. [Szacunek kosztów](#10-szacunek-kosztów)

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

## 4. Role aplikacji na grupie zasobów

Tylko na `rg-most-prod`, bez ról na poziomie subskrypcji:

- **Contributor** — tworzenie i zmiana zasobów,
- **Role Based Access Control Administrator** — przypisania ról w Bicepie (Key Vault Secrets User / Officer,
  Storage Blob Data Contributor).

```powershell
$rgId = az group show --name rg-most-prod --query id --output tsv
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal `
    --role 'Contributor' --scope $rgId
az role assignment create --assignee-object-id $spId --assignee-principal-type ServicePrincipal `
    --role 'Role Based Access Control Administrator' --scope $rgId
```

Opcjonalne utwardzenie: w portalu (grupa zasobów → Access control (IAM) → przypisanie roli RBAC Administrator →
*Conditions*) można ograniczyć przypisywane role do trzech używanych przez Bicep: Key Vault Secrets User,
Key Vault Secrets Officer, Storage Blob Data Contributor.

## 5. Environment `production` i zmienne w GitHubie

W repozytorium: **Settings → Environments → New environment** → `production`:

- **Required reviewers**: Grzegorz,
- **Deployment branches**: `develop` i `master` (workflow uruchamiamy z `develop`, od 003c także z `master`;
  po pierwszym wdrożeniu aplikacji zostaje sam `master` — krok 8.6).

W tym environmencie (**Environment variables**, nie sekrety — to identyfikatory, nie hasła) dodaj:

| Zmienna | Wartość |
|---|---|
| `AZURE_CLIENT_ID` | `$appId` z kroku 3 |
| `AZURE_TENANT_ID` | id tenanta |
| `AZURE_SUBSCRIPTION_ID` | id subskrypcji |
| `DEPLOYER_PRINCIPAL_ID` | `$spId` z kroku 3 (object id service principal; parametr Bicepa `deployerPrincipalId`) |

Wartości do skopiowania:

```powershell
"AZURE_CLIENT_ID=$appId"; "AZURE_TENANT_ID=$tenantId"; "AZURE_SUBSCRIPTION_ID=$subscriptionId"; "DEPLOYER_PRINCIPAL_ID=$spId"
```

Albo z GitHub CLI (`gh`):

```powershell
gh variable set AZURE_CLIENT_ID --env production --repo Grzes88/MOST --body $appId
gh variable set AZURE_TENANT_ID --env production --repo Grzes88/MOST --body $tenantId
gh variable set AZURE_SUBSCRIPTION_ID --env production --repo Grzes88/MOST --body $subscriptionId
gh variable set DEPLOYER_PRINCIPAL_ID --env production --repo Grzes88/MOST --body $spId
```

**Identyfikatory w publicznych logach.** Repozytorium jest publiczne, więc logi Actions też. Workflowy maskują id
subskrypcji i tenanta (`::add-mask::`) w pierwszym kroku każdego joba z logowaniem do Azure, a w podsumowaniach
zamieniają je na `<subscription>` / `<tenant>`. Sam pierwszy krok pokazuje jednak w nagłówku swoje zmienne
środowiskowe, zanim maska zacznie działać. Żeby ukryć je także tam, można dodatkowo zapisać oba identyfikatory jako
**Environment secrets** o tych samych nazwach (`AZURE_SUBSCRIPTION_ID`, `AZURE_TENANT_ID`) — workflowy biorą
najpierw sekret, potem zmienną (`secrets.X || vars.X`), a sekrety GitHub maskuje wszędzie:

```powershell
gh secret set AZURE_TENANT_ID --env production --repo Grzes88/MOST --body $tenantId
gh secret set AZURE_SUBSCRIPTION_ID --env production --repo Grzes88/MOST --body $subscriptionId
```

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
  `bootstrapOperatorEnabled = false` w `infra/main.prod.bicepparam` → `infra.yml` → usunięcie sekretów z Key Vault.
  Odwrotna kolejność zostawiłaby referencje do nieistniejących sekretów.

## 8. Pierwsze wdrożenie aplikacji (003c)

Wdrożenie aplikacji robi workflow [`deploy.yml`](../.github/workflows/deploy.yml): testy → obrazy w GHCR →
Bicep → migracje → nowy obraz API z testem dymnym → panel. Szczegóły kolejności i wycofania: `infra/README.md`,
„Wdrożenie aplikacji (`deploy.yml`)”. Warunki wstępne: kroki 1–7 (infrastruktura z 003a i wszystkie sekrety w Key Vault).

### 8.1. Zmienna `API_BASE_URL`

Adres API wkompilowywany w panel (`VITE_API_BASE_URL`) i jedyny adres, z którym panel może się łączyć (CSP
`connect-src`). Do czasu domeny (003d) — domyślny adres Container App; w 003d zmieniamy na `https://api.goodpages.eu`.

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

Zmiana hasła operatora i usunięcie sekretów `Bootstrap--Operator--*` — w 003d (krok 7, uwagi).

### 8.6. Environment tylko dla `master`

Po udanym pierwszym wdrożeniu: **Settings → Environments → production → Deployment branches and tags** — zostaw
**tylko** `master`. Od tej chwili wdrożenia (i `infra.yml`, który używa tego samego environmentu) uruchamiasz
wyłącznie z `master`: automatycznie po scaleniu wydania albo `gh workflow run <plik> --ref master`.

## 9. Wydanie: `develop` → `release/vX.Y.Z` → `master`

1. Zadania trafiają do `develop` przez PR (`CLAUDE.md`, „Gałęzie, commity i pull requesty”).
2. Wydanie: `git checkout -b release/vX.Y.Z origin/develop`, push, PR `release/vX.Y.Z` → `master`
   (CI sprawdza PR jak zwykle; na gałęzi wydania tylko poprawki).
3. **Scalenie do `master` samo uruchamia `deploy.yml`** — testy i obrazy od razu, wdrożenie po zatwierdzeniu
   **Deploy API** i **Deploy panel** w environmencie `production`.
4. Tag wydania na commicie w `master`: `git tag vX.Y.Z <sha> && git push origin vX.Y.Z`.
   Wdrażamy zawsze po sha (`ghcr.io/grzes88/most-api:<sha>`); etykieta `org.opencontainers.image.version`
   pochodzi z `git describe --tags --always` w chwili budowania obrazu — tag dodany po scaleniu nie trafi do
   etykiety tego wdrożenia (zobaczysz np. `v0.0.1-12-g<sha>`).
5. Hotfix: `hotfix/<opis>` → PR do `master` (wdrożenie jak wyżej) i scalenie z powrotem do `develop`.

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
| Static Web Apps (Free) | Plan Free | — | 0 |
| Managed identity | Bez opłat | — | 0 |
| Ruch wychodzący | Pierwsze 100 GB/mies. | Powyżej | 0 |

Razem na start: poniżej 1 USD/mies. (praktycznie Key Vault i Storage). Ryzyka kosztowe: wyłączenie limitu
Log Analytics, `minReplicas: 1` (opłata za bezczynne repliki), koniec darmowych kwot PostgreSQL — przegląd
kosztów przed XI 2027.
