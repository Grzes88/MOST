# Praca z narzędziami AI w MOST

Zasady projektu są w [`AGENTS.md`](../AGENTS.md) i nie zależą od narzędzia. Ten plik mówi, **co ich pilnuje** w którym
narzędziu i jak zacząć pracę z innym niż Claude Code. Stan dokumentacji narzędzi: 2026-12-11.

## Dostęp: jakie narzędzie do czego

Z pełnym dostępem (w tym `az`) pracuje tylko narzędzie, w którym ustawiono odpowiednik reguł `deny`/`ask`
z `.claude/settings.json`, co najmniej dla trzech obszarów:

| Obszar | Wymagana reguła |
|---|---|
| Azure | `az` zawsze pyta, `az … delete` zabronione |
| Paczki | `npm install <paczka>`, `npm i`, `npm add`, `dotnet add package` zawsze pytają |
| Sekrety | brak odczytu `.env*`, kluczy, `~/.azure`, `~/.ssh`, `.git-credentials`, konfiguracji `gh`, user-secrets |

**Bez takich reguł** narzędzie pracuje tylko przez PR: zmienia pliki na własnej gałęzi, a wynik ocenia się w przeglądzie
PR-a. Nie dostaje `az`: uruchamiaj je w środowisku bez zalogowanego Azure CLI i bez sekretów (osobne konto systemowe,
kontener albo wersja chmurowa narzędzia). Sama instrukcja w `AGENTS.md` nie jest zabezpieczeniem.

Dziś reguły są w repozytorium tylko dla Claude Code. Każde inne narzędzie zaczyna więc od trybu „tylko PR”.

## Kiedy agent pyta o zgodę

Pytanie, które pojawia się przy każdym rutynowym kroku, człowiek zatwierdza bez czytania, więc w praktyce nie chroni.
Pytamy tylko tam, gdzie człowiek realnie czyta pytanie: o akcje kosztowne, publiczne poza zwykłym PR-em albo
nieodwracalne. Twarde blokady są w hookach, a każdą zmianę i tak ogląda się w przeglądzie PR.

| Polecenie | Pyta? | Powód |
|---|---|---|
| `git push` na gałąź roboczą | nie | hooki blokują `develop`/`master`, force i `--no-verify`, a wynik widać w PR |
| `git push` `release/*` i tagów | tak | wydanie |
| `git branch -d/-D`, `git restore`, `git checkout --` | nie | lokalne, a scalone gałęzie są na GitHubie |
| `git rm` | nie | usuwa tylko pliki śledzone w repo, każdy da się przywrócić z gita |
| `git rm -f` / `git rm -rf` | tak | kasuje niezacommitowane zmiany |
| `rm` / `Remove-Item` (i aliasy) | tak | wzorce nie ograniczą ścieżki do repo |
| zapisy `gh pr` i `gh issue` (z etykietami) | nie | publiczne, ale w ramach zadania i odwracalne; `gotowe` blokuje hook, `gh pr merge` jest w `deny` |
| `gh pr create` do `master` | tak | PR wydania |
| `gh issue delete` / `transfer` / `develop` | tak | nieodwracalne albo tworzą gałąź na GitHubie |
| `gh api` | tak | dowolny zapis |
| `gh release`, `gh workflow run`, `gh run rerun/cancel` | tak | wydanie albo wdrożenie |
| `gh label create/edit/delete` | tak | zmiana etykiet w repozytorium |
| `gh auth` / `gh repo` / `gh secret` | tak | konto, sekrety i ustawienia repozytorium |
| `az` | tak | zasoby i koszty chmurowe (`az … delete` zabronione) |
| nowe paczki (`npm install`/`i`/`add`, `dotnet add package`) | tak | ryzyko łańcucha dostaw |
| `git reset --hard`, `git clean`, `git stash drop`, `git switch -f` | tak | kasują niezacommitowaną pracę i rzadko są potrzebne |
| edycja `.claude/**`, `.githooks/**`, `.mcp.json` | tak | zmiana narzędzi i zabezpieczeń agenta |

**Ograniczenia:** reguły w `.claude/settings.json` to wzorce tekstu. Gołe `git push` (bez argumentów) wykonane na
gałęzi `release/*` nie zapyta, bo wzorce nie widzą bieżącej gałęzi (push na `develop`/`master` i tak blokują hooki).
Wzorzec `gh pr create *master*` zapyta też, gdy słowo „master” jest w tytule PR-a. Kombinacje flag typu `git rm -rqf`
nie są wyłapywane przez proste wzorce `*-f*`/`*-rf*`.

## Co gdzie działa

| | Claude Code | Codex | OpenCode | Antigravity | Gemini CLI | Cursor | Aider |
|---|---|---|---|---|---|---|---|
| Instrukcje `AGENTS.md` | przez `CLAUDE.md` (`@AGENTS.md`) | tak | tak | tak | przez `.gemini/settings.json` | tak ¹ | przez `.aider.conf.yml` |
| Skille | `.claude/skills/` (kopia) | `.agents/skills/` | `.agents/skills/` ² | `.agents/skills/` | nie sprawdzono | `.agents/skills/` ² | brak: wskaż plik w rozmowie |
| Hooki gita (`.githooks/`) | tak ³ | tak ³ | tak ³ | tak ³ | tak ³ | tak ³ | tak ³ ⁴ |
| CI „Agent rules” | tak | tak | tak | tak | tak | tak | tak |
| Rulesety GitHuba | tak | tak | tak | tak | tak | tak | tak |
| Reguły poleceń w repo | `.claude/settings.json` + hooki | brak | brak | brak | brak | brak | brak |
| Gdzie je ustawić | gotowe | `.codex/rules/*.rules` (`forbidden`/`prompt`/`allow`) | `opencode.json` (`deny`/`ask`/`allow`) | ustawienia aplikacji, CLI: `~/.gemini/antigravity-cli/settings.json` | nie sprawdzono | nie sprawdzono | nie znaleziono |

¹ Według listy na [agents.md](https://agents.md/); dokumentacji reguł Cursora nie udało się otworzyć.
² Czytają też `.claude/skills/`, więc skill może być widoczny dwa razy; treść jest ta sama.
³ Po `npm run agents:setup` w danym klonie. Wersja chmurowa narzędzia ma własny klon, zwykle bez hooków — wtedy zostaje CI.
⁴ Aider domyślnie pomija hooki i dopisuje autorstwo AI; wyłącza to `.aider.conf.yml`.

Limity pliku z instrukcjami: Antigravity ucina plik po 24 000 bajtów, Codex przestaje dokładać pliki po 32 KiB. Dlatego
`AGENTS.md` ma mniej niż 24 000 bajtów (pilnuje test), a wzorce są w `docs/backend.md` i `docs/frontend.md`.

## Warstwy ochrony

| Warstwa | Czego pilnuje | Czy da się ominąć |
|---|---|---|
| `AGENTS.md`, skille | wszystkich zasad | tak, to tylko tekst |
| Reguły narzędzia (Claude Code) | zgody na polecenia, sekretów, `az`, etykiety `gotowe`, `gh pr merge` | działają tylko w tym narzędziu |
| Hooki gita | autora, dopisków AI, pushu na `develop`/`master`, wymuszonego pushu | tak: `--no-verify` albo klon bez `agents:setup` |
| CI „Agent rules” | autora i wiadomości wszystkich commitów, kopii skilli, testów hooków | patrz niżej |
| Rulesety GitHuba | zmian w `develop`, `release/**` i `master` tylko przez PR z zielonymi checkami | nie, póki nikt nie zmieni samych rulesetów |
| Przegląd PR-a przez Grzegorza | wszystkiego, także zmian w powyższych | — |

Reguły commitów i pushy są w jednym miejscu: `.githooks/lib/git-rules.mjs`. Używają ich hooki gita, hook Claude Code
(`.claude/hooks/guard-shell.mjs`) i CI (`scripts/agents/check-commits.mjs`).

### Hooki gita

- `pre-commit` sprawdza autora (także z `--author` i `-c user.email=…`), `commit-msg` dopiski o autorstwie AI.
- `pre-push` blokuje `develop` i `master`. Git nie przekazuje mu flag, więc wymuszony push poznaje po skutku: commit na
  GitHubie nie jest przodkiem wysyłanego. Blokuje też przesunięcie istniejącego tagu.
- Obowiązują każdego w tym klonie, także commity i pushe robione ręcznie.

### CI „Agent rules”

Workflow `.github/workflows/agent-rules.yml`:

- Działa na każdym PR do `develop`, `master` i `release/**`, **bez filtrów ścieżek**: wymagany check, który się nie
  uruchomi, blokuje scalenie. Działa też po pushu do `develop` i `master`, bo gałąź `release/**` można utworzyć tylko
  z commita, który przeszedł wymagane checki.
- Wyzwalacz `pull_request` (nie `pull_request_target`), uprawnienia tylko `contents: read`, bez sekretów.
- **Sprawdzarka commitów pochodzi z gałęzi bazowej** (osobny checkout `base.sha` obok), a commity z PR-a. PR, który
  zmienia `check-commits.mjs` albo `git-rules.mjs`, jest więc oceniany według dotychczasowych reguł; nowe działają
  dopiero po scaleniu.
- Gdy gałąź bazowa nie ma jeszcze sprawdzarki, job używa wersji z PR-a i pokazuje ostrzeżenie. Dotyczy to tylko PR-a,
  który ją dodaje, i pierwszego wydania po nim.
- Wyjątki: commity utworzone przez GitHuba dla `Grzes88` (squash, merge commit, „Update branch”) oraz commity
  `dependabot[bot]` utworzone przez GitHuba — ich wiadomości nie są sprawdzane, bo cytują cudze opisy wydań.

Czego CI nie gwarantuje: plik workflow przy `pull_request` pochodzi z PR-a, a synchronizację skilli i testy uruchamia
wersja z PR-a, więc **zmiany w `.github/workflows/`, `.githooks/` i `scripts/agents/` zawsze obejrzyj w przeglądzie**.
Autora commita można też podrobić. To ochrona przed pomyłką, nie przed atakiem.

## Pierwsze uruchomienie z innym narzędziem

1. Node.js 24 w `PATH`, potem w głównym katalogu:

   ```bash
   npm run agents:setup
   ```

   Skrypt ustawia `core.hooksPath = .githooks` w tym klonie i ostrzega, gdy autor commitów jest inny niż wymagany.
2. Ustal dostęp (sekcja „Dostęp”): reguły `deny`/`ask` albo tryb „tylko PR” bez `az` i sekretów.
3. Dodaj serwery MCP z `AGENTS.md`, „Narzędzia agenta” (każde narzędzie ma na to własny plik; `.mcp.json` czyta
   Claude Code).
4. Zapytaj narzędzie, jaki jest wymagany autor commitów i co trzeba przeczytać przed zmianą w `src/`. Gdy nie wie, nie
   wczytało `AGENTS.md`.

Nowe narzędzie wymaga osobnego pliku wskazującego `AGENTS.md`? Dodaj minimalny wskaźnik, bez kopiowania treści, i dopisz
kolumnę w tabeli wyżej.

## Zmiany w zasadach i skillach

- **Zasady:** tylko `AGENTS.md` (albo `docs/backend.md`, `docs/frontend.md`). W `CLAUDE.md` zostają wyłącznie ustawienia
  Claude Code.
- **Skille:** edytuj `.agents/skills/<nazwa>/SKILL.md`, uruchom `npm run agents:sync` i zacommituj oba katalogi. To kopie,
  nie symlinki, bo te na Windows wymagają dodatkowych uprawnień. Pola frontmattera spoza standardu odrzuca test.
- **Sprawdzenie:** `npm run agents:check` (kopia skilli) i `npm run agents:test` (hooki, reguły, instrukcje).
- Główny `package.json` zawiera tylko te skrypty: bez zależności, bez `workspaces` i bez wpisu w `dependabot.yml`. Panel ma
  własny w `web/admin`.

## Gdy CI odrzuci commit

Historii wysłanej gałęzi nie przepisujemy (wymuszony push jest zablokowany). Utwórz nową gałąź od `develop`, przenieś
zmiany bez commitów i otwórz nowy PR:

```bash
git switch -c <typ>/<opis>-2 origin/develop
git merge --squash <stara-gałąź>
git commit -m "<typ>: <opis>"
```

## Źródła

[agents.md](https://agents.md/) · [Agent Skills](https://agentskills.io/specification) ·
[Claude Code](https://code.claude.com/docs/en/memory) ·
[Codex: instrukcje](https://learn.chatgpt.com/docs/agent-configuration/agents-md) i
[reguły](https://learn.chatgpt.com/docs/agent-configuration/rules) ·
[OpenCode: reguły](https://opencode.ai/docs/rules/), [skille](https://opencode.ai/docs/skills/) i
[uprawnienia](https://opencode.ai/docs/permissions/) ·
[Antigravity: reguły](https://antigravity.google/docs/rules-workflows), [skille](https://antigravity.google/docs/skills) i
[uprawnienia](https://antigravity.google/docs/permissions) ·
[Gemini CLI](https://geminicli.com/docs/cli/gemini-md/) · [Cursor: skille](https://cursor.com/docs/skills) ·
[Aider](https://aider.chat/docs/config/aider_conf.html)
