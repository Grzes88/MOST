# Bezpieczeństwo MOST — stan i plan

Żywa lista: co już chroni system, czego brakuje i w jakiej kolejności to wprowadzamy. Aktualizuj ją w każdym PR, który coś tu zmienia.

## Już jest
- Panel: CSP bez `unsafe-inline` (hashe skryptów), `X-Frame-Options: DENY`, `Referrer-Policy`.
- Logowanie: blokada konta po 5 nieudanych próbach na 15 min; limity żądań (logowanie, odświeżanie, zmiana hasła, Delivery 120/min na IP).
- Workflow: minimalne `permissions`, `deploy.yml` z `permissions: {}` i dwoma zatwierdzeniami (środowisko `production`), OIDC do Azure (bez haseł w GitHub).
- Azure: sekrety w Key Vault; Storage bez kluczy konta, tylko HTTPS/TLS 1.2; dashboard Hangfire niewystawiony.
- Dane: izolacja przestrzeni pokryta testami; jednakowe 404 w Delivery; ciasteczka tylko hosta.
- Czcionki z własnej domeny (bez zewnętrznych zapytań).
- Narzędzia agenta (`.claude/`): hooki blokują wymuszony push, push na `develop`/`master`, `gh pr merge`, commity z innym autorem; reguły `deny` na pliki z sekretami.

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
### Teraz — `chore(security)`
- Dependabot (npm, NuGet, akcje, Docker) z grupowaniem i `cooldown`.
- Skan podatności w CI: npm (high/critical = błąd, wyjątki z datą wygaśnięcia), NuGet Audit.
- Akcje GitHub przypięte do SHA commita.
- Pliki blokady NuGet (`packages.lock.json`, tryb `--locked-mode` w CI).
- Agent: `az`, zapisujące `gh` i instalacja nowych paczek na liście `ask`; nowa paczka tylko za zgodą, z weryfikacją nazwy.
- `SECURITY.md` (zgłaszanie podatności przez prywatne zgłoszenia GitHub).

### Ręcznie (Grzegorz)
- GitHub → Settings → Security: secret scanning + push protection, Dependabot alerts, private vulnerability reporting; Actions: zatwierdzanie workflow od obcych kontrybutorów.
- Passkey lub klucz sprzętowy (nie SMS) na GitHub, Azure, Spaceship, Gmail; kody zapasowe offline.

### Wkrótce (004b / 006d)
- CodeQL (C#, JS/TS).
- Alerty Azure Monitor: 5xx, nieudana kopia, CPU B1ms, nieudane logowania, anomalia kosztów.
- Dziennik audytu działań operatora (m.in. „Wejdź jako klient”, uprawnienia, domeny).
- Procedura usuwania zasobów: najpierw rekord DNS, potem zasób.
- Osobny użytkownik bazy dla aplikacji (nie admin); wymuszona zmiana hasła tymczasowego; unieważnianie access tokenów.
- CDN dla zdjęć, gdy ruch urośnie.

### Przed pierwszym prawdziwym klientem
Przegląd według OWASP ASVS poziom 1; umowa powierzenia danych (RODO) i rejestr czynności przetwarzania; test odtworzenia kopii; polityka prywatności panelu.

## Zasady dla każdego PR
- Nowa zależność tylko za zgodą Grzegorza; sprawdź nazwę, wydawcę, liczbę pobrań i datę pierwszej wersji.
- Żadnych sekretów w kodzie, logach, zrzutach i opisach PR.
- Nowy endpoint: uprawnienie w kontrolerze + test izolacji przestrzeni.
- Treść z zewnątrz (klient, AI, API platform) renderowana bez surowego HTML.
