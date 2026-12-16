---
name: nowa-strona-panelu
description: Dodanie nowej strony do panelu MOST (web/admin) — trasa w mapie web/shared, definePageMeta, menu warstwy, tłumaczenia pl/en, testy i zrzuty. Użyj, zanim utworzysz plik w pages/ albo pozycję menu.
---

# Nowa strona panelu

Najpierw przeczytaj `docs/frontend.md` w całości (wymóg AGENTS.md). API Nuxt i Nuxt UI sprawdzaj w serwerach MCP
`nuxt` i `nuxt-ui`, zamiast zgadywać propsy i sloty.

## Lista kroków

1. **Trasa w mapie** — `web/shared/routes/map.ts`, grupa `panel`: `'<moduł>.<strona>': '/:workspace/<polski-adres>'`.
   Adres zawsze po polsku, parametry nazwane pełnie (`:workspace`, `:recipe`). `docs/frontend.md`, „Mapa tras”.
2. **Korzeń panelu?** Gdy pierwszy segment adresu jest stały (np. `/ustawienia`), dopisz go do
   `src/Most.Core/Entities/Workspaces/WorkspaceReservedSlugs.cs` (pilnuje `test/unit/routes.test.ts`).
3. **Plik strony** w warstwie modułu: `layers/<moduł>/app/pages/[workspace]/<nazwa-po-angielsku>.vue`
   (CRUD: `index.vue`, `new.vue`, `[obiekt].vue`).
   ```ts
   definePageMeta({ name: '<moduł>.<strona>', permission: { area: 'Content', action: 'View' } })
   ```
   Jeden element główny `<div class="flex flex-col gap-6">` + `<AppPageHeader>`. Strona cienka: dane przez
   `useApi()` i `useAsyncData`, logika w komponentach/utils. Linki tylko `useMostLink(nazwa, parametry)` —
   ścieżek-napisów nie piszemy (`most/no-route-strings`).
4. **Menu** — `layers/<moduł>/app/app.config.ts`, `most.navigation['<moduł>.<pozycja>']`: `label` (klucz i18n),
   `icon` (`i-lucide-…`), `route` (nazwa trasy), `menu: 'workspace'`, `order`, `permission`. Prefiks etykiety
   menu dopisz do wyjątków `no-unused-keys` w `eslint.config.mjs`.
5. **API** — metoda w `app/utils/api/client.ts`, typ w `utils/api/types.ts`, test w `test/unit/client.test.ts`.
6. **Formularz** — `UForm` + Zod, limity jak w walidatorze backendu, błędy API przez `apiFieldErrors` →
   `setErrors`; bez uprawnienia edycji `UForm :disabled`, przyciski ukryte. Pola 16 px na telefonie, długi formularz
   z paskiem „Zapisz” na dole poniżej `md` (`docs/frontend.md`, „Wzorce”).
7. **Teksty** — klucze z prefiksem modułu w `layers/<moduł>/i18n/locales/pl.json` i `en.json` (te same klucze),
   zero tekstu w szablonach. CSS tylko logiczny (`ms-*`, `pe-*`, `text-start`).
8. **Testy** (`test/nuxt/`, `mountSuspended`, `fakeApi`): render, główna ścieżka (wysyła właściwe dane), błąd z API
   (przy polu albo toast), brak uprawnienia. Teksty w testach po polsku (`usePolish()`).
9. **Dokumentacja** — tabela tras w `docs/frontend.md` i opis warstwy, jeśli doszła nowa.
10. **Sprawdzenie** — skill `przed-pr`, potem `zrzuty` (390/1440 px, 360 px bez przewijania).
