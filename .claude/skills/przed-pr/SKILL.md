---
name: przed-pr
description: Lista kontrolna przed otwarciem pull requesta w MOST — build i testy .NET, lint, typecheck, check:locales, Vitest, generate, zrzuty, autor commitów, tytuł i opis PR. Użyj przed gh pr create.
---

# Przed PR

Wszystko musi przejść lokalnie; CI powtarza to samo (`.github/workflows/ci.yml`).

## Backend (gdy zmieniony `src/` albo `tests/`)

- [ ] `dotnet build` — bez ostrzeżeń (`TreatWarningsAsErrors`).
- [ ] `dotnet test` — jednostkowe, architektury, integracyjne (Docker musi działać).
- [ ] Zmiana modelu EF ma migrację (CI: `dotnet ef migrations has-pending-model-changes`).
- [ ] Nowe kody błędów mają wpis w każdym `Messages*.resx`.

## Panel (gdy zmieniony `web/`) — w `web/admin`

- [ ] `npm run lint`
- [ ] `npm run typecheck`
- [ ] `npm run check:locales`
- [ ] `npm run test`
- [ ] `npm run generate`
- [ ] Zmieniony ekran: skill `zrzuty` — `docs/screenshots/<spec>/…-390.jpg`, `…-1440.jpg`, 360 px bez przewijania.

## Narzędzia agenta (gdy zmienione `.claude/`)

- [ ] `node --test ".claude/hooks/test/*.test.mjs"`

## Commity i PR

- [ ] Autor każdego commita: `Grzegorz Bączek <98987181+Grzes88@users.noreply.github.com>` (`git log --format="%an <%ae>"`);
      bez dopisków „Co-Authored-By: Claude” i „Generated with” (pilnuje hook `guard-shell.mjs`).
- [ ] Conventional Commits po angielsku, tryb rozkazujący, małe logiczne commity.
- [ ] Gałąź od aktualnego `develop`; nigdy push na `develop`/`master`, nigdy `--force`.
- [ ] `gh pr create --base develop`, tytuł `<typ>(<nr specyfikacji>): <opis>` po angielsku
      (bez specyfikacji: zakres modułu).
- [ ] Opis po polsku: co i dlaczego, link do specyfikacji, jak sprawdzić, zrzuty i wynik 360 px, co zostało otwarte,
      co odbiega od specyfikacji.
- [ ] PR kończący issue ma w opisie wiersz `Closes #<nr-issue>` (skill `zadanie`).
- [ ] Nie scalaj — PR scala Grzegorz (`gh pr merge` jest zablokowane).
