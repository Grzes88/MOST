---
name: wydanie
description: Wydanie MOST — gałąź release/vX.Y.Z z develop, PR do master (Create a merge commit), wdrożenie i gh release create. Użyj, gdy Grzegorz prosi o przygotowanie wydania.
---

# Wydanie

Pełna procedura: `docs/deploy.md`, krok 9 (i przykład wydania niżej w tym pliku). Tu skrót i pułapki.

## Kiedy

Dopiero gdy **wszystko, co ma wejść do wydania, jest już w `develop`** (PR-y scalone) i CI na tipie `develop` jest
zielone — ruleset wymaga, żeby commit gałęzi `release/**` przeszedł checki **Backend (.NET)**,
**Admin panel (Vue)** i **Agent rules**.
Numer wersji (vX.Y.Z) i zakres podaje Grzegorz; zapytaj, jeśli nie podał.

## Kroki

1. ```
   git fetch
   git switch -c release/vX.Y.Z origin/develop
   git push -u origin release/vX.Y.Z
   ```
   (push nowej gałęzi `release/*` jest dozwolony; pushe do istniejącej są zablokowane — poprawki do wydania idą
   PR-em do `release/vX.Y.Z`).
2. ```
   gh pr create --repo Grzes88/MOST --base master --head release/vX.Y.Z --title "chore(release): vX.Y.Z" --body "<opis po polsku: specyfikacje i PR-y w wydaniu>"
   ```
3. **Scala Grzegorz**, metodą **Create a merge commit** (nie squash) — tytuł merge commitu = tytuł PR. Agent nie
   scala (`gh pr merge` jest zablokowane).
4. Scalenie do `master` uruchamia `deploy.yml`; wdrożenie API i panelu zatwierdza Grzegorz w environmencie
   `production`.
5. **Po udanym wdrożeniu** (nie wcześniej) — tag i GitHub Release na sha wdrożonego commita:
   ```powershell
   $sha = gh api repos/Grzes88/MOST/commits/master --jq .sha
   gh release create vX.Y.Z --repo Grzes88/MOST --target $sha --title 'vX.Y.Z' --generate-notes
   ```

## Nie rób

- Nie scalaj `master` → `develop` po wydaniu (`docs/deploy.md`, krok 9, pkt 6).
- Nie twórz tagu przed wdrożeniem ani przy nieudanym wdrożeniu.
- Nie usuwaj gałęzi `release/*` (zostają jako historia; ruleset i tak nie pozwala).
- Nie pushuj na `develop`/`master` i nie używaj `--force` (hooki gita i rulesety).
