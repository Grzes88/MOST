---
name: zrzuty
description: Zrzuty ekranu panelu MOST do PR-a (390 i 1440 px, kontrola przewijania w poziomie na 360 px) z nuxt generate i lokalnego API. Użyj przy każdym PR zmieniającym ekran panelu (Definition of Done w CLAUDE.md).
---

# Zrzuty ekranu panelu

Wymóg: CLAUDE.md, „Definition of Done dla zmian w UI”; szerokości i zasady: `docs/frontend.md`, „Responsywność”.
Zrzuty robimy **ze zbudowanego panelu** (`nuxt generate`), nie z `npm run dev` — w dev na zrzutach jest przycisk
Nuxt DevTools.

## Kroki

1. Lokalne API działa (`docker compose up -d`, `dotnet run --project src/Most.Api`), są dane do pokazania
   (przestrzeń, przepisy). Skrypt odmawia pracy, gdy `MOST_DEV_API_URL` nie wskazuje na `localhost`, `127.0.0.1`
   albo `[::1]` (domyślnie `http://localhost:5080`).
2. Konto lokalne z dostępem do strony w zmiennych środowiskowych `MOST_SCREENSHOT_EMAIL` i
   `MOST_SCREENSHOT_PASSWORD` (ustawia je Grzegorz albo sesja testowa; nigdy w repo, nigdy w wypisanych poleceniach).
3. W `web/admin`:
   ```
   npm run generate
   npm run screenshots -- --spec 006b --route site.settings --param workspace=rondelek
   ```
   - `--route` to nazwa z `web/shared/routes/map.ts`, `--param` — parametry trasy (powtarzalne).
   - `--name blog-settings` zmienia nazwę pliku (domyślnie nazwa trasy z `-` zamiast `.`).
   - `--end` dodaje zrzut przewinięty do końca (`<nazwa>-<szerokość>-end.jpg`), np. pasek Zapisz na telefonie.
4. Pliki: `docs/screenshots/<spec>/<nazwa>-390.jpg`, `<nazwa>-1440.jpg`. Skrypt wypisuje wynik kontroli 360 px
   i kończy się kodem 1, gdy coś przewija się w poziomie — wtedy popraw ekran (`min-w-0`, `minmax(min(…,100%),1fr)`,
   stałe szerokości od `sm:`), a nie skrypt.
5. Obejrzyj zrzuty (Read na pliku .jpg). Stany, których skrypt nie pokaże (otwarte okno, szuflada menu, błąd pola),
   zrób w przeglądarce wbudowanej na `npm run preview`/serwerze skryptu i zapisz pod tą samą konwencją nazw.
6. W opisie PR: lista zrzutów i wynik „360 px: brak przewijania w poziomie”.

## Jak to działa

`web/admin/scripts/screenshots.mjs`: własny serwer `.output/public` (adres bez rozszerzenia → `index.html`, jak
`staticwebapp.config.json`; `/api` przekazywane do lokalnego API), `playwright-core` z przeglądarką systemu
(Edge, zapasowo Chrome — przeglądarek Playwrighta nie pobieramy), logowanie przez stronę logowania panelu.
Wymaga Node ≥ 24 (`.nvmrc`). E-mail i hasło nie trafiają do wyjścia, także w błędach.
