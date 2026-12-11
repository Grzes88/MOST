@AGENTS.md

# Tylko Claude Code

Wszystkie zasady projektu są w `AGENTS.md` (importowanym wyżej). Tu jest wyłącznie to, co dotyczy Claude Code; nowe
zasady dopisuj do `AGENTS.md`.

- **Serwery MCP:** `.mcp.json` (`nuxt`, `nuxt-ui`, `microsoft-learn`).
- **Skille:** `.claude/skills/` to kopia `.agents/skills/` — nie edytuj jej, użyj `npm run agents:sync`.
- **Hooki** (`.claude/hooks/`, Node, testy `npm run agents:test`):
  - `guard-shell.mjs` (przed poleceniem Bash/PowerShell) blokuje: commit innego autora i dopiski o autorstwie AI,
    `--no-verify`, zmianę `core.hooksPath`, push z `--force`/`--force-with-lease`/`+refspec`, push na `develop`
    i `master` (reguły wspólne z hookami gita: `.githooks/lib/git-rules.mjs`), a także `gh pr merge`, nadanie etykiety
    `gotowe` i zmianę samej etykiety (`gh issue`/`gh pr` z `--label`/`--add-label`, `gh label`, `gh api`) oraz zmianę
    plików narzędzi agenta z powłoki. Nieczytelne wejście też blokuje, a awarię samego hooka (błąd, brak Node,
    przekroczony czas) blokuje `"onFailure": "block"`;
  - `agent-files.mjs` (część `guard-shell.mjs`) rozpoznaje polecenia, które zapisują, przenoszą lub usuwają
    `.claude/settings.json`, `.claude/hooks/**`, `.githooks/**` albo `.mcp.json` (przekierowania, `sed -i`,
    `cp`/`mv`/`rm`, `Set-Content` itd., skrypty node/python, `git checkout`/`restore`). **Te pliki zmieniaj tylko
    narzędziem Edit/Write**, które pyta o zgodę; odczyt i `node --test` działają jak zwykle;
  - `format-web.mjs` (po Edit/Write) formatuje Prettierem zmieniony plik w `web/**`.
- **Uprawnienia** (`.claude/settings.json`, testy w `.claude/hooks/test/permissions.test.mjs`) wykonują zasady „Zgoda
  człowieka” z `AGENTS.md`. `deny` wygrywa z `ask`, a `ask` z `allow`, więc reguły `ask` wymieniają konkretne
  podpolecenia zapisujące, nie całe grupy typu `gh issue*`. Ustawienia osobiste: `.claude/settings.local.json`
  (poza repo).
