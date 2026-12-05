# Spec 003 — Wdrożenie na Azure

Status: zrealizowana · 04.12.2026 (003a–003d; kroki ręczne 003d po scaleniu: `docs/deploy.md`, kroki 11–15)
Zależy od: 002 (etap 1 zamknięty)
Domyka otwarte punkty: `ForwardedHeaders` za reverse proxy, migracje przez bundle zamiast przy starcie.

## Cel

MOST działa w chmurze pod własną domeną z HTTPS: API i panel są dostępne publicznie, a baza ma kopie zapasowe.
Każde scalenie do `master` samo wdraża nową wersję, sekrety nie leżą w repo ani w GitHubie, a koszt mieści się
w darmowych limitach albo jest bliski zera.

Poza zakresem: szablon Blog (005), Hangfire, wiele instancji API, środowisko staging.

## Decyzje

| Obszar | Wybór | Dlaczego |
|---|---|---|
| API | **Azure Container Apps** (plan Consumption), obraz Dockera | Skalowanie do zera i stały darmowy limit: 180 000 vCPU-s, 360 000 GiB-s i 2 mln żądań miesięcznie na subskrypcję. Później pasuje też do Nuxt SSR (005) i workera. |
| Repliki API | `minReplicas: 0`, **`maxReplicas: 1`** | Cache w pamięci procesu i okres przejściowy refresh tokenu zakładają jedną instancję (zob. „Otwarte” w stanie projektu). Zimny start ~kilka sekund jest akceptowalny na etapie MVP. |
| Baza | **PostgreSQL Flexible Server 17**, Burstable **B1MS**, 32 GB, auto-grow **wyłączony** | Nowe konto ma 12 miesięcy darmowego B1MS (750 h, 32 GB danych + 32 GB kopii). Licznik darmowy liczy *przydzielone* GB, więc nie można przekroczyć 32 GB. |
| Sieć bazy | Dostęp publiczny + reguła „Allow Azure services”, wymuszone TLS, bez VNet | VNet podnosi koszt i złożoność; przy jednym kliencie ryzyko jest akceptowalne. Do ponownej oceny przy sieci partnerów. |
| Panel (Vue) | **Azure Static Web Apps**, plan Free | Statyczny build, własna domena i certyfikat w cenie planu (Free: do 2 własnych domen, certyfikat zarządzany bez opłat — potwierdzone w 003d). |
| Rejestr obrazów | **GHCR** (`ghcr.io/grzes88/most-api`, `ghcr.io/grzes88/most-migrate`, od 003d `ghcr.io/grzes88/most-backup`), **publiczny** | Bez kosztu; ACR jest darmowy tylko 12 mies. na nowym koncie. Repo jest publiczne, a w obrazach nie ma sekretów, więc Container Apps nie potrzebuje poświadczeń do rejestru. |
| Sekrety | **Key Vault** + managed identity aplikacji; sekrety Container Apps jako referencje do Key Vault | Nic w repo ani w zmiennych GitHuba poza identyfikatorami. |
| CI → Azure | **OIDC** (federated credential na `master` i środowisko `production`), bez haseł service principal | Brak długożyjących sekretów w GitHubie. |
| Infrastruktura | **Bicep** w `infra/`, uruchamiany ręcznie (`workflow_dispatch`) z `what-if` | Odtwarzalność; zmiany infra rzadkie i świadome. |
| Region | **Poland Central** (zapas: West Europe) | Dane klientów w PL, najmniejsze opóźnienia. `Standard_B1ms` potwierdzony w `polandcentral` (02.12.2026). Static Web Apps ma ograniczoną listę regionów (zasób jest globalny, region to tylko metadane) — dla SWA `eastus2` (`westeurope` odrzuca nowe subskrypcje: `RequestDisallowedByAzure`). |
| Logi | Serilog → stdout → Log Analytics z **dziennym limitem** (np. 0,1 GB) | Log Analytics płaci się za GB, limit chroni przed niespodzianką. |

### Subskrypcja (rozstrzygnięte 02.12.2026)

Pay-as-you-go „Azure subscription 1” (nowe konto: darmowe kwoty 12 mies. do ~XI 2027, w tym PostgreSQL B1MS),
plan wsparcia Basic, budżet 5 USD/mies. z alertami 50% / 100% / prognoza 100%, MFA włączone.
Przegląd kosztów przed końcem darmowych kwot (XI 2027).

Tło decyzji:

- **Azure for Students**: 100 USD kredytu na 12 miesięcy, bez karty. Regulamin ogranicza jednak użycie do celów
  edukacyjnych i niekomercyjnych, a MOST obsługuje realne firmy, więc nadaje się na naukę i próby, nie na produkcję.
- **Pay-as-you-go (zalecane na produkcję)**: z darmowymi kwotami na 12 miesięcy (B1MS) i stałym limitem Container Apps
  realny koszt na start to głównie Log Analytics i Key Vault, czyli grosze. Obowiązkowo **alert budżetowy** (np. 20 zł/mies.).
- Bicep jest niezależny od subskrypcji, więc przeniesienie później to ponowne uruchomienie wdrożenia plus odtworzenie bazy z kopii.

### Domena: `goodpages.eu` (kupiona 02.12.2026, Spaceship, odnowienie roczne, auto-renew)

Jedna domena na wszystko, środowiska i klienci na subdomenach (subdomeny są darmowe):

| Subdomena | Co | Kiedy |
|---|---|---|
| `api.goodpages.eu` | rdzeń API + Delivery API | 003 |
| `panel.goodpages.eu` | panel klienta + Centrum operatora | 003 |
| `goodpages.eu` | strona o usłudze, polityka prywatności, regulamin | przed 007 |
| `stats.goodpages.eu` | Umami | 006 |
| `<klient>.goodpages.eu` | fronty klientów (np. `mojakuchnia.goodpages.eu`), bez polskich znaków | 005 |
| `*.staging.goodpages.eu` | staging | później |

Klient może później podpiąć własną domenę (np. `mojakuchnia.pl`) — opłaca ją klient; front rozpoznaje przestrzeń po nagłówku `Host`.
Nazwa MOST pozostaje wewnętrzna; nazwy hostów wyłącznie w konfiguracji, nigdzie na sztywno w kodzie.

**Ciasteczka wyłącznie hosta (bez atrybutu `Domain`).** Panel, API, fronty klientów i staging współdzielą
domenę rejestrowaną — ciasteczko z `Domain=.goodpages.eu` trafiałoby do frontów klientów i między środowiskami.
Test w 003b: nagłówek `Set-Cookie` refresh tokenu nie zawiera `Domain`.

### Domena a ciasteczko refresh — warunek wstępny

Refresh token żyje w ciasteczku `SameSite=Strict`. Panel na `*.azurestaticapps.net` i API na `*.azurecontainerapps.io`
to **różne „site”**, więc przeglądarka nie wyśle ciasteczka i logowanie w chmurze nie zadziała.
Dlatego panel i API muszą mieć wspólną domenę rejestrowaną:

- `api.goodpages.eu` → Container Apps
- `panel.goodpages.eu` → Static Web Apps
- (później) `goodpages.eu` / subdomeny klientów → front Blog (005)

Domena kupiona; DNS ustawiamy dopiero w 003d. Do tego czasu 003a–c sprawdzamy samym API pod adresem `*.azurecontainerapps.io` (HTTP, testy dymne).

## Podział na PR-y

### 003a — Infrastruktura jako kod
- `infra/main.bicep` + moduły, wdrażane na poziomie grupy zasobów: Log Analytics (z limitem), środowisko Container Apps,
  Container App `ca-most-api` (na razie obraz zastępczy), PostgreSQL Flexible (B1MS, PG 17, 32 GB, auto-grow off,
  retencja kopii 7 dni, `require_secure_transport=on`), baza `most`, Key Vault (RBAC), managed identity API
  z rolą *Key Vault Secrets User*, konto Storage na kopie logiczne (003d).
- Poza Bicepem (ręcznie, raz — zob. `docs/deploy.md`): grupa zasobów `rg-most-prod` i alert budżetowy.
- Bicep jest właścicielem całej konfiguracji Container App i Static Web App **poza obrazem** API: port, zmienne
  środowiskowe, zasoby i skalowanie zmieniamy w `infra/main.prod.bicepparam`, a nie poleceniami `az` (kolejne
  uruchomienie `infra.yml` by je cofnęło). Obraz ustawia wdrożenie aplikacji (003c); `infra.yml` przejmuje obraz
  bieżącej rewizji (zob. `infra/README.md`).
- Parametry w `infra/main.prod.bicepparam`, **bez sekretów** (hasło admina bazy generowane i od razu zapisywane w Key Vault).
- Workflow `infra.yml`: `workflow_dispatch`, logowanie OIDC, `az deployment group what-if`, potem `create` po ręcznym zatwierdzeniu (environment `production` z wymaganym recenzentem).
- `docs/deploy.md`: jednorazowe kroki ręczne (aplikacja w Entra ID, federated credentials, zmienne `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`).

### 003b — Aplikacja gotowa do chmury
- `src/Most.Api/Dockerfile` wieloetapowy dla API (SDK z `global.json` → runtime `aspnet:10.0`, użytkownik nie-root, port 8080), `.dockerignore`.
- **ForwardedHeaders**: `X-Forwarded-For` i `X-Forwarded-Proto` z ingressu Container Apps, `ForwardLimit = 1`,
  wyczyszczone `KnownIPNetworks/KnownProxies` tylko gdy włączone konfiguracją (`ForwardedHeaders:Enabled`), wpięte
  **na początku potoku** (przed logowaniem, rate limiterem i uwierzytelnianiem). Test: limit sign-in liczony po IP z nagłówka, a nie po IP proxy.
- **Migracje przez bundle**: w `Production` bez migracji przy starcie (`Database:MigrateOnStartup: false`; lokalnie zostaje za flagą);
  obraz `src/Most.Api/Dockerfile.migrations` z `dotnet ef migrations bundle --self-contained -r linux-x64` (budowany w CI w 003c,
  `ghcr.io/grzes88/most-migrate`), uruchamiany jako **Container Apps Job** `caj-most-migrate` zdefiniowany w Bicepie
  (wyzwalanie ręczne, ta sama tożsamość co API) z connection stringiem z Key Vault.
- Health checki: `/health/live` (bez zależności) i `/health/ready` (baza), anonimowe, wyłączone z polityki „wymagaj zalogowania”; sondy w Container App.
- Konfiguracja produkcyjna: `appsettings.Production.json` bez sekretów; sekrety jako zmienne środowiskowe z referencji Key Vault
  (mapowanie nazw: `infra/README.md`): `Jwt:SigningKey`, `MediatR:LicenseKey`, `Bootstrap:Operator:*` oraz connection string —
  sekret Key Vault `ConnectionStrings--Default` trafia do aplikacji jako **`Postgres:ConnectionString`** (tej nazwy używa kod).
- CORS: `https://panel.goodpages.eu` (oraz domyślny host Static Web App do czasu domeny), `AllowCredentials`, z konfiguracji (`Cors:AllowedOrigins`).
- HSTS i `UseHttpsRedirection` tylko poza Development (TLS kończy się na ingressie, więc działa dzięki `X-Forwarded-Proto`); `/health/*` bez przekierowania (sondy idą po HTTP).
- Panel: adres API z `VITE_API_BASE_URL` (puste = ścieżki względne i proxy Vite), wszystkie wywołania z `credentials: 'include'`
  (panel i API to różne originy tego samego site, `same-origin` nie wysłałoby ciasteczka).

### 003c — CI/CD z `master`
- Workflow `deploy.yml` na push do `master` (czyli po scaleniu `release/*`) + `workflow_dispatch` (testy z `develop`
  przed pierwszym wydaniem), `concurrency: deploy-production` (wspólna z `infra.yml`) bez anulowania trwającego wdrożenia:
  1. **Test**: `ci.yml` wywołany jako workflow wielokrotnego użytku (`workflow_call`) — te same checki co w PR,
  2. **Images**: `ghcr.io/grzes88/most-api:<sha>` i `ghcr.io/grzes88/most-migrate:<sha>` (tag = pełny sha, bez `latest`;
     wersja z `git describe --tags --always` jako etykieta OCI `org.opencontainers.image.version`), cache warstw `type=gha`,
  3. **Deploy API** (environment `production`): OIDC → **Bicep** (te same pliki i `prepare-deployment.sh` co `infra.yml`;
     job migracji dostaje nowy obraz, API zostaje na bieżącym) → start joba `caj-most-migrate` i czekanie na wynik
     (porażka zatrzymuje wdrożenie, API nietknięte; log wykonania w podsumowaniu) → `az containerapp update --image …:<sha>`
     → test dymny `GET /health/ready` = 200 (do ~3 min, zimny start), w przeciwnym razie powrót do poprzedniego obrazu.
     Bicep w `deploy.yml` sprawia, że konfiguracja (port, sondy, sekrety) wchodzi zawsze razem z kodem, który jej wymaga.
- **Deploy panel** (environment `production`, po udanym API): build Vite z `VITE_API_BASE_URL` = zmienna `API_BASE_URL`
  environmentu (do 003d domyślny adres Container App, potem `https://api.goodpages.eu`) i upload do Static Web Apps.
  **Token wdrożeniowy SWA pobierany w locie** (`az staticwebapp secrets list` po zalogowaniu OIDC), maskowany, nigdzie
  nie zapisywany — bez wyjątku od reguły OIDC i bez sekretu w GitHubie. `staticwebapp.config.json`: fallback SPA,
  nagłówki bezpieczeństwa, CSP z `connect-src` ograniczonym do originu z `API_BASE_URL`. Test dymny: domyślny host SWA = 200.
- **GHCR publiczne**: widoczność pakietów ustawiana ręcznie raz, po pierwszym pushu (GitHub nie pozwala na to z workflowa).
- Environment `production` w GitHubie z wymaganym zatwierdzeniem (Grzegorz) — osobno dla **Deploy API** i **Deploy panel**;
  po pierwszym wdrożeniu tylko gałąź `master`.
- Uprawnienia minimalne per job: `contents: read` wszędzie, `packages: write` tylko w **Images**, `id-token: write` tylko
  w jobach logujących się do Azure.
- Publiczne logi: `::add-mask::` dla id subskrypcji i tenanta na początku jobów z Azure (`deploy.yml` i `infra.yml`),
  a w podsumowaniach id zamieniane na `<subscription>` / `<tenant>`.
- CI: niewymagany job „Docker images” (build obu obrazów bez push przy zmianach w `src/` i plikach budowania).
- Przebieg i kroki ręczne: `infra/README.md` („Wdrożenie aplikacji”), `docs/deploy.md` (kroki 8–9).

### 003d — Domeny, HTTPS, zmiana hasła, kopie zapasowe
- **Domeny w Bicepie** (Bicep jest właścicielem całej konfiguracji poza obrazami): parametry `apiCustomDomain =
  'api.goodpages.eu'` i `panelCustomDomain = 'panel.goodpages.eu'` (pusty = bez domeny, moduły wdrażalne bez DNS).
  - **API**: certyfikat zarządzany środowiska (`managedEnvironments/managedCertificates`, walidacja `CNAME`,
    bezpłatny) i powiązanie `SniEnabled`. Pierwsze wdrożenie z domeną: aplikacja z domeną `Disabled` → certyfikat →
    drugie wdrożenie modułu aplikacji z `SniEnabled`; obie fazy dostają **ten sam obiekt ustawień** (typ
    `ContainerAppSettings`), więc druga nie zmienia obrazu ani konfiguracji. Kolejne wdrożenia są idempotentne:
    `prepare-deployment.sh` przekazuje wystawione certyfikaty (`existingManagedCertificates`), a Bicep od razu wiąże
    istniejący certyfikat i pomija pozostałe fazy — bez ponownego certyfikatu i bez chwilowego wyłączenia HTTPS
    (`infra/README.md`, „Własne domeny”).
  - **Panel**: `staticSites/customDomains` z walidacją `cname-delegation`; certyfikat zarządzany przez SWA
    (plan Free: do 2 własnych domen, certyfikat bez opłat).
  - Outputy do DNS: `containerAppFqdn`, `customDomainVerificationId` (rekord `TXT asuid.api`),
    `staticWebAppDefaultHostname`; plus `apiUrl`, `panelUrl`, `backupJobName`.
- **DNS u rejestratora** (Spaceship, ręcznie, przed wydaniem): `CNAME api` → FQDN Container App, `TXT asuid.api` →
  verification id, `CNAME panel` → domyślny host SWA (`docs/deploy.md`, krok 11). Domena główna `goodpages.eu` —
  poza zakresem (strona o usłudze przed spec 008); opcjonalne przekierowanie u rejestratora na panel.
- **CORS**: tylko `https://panel.goodpages.eu` (domyślny host SWA usunięty — logowanie i tak tam nie działa przez
  `SameSite=Strict`). Ciasteczko refresh bez zmian: ciasteczko hosta `api.goodpages.eu` bez `Domain`,
  `SameSite=Strict`; `panel.` i `api.` to ten sam site, więc odświeżanie sesji działa.
- **Zmiana hasła** (backend): `POST /api/account/password` (zalogowany) z `{ currentPassword, newPassword }`.
  Polityka haseł Identity; błędy jako kody `identity.current_password_required`, `identity.current_password_invalid`
  (złe obecne hasło albo zablokowane konto — celowo nierozróżnialne), `identity.password_invalid` (polityka),
  `identity.new_password_same_as_current`, z tłumaczeniami `pl`/`en`. Złe obecne hasło liczy się do blokady jak
  nieudane logowanie, a zablokowane konto jest odrzucane także z dobrym hasłem (ścieżka nie omija blokady).
  Własny limit `ChangePassword` = limit logowania (10/min na IP). Po zmianie: refresh tokeny innych sesji
  **usuwane** (nie odwoływane — odwołany token użyty ponownie uruchamia wykrywanie kradzieży i zakończyłby też
  bieżącą sesję), token bieżącej sesji **rotowany** (nowe ciasteczko i access token w odpowiedzi); wydane access
  tokeny wygasają same (do 60 min, znane ograniczenie). Bez ekranu w panelu (formularz w spec 004, Nuxt);
  do tego czasu PowerShell (`docs/deploy.md`, krok 13.2). Testy integracyjne: sukces, złe hasło, polityka,
  walidacja, blokada, unieważnienie innych sesji, rotacja bieżącej, brak dostępu bez zalogowania, limit żądań.
- **Sekrety startowe operatora**: operator istnieje (003c), więc `bootstrapOperatorEnabled = false`; po wydaniu
  zmiana hasła operatora i usunięcie sekretów `Bootstrap--Operator--*` z Key Vault (soft delete 90 dni + purge
  protection — `docs/deploy.md`, krok 13.3).
- **Kopie zapasowe**:
  - automatyczne PITR Flexible Server, retencja 7 dni (w cenie),
  - kopia logiczna: Container Apps Job **`caj-most-backup`**, harmonogram `0 2 * * 1` (UTC; noc z niedzieli na
    poniedziałek czasu PL) i ręcznie; obraz `ghcr.io/grzes88/most-backup` (`infra/backup/`: Alpine +
    `postgresql17-client`, `curl`, `jq`) — `pg_dump -Fc` bazy `most` → `most-<UTC>.dump` → *Put Blob* do kontenera
    `pg-backups` tokenem tożsamości `id-most-api` z endpointu `IDENTITY_ENDPOINT` (REST zamiast `az`/`azcopy` —
    uzasadnienie w `infra/README.md`); hasło bazy z Key Vault przez referencję; każda porażka (dump, pusty lub
    nieczytelny plik, token, upload ≠ 201) kończy wykonanie błędem; retencja 84 dni (reguła cyklu życia z 003a).
  - Obraz budowany i wypychany przez `deploy.yml` (tag = sha, przekazywany do Bicepa, zachowywany przez
    `prepare-deployment.sh`), CI „Docker images” buduje go przy zmianach w `infra/backup/`; widoczność pakietu
    GHCR ustawiana ręcznie na publiczną (krok 14.1).
- **Próba odtworzenia** opisana w `docs/deploy.md` (krok 15): PITR do `psql-most-restore-test` → liczby wierszy →
  usunięcie serwera; najnowszy `.dump` (rola *Storage Blob Data Reader*) → `pg_restore` do lokalnego PostgreSQL;
  dziennik prób do uzupełnienia po wykonaniu.
- **Pierwsze wydanie `v0.3.0`** (`docs/deploy.md`, kroki 9 i 12): `release/v0.3.0` od `develop` → PR do `master`
  (wymagane checki) → squash → `deploy.yml` (dwa zatwierdzenia) → tag i GitHub Release **ręcznie**
  (`gh release create`) po udanym wdrożeniu. `master` → `develop` nie scalamy (squash; zasada: `develop` zawiera
  wszystko z `master`, hotfixy przenoszone osobnym PR). Otwarte przed `v0.4.0`: przy samym squashu baza scalenia
  `master`/`develop` się nie przesuwa, więc kolejny PR wydania będzie miał konflikty — propozycja: PR-y
  `release/*` → `master` przez merge commit.

## Kryteria akceptacji
1. `infra.yml` z czystej subskrypcji tworzy całe środowisko bez kroków w portalu (poza opisanymi w `docs/deploy.md`).
2. Scalenie do `master` wdraża API i panel bez ręcznej ingerencji poza zatwierdzeniem environmentu; nieudana migracja lub test dymny nie zostawia zepsutej wersji.
3. `https://panel.goodpages.eu`: logowanie, odświeżenie sesji po 60 min, przełącznik przestrzeni i Centrum operatora działają.
4. Limit sign-in 10/min działa per IP klienta (sprawdzone z dwóch adresów).
5. W repo, obrazie i zmiennych GitHuba nie ma żadnego sekretu (token SWA pobierany w locie, nie zapisywany).
6. Kopia logiczna powstaje co tydzień, a odtworzenie jest przećwiczone i opisane.
7. Alert budżetowy skonfigurowany, a koszt pierwszego miesiąca zgodny z szacunkiem.

## Ryzyka i świadome kompromisy
- Zimny start przy `minReplicas: 0`: pierwsze żądanie po bezczynności trwa kilka sekund. Jeśli przeszkadza, ustawić `minReplicas: 1` (wtedy repliki płacą stawkę bezczynności).
- Burstable B1MS ma kredyty CPU: alert na „CPU Credits Remaining”.
- Baza z dostępem publicznym (TLS + firewall „Azure services”): reguła obejmuje wszystkie usługi Azure, nie tylko naszą subskrypcję. Do ponownej oceny przed siecią partnerów.
- `maxReplicas: 1` to brak wysokiej dostępności; wystarcza na etap jednego klienta.
- Darmowe kwoty 12-miesięczne kończą się; przed końcem przejrzeć koszty (B1MS pay-as-you-go).
