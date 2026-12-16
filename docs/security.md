# Bezpieczeństwo MOST — stan i plan

Żywa lista: co już chroni system, czego brakuje i w jakiej kolejności to wprowadzamy. Aktualizuj ją w każdym PR, który coś tu zmienia.

## Już jest
- Panel: CSP bez `unsafe-inline` (hashe skryptów), `X-Frame-Options: DENY`, `Referrer-Policy`.
- Logowanie: blokada konta po 5 nieudanych próbach na 15 min; limity żądań (logowanie, odświeżanie, zmiana hasła, Delivery 120/min na IP, budowanie bloga z kluczem 1200/min).
- Workflow: minimalne `permissions`, `deploy.yml` z `permissions: {}` i dwoma zatwierdzeniami (środowisko `production`), OIDC do Azure (bez haseł w GitHub).
- Azure: sekrety w Key Vault; Storage bez kluczy konta, tylko HTTPS/TLS 1.2; dashboard Hangfire niewystawiony.
- Dane: izolacja przestrzeni pokryta testami; jednakowe 404 w Delivery; ciasteczka tylko hosta.
- Czcionki z własnej domeny (bez zewnętrznych zapytań).
- Blog (006b): Markdown klientów („O blogu”, polityka prywatności) parsowany do drzewa i renderowany przez `h()` bez
  `v-html` (`web/shared/markdown`): surowy HTML jako tekst, linki tylko `https:`/`mailto:`, zewnętrzne z
  `rel="nofollow noopener noreferrer"`; testy XSS (`javascript:`, `vbscript:`, `data:`, encje, `<script>`,
  `<img onerror>`, link bez schematu). Linki social tylko https na domenach serwisów, kolor akcentu z kontrastem ≥ 4,5:1.
- Blog (006c, `web/blog`): CSP bez `unsafe-inline` (skróty skryptów), `img-src` tylko własna domena i origin
  mediów z konfiguracji (inne zdjęcie przerywa budowanie), bez zewnętrznych skryptów, czcionek i ciasteczek. Klucz
  budowania czytany ze zmiennej środowiskowej w chwili zapytania, nigdy w `runtimeConfig`, logach ani błędach; CI
  buduje z kluczem atrapą i sprawdza, że nie ma go w żadnym pliku wyniku. W HTML i `_payload` tylko pola potrzebne
  stronie. JSON-LD z ucieczką `<` (nie zamknie `<script>`). Kolor akcentu przyjmowany tylko jako `#rrggbb`.
- Domena bloga ustawiana tylko przez operatora (`[RequiresOperator]`), unikalna globalnie (409).
- Klucz budowania Delivery (`X-Most-Build-Key`): tylko w Key Vault i sekrecie environmentu GitHuba, porównanie skrótów
  w stałym czasie, zły klucz nieodróżnialny od braku, nigdy w logach (test na poziomie Verbose); daje tylko wyższy limit.
- Wyzwalacz przebudowy bloga: fine-grained token GitHuba tylko na `Grzes88/MOST`, tylko „Actions: write”, z datą
  wygaśnięcia, w Key Vault; nagłówki klienta HTTP redagowane w logach, 401/403 logowane bez tokenu (testy).
- Hosting bloga (006d, `blog.yml`): `contents: read`, akcje przypięte do SHA, kod i lista blogów zawsze z `master`.
  Environment `blog-production` nie ma recenzentów i dopuszcza `develop` (harmonogram działa na gałęzi domyślnej), więc
  trzyma tylko klucz budowania i token wdrożenia jednej Static Web App na blog; bez dostępu do Azure. `npm ci` działa bez
  sekretów, klucz w wygenerowanych plikach przerywa wdrożenie. `production` dopuszcza tylko `master`.
- Zadania w tle (Hangfire) w osobnym schemacie bazy, bez dashboardu; paczki sprawdzone przed dodaniem (opis PR #39).
- Każde narzędzie AI i każda osoba (`docs/agents.md`): hooki gita (`.githooks/`, po `npm run agents:setup`) blokują commity
  z innym autorem, dopiski o autorstwie AI, push na `develop`/`master` i wymuszony push. Job CI „Agent rules” sprawdza
  commity każdego PR-a jeszcze raz (także po `--no-verify`), sprawdzarką z gałęzi bazowej i z samym `contents: read`.
- Pełny dostęp (`az`, paczki, sekrety) tylko dla narzędzia z odpowiednikiem reguł `deny`/`ask`; pozostałe pracują wyłącznie
  przez PR, bez `az` (`docs/agents.md`, „Dostęp”).
- Claude Code (`.claude/`): hook blokuje to samo co hooki gita, a ponadto `gh pr merge` i nadanie etykiety `gotowe` (zgodę na podjęcie zadania daje tylko człowiek); reguły `deny` na pliki z sekretami.
  Narzędzia i ustawienia agenta (`.claude/**`, `.githooks/**`, `.mcp.json`) zmienia tylko Edit/Write z pytaniem o zgodę; zapis z powłoki do `.claude/settings.json`, `.claude/hooks/**`, `.githooks/**` i `.mcp.json` blokuje hook. To zabezpieczenie przed pomyłką, nie piaskownica: ostatecznie chroni przegląd PR-a.
- Zależności: Dependabot (npm w `web/admin` i `web/blog`, NuGet, akcje, Docker) z grupami i `cooldown` — zwykłe
  aktualizacje wersji, bez wersji głównych (we wszystkich ekosystemach `ignore` z `dependency-name: "*"`; łatek
  bezpieczeństwa to nie blokuje). Wersje główne aktualizujemy planowo, raz na kwartał: przegląd przez `npm outdated`
  (w `web/admin` i `web/blog`) i `dotnet list package --outdated`, wynik jako issue z listą majorów do decyzji.
  Alerty i aktualizacje bezpieczeństwa Dependabota (także grupowane) oraz alerty o złośliwych paczkach (malware alerts)
  są **włączone** ([#49](https://github.com/Grzes88/MOST/issues/49)).
  Wersja główna obrazów .NET (jak EF Core / ASP.NET Core) zmienia się tylko razem z `TargetFramework` projektów;
  CI uruchamia obraz API i pada, gdy brakuje w nim środowiska .NET aplikacji.
- Skan podatności w CI: `npm audit` (high/critical = błąd, wyjątki z datą wygaśnięcia w `audit-exceptions.json` w `web/admin` i `web/blog`), NuGet Audit (wszystkie paczki; high/critical = błąd, low/moderate = ostrzeżenie).
  Pierwszy alarm (2026-12-10, CI czerwone na wszystkich gałęziach): GHSA-jhxf-6qff-p2jg (high, `Microsoft.Bcl.Cryptography`
  10.0.2 przez `Microsoft.IdentityModel.Tokens` z JwtBearer) i GHSA-47j5-f64q-w7xc (moderate, Identity 10.0.15).
  Naprawa: paczki .NET 10 → 10.0.16; `Microsoft.Bcl.Cryptography` 10.0.16 przypięta (`PackageReference` w
  `Most.Infrastructure`), bo nawet najnowsza `Microsoft.IdentityModel.Tokens` (8.25.0) wymaga 10.0.2. Przypięcie usuń,
  gdy `Microsoft.IdentityModel.Tokens` rozwiązywana przez JwtBearer będzie wymagać ≥ 10.0.16.
- Akcje GitHub przypięte do SHA commita; pliki blokady NuGet (`packages.lock.json`, `--locked-mode` w CI i w obrazach Docker).
- GitHub: CodeQL (default setup: C#, JavaScript/TypeScript, Actions); secret scanning z push protection; workflow od wszystkich zewnętrznych kontrybutorów wymagają zatwierdzenia; rulesety `develop`, `release/**` i `master` (zmiany tylko przez PR, wymagane checki, bez wymuszonego pusha i usuwania); token Actions domyślnie tylko do odczytu, bez zatwierdzania PR-ów.
- Agent: pyta tylko o akcje kosztowne, publiczne poza zwykłym PR-em albo nieodwracalne (`gh api`, wydania, `gh workflow run`, etykiety, `az`, nowe paczki, `rm`, kasowanie niezacommitowanej pracy, zmiany narzędzi agenta; tabela w `docs/agents.md`); push gałęzi roboczej, PR-y, issues i `git rm` bez pytania; odczyt i praca lokalna bez pytania (testy reguł w CI); `deny` na odczyt poświadczeń (`~/.azure`, `gh`, `~/.ssh`, `.git-credentials`); `guard-shell` z `onFailure: "block"` (awaria hooka blokuje polecenie).
- `SECURITY.md`: podatności tylko przez prywatne zgłoszenie GitHub. Prywatne zgłaszanie (private vulnerability
  reporting) jest **włączone** ([#49](https://github.com/Grzes88/MOST/issues/49)).

## Główne zagrożenia
1. **Łańcuch dostaw** — podatne lub złośliwe wersje paczek npm/NuGet i akcji GitHub (np. robak Shai-Hulud w npm, przejęta akcja `tj-actions/changed-files`). Repo i logi Actions są publiczne.
2. **Przejęcie kont** — GitHub, Azure, Spaceship (DNS `goodpages.eu`), Gmail Rondelka.
3. **Agent AI z poświadczeniami** — prompt injection przez czytane treści (PR, strony, treści klientów), paczki o nazwach wymyślonych przez AI („slopsquatting”), polecenia `az`/`gh` na produkcji.
4. **Wyciek między przestrzeniami (IDOR)** — każdy nowy endpoint musi filtrować po przestrzeni.
5. **XSS przez treści klientów** — Markdown, przyszłe teksty AI (008); renderowanie bez `v-html`.
6. **Przejęcie subdomeny** — rekord CNAME `*.goodpages.eu` zostawiony po usuniętym zasobie.
7. **„Denial of wallet”** — koszty Azure (budżet tylko ostrzega), transfer zdjęć ze Storage.
8. **Tokeny integracji** (008: Meta, YouTube) — szyfrowane, z odświeżaniem i alertem wygasania.
9. **Brak alertów** — awarie i incydenty widać dziś tylko przypadkiem.

## Plan
Stan zadań jest w issues (milestone „Bezpieczeństwo”); tu tylko lista z odnośnikami.

### Teraz
Pusto — wszystko z `chore(security)` jest w „Już jest”.

### Ręcznie (Grzegorz)
- [#50](https://github.com/Grzes88/MOST/issues/50) — passkey lub klucz sprzętowy (nie SMS) na kontach projektu; kody zapasowe offline.
- [#57](https://github.com/Grzes88/MOST/issues/57) — próba odtworzenia bazy z kopii.

### Wkrótce (004b / 006d)
- [#51](https://github.com/Grzes88/MOST/issues/51) — alerty Azure Monitor: 5xx, nieudana kopia, CPU B1ms, nieudane logowania, anomalia kosztów.
- [#52](https://github.com/Grzes88/MOST/issues/52) — dziennik audytu działań operatora (m.in. „Wejdź jako klient”, uprawnienia, domeny).
- [#56](https://github.com/Grzes88/MOST/issues/56) — procedura usuwania zasobów: najpierw rekord DNS, potem zasób.
- [#53](https://github.com/Grzes88/MOST/issues/53) — osobny użytkownik bazy dla aplikacji (nie admin).
- [#54](https://github.com/Grzes88/MOST/issues/54) — wymuszona zmiana hasła tymczasowego.
- [#55](https://github.com/Grzes88/MOST/issues/55) — unieważnianie access tokenów.
- [#58](https://github.com/Grzes88/MOST/issues/58) — dezaktywacja i usuwanie użytkownika (RODO).
- [#62](https://github.com/Grzes88/MOST/issues/62) — CDN dla zdjęć, gdy ruch urośnie.

### Przed pierwszym prawdziwym klientem
Issue [#63](https://github.com/Grzes88/MOST/issues/63). Przegląd według OWASP ASVS poziom 1; umowa powierzenia danych (RODO) i rejestr czynności przetwarzania; test odtworzenia kopii; polityka prywatności panelu.

## Znane wyjątki
- **`Newtonsoft.Json` przypięta do 13.0.4** (`Most.Infrastructure`): `Hangfire.Core` 1.8 wymaga `>= 11.0.1`, a NuGet
  bierze najniższą, podatną wersję (GHSA-5crp-9r3c-p9vr, high). Przypięcie usuń, gdy Hangfire będzie wymagać ≥ 13.0.1.
- **`tar`, `glob` i `minimatch` w panelu i blogu** — zależności przechodnie, wyjątki w `audit-exceptions.json`
  w `web/admin` i `web/blog` (te same listy), ważne do **2027-03-09**. Stan z 2026-12-16:

  | Paczka | Zgłoszenia | Kto ją ciągnie | Poprawka od |
  |---|---|---|---|
  | `tar` 7.5.24 | 21 high, 1 moderate | `nuxt > nitropack > @vercel/nft > @mapbox/node-pre-gyp` (`^7.4.0`) | 8.0.2 |
  | `glob` 10.5.0 | 2 moderate | `@intlify/eslint-plugin-vue-i18n` (`^10.3.3`) | 14.0.6 |
  | `glob` 13.0.7 | 2 moderate | `@vue/test-utils > js-beautify` (`^13.0.6`) | 14.0.6 |
  | `minimatch` 9.0.9 | 2 moderate | `glob` 10.5.0 | 11.0.8 |
  | `minimatch` 10.2.6 | 2 moderate | `js-beautify`, `editorconfig`, `nitropack > archiver > readdir-glob` | 11.0.8 |

  - **Bez `overrides`:** każda z tych wersji jest najnowsza w swojej wersji głównej, więc poprawka wymagałaby wersji
    głównej, której paczka nadrzędna nie dopuszcza. Z tego samego powodu Dependabot security updates kończy się błędem;
    wyjątki dotyczą tylko `npm run check:audit` i tego błędu nie usuwają.
  - **Ryzyko:** tylko narzędzia budowania, lintu i testów; w `.output/public` panelu i bloga nie ma ich kodu.
    `@vercel/nft` używa `node-pre-gyp` wyłącznie do wyszukiwania binarek, nic nie rozpakowuje niezaufanych archiwów,
    a wzorce dla `glob` i `minimatch` pochodzą z naszej konfiguracji.
  - **Waga moderate:** `check:audit` przerywa CI tylko przy high i critical. Wyjątki dla zgłoszeń moderate są zapisem
    decyzji i zadziałają, gdyby podniesiono ich wagę; ich wygaśnięcie samo nie przerwie CI.
  - **Po wygaśnięciu** (albo przy kwartalnym przeglądzie): sprawdź, czy paczki nadrzędne dopuszczają już poprawione
    wersje (wtedy aktualizacja i usunięcie wyjątków); jeśli nie — świadomie przedłuż z nową datą i aktualnym
    uzasadnieniem.

## Dependabot a `packages.lock.json` (NuGet)
Dependabot aktualizuje `packages.lock.json` razem z wersją paczki (sprawdzone na #34). Gdyby kiedyś tego nie zrobił
(PR pada na `--locked-mode`, NU1004), naprawa ręczna na gałęzi PR-a: `dotnet restore --force-evaluate`, commit
zmienionych `packages.lock.json`, push. Bez automatu: workflow z prawem zapisu uruchamiany przez PR to ryzyko
w publicznym repo.

## Zasady dla każdego PR
- Nowa zależność tylko za zgodą Grzegorza; sprawdź nazwę, wydawcę, liczbę pobrań i datę pierwszej wersji.
- Żadnych sekretów w kodzie, logach, zrzutach i opisach PR.
- Nowy endpoint: uprawnienie w kontrolerze + test izolacji przestrzeni.
- Treść z zewnątrz (klient, AI, API platform) renderowana bez surowego HTML.
