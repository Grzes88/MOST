# Wdrożenie na Azure — kroki ręczne

Instrukcja do specyfikacji [003](specs/003-wdrozenie-azure.md). Opisuje jednorazowe kroki, których nie robi Bicep,
oraz pierwsze uruchomienie infrastruktury (003a). Szczegóły samej infrastruktury: [`infra/README.md`](../infra/README.md).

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
8. [Szacunek kosztów](#8-szacunek-kosztów)

Budżet kosztów (5 USD/mies., alerty 50% / 100% / prognoza 100%) jest już ustawiony ręcznie i nie jest częścią Bicepa.

## 1. Logowanie i rejestracja dostawców zasobów

```powershell
$tenantId = Read-Host 'Tenant id'
$subscriptionId = Read-Host 'Subscription id'
az login --tenant $tenantId
az account set --subscription $subscriptionId
```

Service principal GitHuba ma role tylko na grupie zasobów, więc nie może sam rejestrować dostawców — robimy to raz:

```powershell
'Microsoft.App', 'Microsoft.OperationalInsights', 'Microsoft.DBforPostgreSQL', 'Microsoft.KeyVault',
'Microsoft.Storage', 'Microsoft.Web', 'Microsoft.ManagedIdentity' |
    ForEach-Object { az provider register --namespace $_ --wait }
```

Sprawdzenie (wszystkie mają mieć `Registered`):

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

@'
{
  "name": "github-environment-production",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:Grzes88/MOST:environment:production",
  "description": "GitHub Actions jobs in the production environment of Grzes88/MOST",
  "audiences": ["api://AzureADTokenExchange"]
}
'@ | Out-File -Encoding ascii federated-credential.json

az ad app federated-credential create --id $appId --parameters federated-credential.json
Remove-Item federated-credential.json
```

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
- **Deployment branches**: `develop` i `master` (workflow uruchamiamy z `develop`, od 003c także z `master`).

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

## 6. Uruchomienie `infra.yml`

Workflow jest dostępny po scaleniu 003a do `develop`.

1. **Actions → Infra → Run workflow** (gałąź `develop`) albo `gh workflow run infra.yml --ref develop --repo Grzes88/MOST`.
2. Zatwierdź job **Validate (what-if)** — tylko odczyt; przy pierwszym uruchomieniu what-if pokazuje same zasoby do utworzenia (`+ Create`).
3. Przejrzyj wynik what-if w podsumowaniu joba.
4. Zatwierdź job **Deploy**. Pierwsze wdrożenie trwa ok. 10–15 minut (najdłużej PostgreSQL).
5. Sprawdź outputy w podsumowaniu joba:
   - `containerAppFqdn` — `https://<fqdn>` pokazuje stronę obrazu zastępczego,
   - `keyVaultName`, `keyVaultUri`, `postgresServerFqdn`, `staticWebAppDefaultHostname`, `storageAccountName`.

Kontrola z terminala:

```powershell
az resource list --resource-group rg-most-prod --query '[].{name:name, type:type, location:location}' --output table
```

Kolejne uruchomienia są bezpieczne: hasło bazy jest czytane z Key Vault, a obraz API — z bieżącej rewizji.

Typowe problemy:

- `PrincipalNotFound` przy przypisaniu roli w pierwszym wdrożeniu — świeża managed identity nie zdążyła się zreplikować; uruchom workflow ponownie.
- Konflikt nazwy Key Vault po usunięciu i ponownym utworzeniu grupy zasobów — vault jest w soft delete (purge protection),
  odzyskaj go: `az keyvault recover --name <kv-most-…>`, potem uruchom workflow.

## 7. Pozostałe sekrety w Key Vault

Bicep tworzy tylko `postgres-admin-password` i `ConnectionStrings--Default`. Pozostałe sekrety dodajesz ręcznie.
Aplikacja zacznie z nich korzystać w 003b (referencje Key Vault w Container App).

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
- Sekrety `Bootstrap--Operator--*` usuwamy po pierwszym logowaniu operatora i zmianie hasła (003d).

## 8. Szacunek kosztów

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
