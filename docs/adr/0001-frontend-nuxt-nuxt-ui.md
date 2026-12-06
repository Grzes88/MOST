# ADR 0001 — Front: Nuxt 4 + Nuxt UI

Status: przyjęta · 12.2026 · spec `docs/specs/004-fundament-frontu.md`
Zasady wynikające z decyzji: `docs/frontend.md`.

## Kontekst

Panel MOST (`web/admin`, spec 002d) powstał jako Vue 3 + Vite + Vue Router z ręcznie pisanymi komponentami i stylami.
Przed nim są kolejne moduły (Przepisy, Statystyki, Social) i fronty klientów (Blog, Wizytówka), które muszą być
renderowane po stronie serwera (SEO, szybkie pierwsze wyświetlenie). Potrzebujemy:

- jednego sposobu budowania frontu dla panelu i frontów klientów (te same konwencje dla ludzi i agentów),
- gotowej, dostępnej biblioteki komponentów (tabele, formularze z walidacją, okna, układ dashboardu), żeby nie
  pisać i nie utrzymywać własnych,
- struktury, która rośnie modułami (każdy moduł MOST ma swoje strony, komponenty, tłumaczenia i pozycje menu),
- statycznego hostingu panelu na Azure Static Web Apps (spec 003) i CSP bez `'unsafe-inline'`.

## Decyzja

- **Nuxt 4** dla wszystkich frontów w `web/`. Panel jako SPA (`ssr: false`, `nuxt generate` → statyczna powłoka
  na Static Web Apps); fronty klientów później jako SSR na tych samych konwencjach.
- **Nuxt UI v4** jako biblioteka komponentów (Reka UI, Tailwind CSS v4, Tailwind Variants), motyw w
  `app.config.ts` i `@theme`.
- Moduły MOST jako **warstwy Nuxta** w `layers/<moduł>/` (rejestrują się same; menu z `app.config.ts`).
- Wokół: `@nuxtjs/i18n` (`no_prefix`, pliki per warstwa), Pinia, Zod w `UForm`, Vitest + `@nuxt/test-utils`,
  `@nuxt/eslint`, `@nuxt/fonts` (czcionki z własnego originu).
- Logika sesji (`SessionManager` z 002d/003b) przeniesiona bez zmian zachowania; zmienia się tylko podłączenie
  (plugin + `useApi()`).

## Rozważone

| Opcja | Za | Przeciw |
|---|---|---|
| **Zostać przy Vue + Vite** (i dopisać komponenty) | Brak migracji; mniej zależności; pełna kontrola nad HTML (najłatwiejsze CSP). | Każdy komponent (tabela, select z wyszukiwaniem, okno, toast, formularz) do napisania i utrzymania, z dostępnością. Routing, layouty, middleware, i18n i podział na moduły — własne rozwiązania. Fronty klientów i tak wymagają SSR, więc powstałby drugi, inny stos. |
| **PrimeVue** (na Vue + Vite albo Nuxt) | Bardzo duży zestaw komponentów (DataTable, formularze), tryb „unstyled” z Tailwindem. | Motyw i warianty po swojemu (presety/pass-through), mniej spójny z Tailwindem v4 niż Nuxt UI; nie jest biblioteką Nuxta — integracja z jego konwencjami (auto-import, i18n, `app.config`) mniej naturalna; większa paczka. |
| **Vuetify** | Dojrzały, kompletny Material Design, dobry w panelach. | Narzuca wygląd Material, sprzeczny z makietami (własne kolory, typografia, karty); motyw przez SASS/zmienne Vuetify zamiast Tailwinda; cięższy; dla frontów klientów (Blog) wygląd Material byłby niepożądany. |
| **Nuxt 4 + Nuxt UI** (wybrane) | Oficjalna biblioteka Nuxta (MIT), komponenty dashboardu i formularzy z walidacją (Standard Schema), dostępność z Reka UI, motyw w jednym miejscu; te same konwencje dla panelu (SPA) i frontów (SSR); warstwy = moduły; testy przez `@nuxt/test-utils`. | Migracja panelu; więcej zależności; Nuxt UI wstrzykuje style i skrypty inline (kolory, ikony, tryb ciemny) — trzeba je wyłączyć lub zastąpić pod CSP (`docs/frontend.md`, „CSP”). |

## Konsekwencje

- Panel buduje się `npm run generate`; wynik w `.output/public`, adres API z `NUXT_PUBLIC_API_BASE`
  (`deploy.yml`). Job CI „Admin panel (Vue)” zachowuje nazwę (wymagany check), zmieniają się kroki
  (lint, locale, testy, typecheck, generate).
- CSP zostaje bez `'unsafe-inline'`; jedyne poluzowanie to skrót sha256 skryptu konfiguracji Nuxta w `script-src`,
  liczony przy budowaniu. Każda nowa biblioteka, która dodaje treść inline, wymaga sprawdzenia w przeglądarce.
- Wygląd z makiet opisany tokenami; nowe ekrany korzystają z komponentów Nuxt UI, a nie z własnych styli.
- Nowy moduł MOST = nowy katalog w `layers/` (strony, komponenty, tłumaczenia, pozycje menu) bez zmian w powłoce.
- Aktualizacje Nuxt/Nuxt UI (wersje zablokowane dokładnie) robimy świadomie, z ponownym sprawdzeniem CSP.
- Fronty klientów (spec 006+) dostaną własne aplikacje w `web/` na tych samych konwencjach (SSR, własne kolory
  tą samą drogą co panel).
