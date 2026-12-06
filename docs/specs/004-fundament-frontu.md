# 004 — Fundament frontu: panel na Nuxt 4 + Nuxt UI

**Cel:** jeden sposób budowania frontu w całym MOST — panel teraz, fronty klientów (Blog, Wizytówka) później —
oparty na oficjalnych konwencjach Nuxta, z gotową biblioteką komponentów i strukturą, która rośnie modułami,
a nie puchnącymi katalogami.
Wymaga: 002d (panel), 003 (wdrożenie: `deploy.yml`, Static Web App).
Status: szkic do akceptacji · 04.12.2026

Zakres: przeniesienie istniejącego panelu (`web/admin`) z Vue + Vite na Nuxt 4 w trybie SPA, z Nuxt UI,
**bez zmiany funkcji** (parytet), oraz spisanie konwencji w `docs/frontend.md`.
Poza zakresem: nowe ekrany i moduły (Przepisy to spec 005), szablon Blog (006), testy e2e w przeglądarce.

Numeracja dalej: 005 Przepisy (moduł Content, Delivery API) · 006 Szablon Blog (Nuxt SSR) · 007 Statystyki · 008 Social.

## Decyzje

| Obszar | Wybór | Dlaczego |
|---|---|---|
| Framework | **Nuxt 4**, `ssr: false` (SPA), budowany `nuxt generate` | Te same konwencje co przyszły Blog (Nuxt SSR); routing z plików, layouty, middleware, warstwy. Panel jest za logowaniem — SEO nie ma znaczenia, a statyczny hosting na Static Web Apps zostaje. |
| Komponenty UI | **Nuxt UI v4** (`@nuxt/ui`) | Oficjalna biblioteka Nuxta, darmowa (MIT), 125+ komponentów, gotowe komponenty dashboardu, formularze z walidacją, tabela; zbudowana na Reka UI (dostępność), Tailwind CSS v4 i Tailwind Variants. |
| Stylowanie | **Tailwind CSS v4** (przez Nuxt UI) + motyw w `app.config.ts` | Wygląd opisany klasami w szablonie, kolory i warianty komponentów w jednym miejscu. Fronty klientów dostaną własne kolory tą samą drogą. |
| Stan | **Pinia** (`@pinia/nuxt`) | Jak dziś; tylko stan współdzielony między stronami (sesja, bieżąca przestrzeń). |
| Tłumaczenia | **`@nuxtjs/i18n`** (v10), strategia `no_prefix`, pliki per warstwa | Adresy bez prefiksu języka (jak dziś); każdy moduł trzyma swoje tłumaczenia; Nuxt UI sam podąża za bieżącym językiem. |
| Walidacja formularzy | **Zod** (Standard Schema) w `UForm` | Nuxt UI nie zawiera biblioteki walidacji — trzeba wybrać jedną; Zod jest najbardziej znany (także agentom). Błędy z API mapowane na pola przez `setErrors`. |
| Testy | **Vitest + `@nuxt/test-utils`**, projekty `unit` i `nuxt` | Zalecany układ Nuxta 4: logika bez Nuxta w środowisku `node`, komponenty i strony przez `mountSuspended` w środowisku `nuxt`. |
| Moduły MOST | **Warstwy Nuxta** w `layers/<moduł>/` | Warstwy z katalogu `layers/` rejestrują się same; każda ma własne strony, komponenty, composables i tłumaczenia — „panel z modułów” wprost w strukturze. |
| Katalog | zostaje **`web/admin`** | Job CI „Admin panel (Vue)” jest wymaganym checkiem — nazwa joba i katalog bez zmian, zmieniają się tylko polecenia w środku. |

## Struktura

```
web/admin/
├── nuxt.config.ts                 # ssr: false, moduły, i18n, runtimeConfig, hook prerender (tylko powłoka SPA)
├── app/
│   ├── app.vue                    # <UApp> + <NuxtLayout> + <NuxtPage>
│   ├── app.config.ts              # motyw Nuxt UI (kolory, warianty), wspólna konfiguracja nawigacji
│   ├── error.vue                  # 404 / błędy nieobsłużone
│   ├── spa-loading-template.html  # ekran ładowania SPA
│   ├── assets/css/main.css        # @import "tailwindcss"; @import "@nuxt/ui";
│   ├── layouts/
│   │   ├── default.vue            # panel przestrzeni: sidebar + górny pasek + treść
│   │   ├── operator.vue           # Centrum operatora: sidebar z sekcjami + górny pasek
│   │   └── auth.vue               # logowanie (bez menu)
│   ├── middleware/
│   │   └── auth.global.ts         # sesja, operator, uprawnienia z definePageMeta
│   ├── pages/
│   │   ├── index.vue              # start / wybór przestrzeni
│   │   ├── sign-in.vue
│   │   ├── forbidden.vue
│   │   └── w/[workspaceId].vue    # układ przestrzeni (<NuxtPage />)
│   ├── components/
│   │   ├── app/                   # elementy powłoki: AppSidebar, AppUserMenu, AppLanguageSwitcher, AppApiStatus
│   │   └── workspace/             # WorkspaceSwitcher
│   ├── composables/               # useApi, useApiError, useSession, usePermissions, useNavigation
│   ├── stores/                    # session.ts, workspace.ts (Pinia)
│   ├── plugins/                   # api.client.ts — instancja klienta API (SessionManager)
│   └── utils/                     # czyste funkcje: redirect, slug, api/ (SessionManager, błędy, baseUrl, paging)
├── i18n/locales/                  # pl.json, en.json — powłoka (logowanie, menu, błędy ogólne)
├── layers/
│   ├── workspaces/                # strona główna przestrzeni, członkowie
│   │   ├── nuxt.config.ts
│   │   ├── app/pages/w/[workspaceId]/index.vue
│   │   ├── app/pages/w/[workspaceId]/members.vue
│   │   ├── app/components/member/ (MemberTable.vue, MemberAddForm.vue, MemberRoleSelect.vue)
│   │   ├── app/app.config.ts      # pozycje menu modułu
│   │   └── i18n/locales/          # pl.json, en.json modułu
│   └── operator/                  # Centrum operatora
│       ├── app/pages/operator/workspaces.vue
│       ├── app/pages/operator/users/new.vue
│       ├── app/components/operator/ (OperatorWorkspaceTable.vue, OperatorNewWorkspaceForm.vue, OperatorOwnerPicker.vue)
│       ├── app/app.config.ts
│       └── i18n/locales/
├── public/staticwebapp.config.json
└── test/
    ├── unit/                      # node: SessionManager, redirect, slug, baseUrl, reguła liczby mnogiej
    └── nuxt/                      # komponenty i strony: mountSuspended
```

Nazwy, ścieżki i podział komponentów są wiążące co do zasady; dokładne nazwy plików agent może dopasować,
trzymając się konwencji niżej.

## Konwencje (treść `docs/frontend.md`)

### Strony i routing
- Adres wynika z pliku w `pages/`: `index.vue` — lista/start, `new.vue` — dodawanie, `[id].vue` — szczegóły/edycja
  (zawsze w tym układzie dla CRUD). Parametry: `[workspaceId]`, `[recipeId]` — pełne nazwy, nie `[id]`, gdy w ścieżce
  jest więcej niż jeden.
- Trasa zagnieżdżona: `parent.vue` + katalog `parent/`, rodzic renderuje `<NuxtPage />` (układ przestrzeni).
- Strony są **cienkie**: pobranie danych (composable), złożenie komponentów, `definePageMeta`. Bez logiki biznesowej
  i bez bezpośrednich wywołań `fetch`.
- `definePageMeta({ layout, public, operator, permission: { area, action } })` — typy rozszerzają `PageMeta`;
  jedyne miejsce opisu dostępu do strony. Sprawdza je `middleware/auth.global.ts`.

### Komponenty
- Katalog = domena (`member/`, `workspace/`, `recipe/`), **nazwa pliku = pełna nazwa komponentu** (`MemberTable.vue`
  w `member/` → `<MemberTable />`). Bez importów — auto-import Nuxta.
- Najpierw komponent Nuxt UI (`UButton`, `UTable`, `UForm`, `UModal`, `USelectMenu`, `UBadge`…), własny tylko gdy
  składa kilka elementów w coś domenowego. Bez kopiowania styli Nuxt UI — warianty w `app.config.ts`.
- Komponent nie woła API; dostaje dane przez props, oddaje zdarzenia (`emit`). Wyjątek: komponenty powłoki.
- `<script setup lang="ts">`, `defineProps` z typami, `defineModel` dla v-model.

### Dane i API
- Jeden klient API (`SessionManager` z 002d/003b — logika sesji bez zmian: single-flight refresh, Web Locks,
  BroadcastChannel, `credentials: 'include'`) tworzony w pluginie i udostępniany przez `useApi()`.
- Adres API: `runtimeConfig.public.apiBase` (zmienna `NUXT_PUBLIC_API_BASE` w czasie budowania; pusta = ścieżki
  względne + `devProxy` w trybie dev).
- Pobieranie na stronie: `useAsyncData(klucz, () => api…)` — stany ładowania/błędu z jednego miejsca.
- Błędy API (kody z 001) → komunikat z i18n przez `useApiError`; w formularzach błędy pól przez `form.setErrors`.
- Powiadomienia o sukcesie/błędzie: `useToast()` z Nuxt UI.

### Formularze
- `UForm` + schemat Zod + `state` (reactive). Schemat w tym samym pliku co formularz albo w `utils/schemas/`,
  komunikaty walidacji kluczami i18n (nie tekstem).
- Te same limity co backend (np. nazwa przestrzeni 3–80, slug a–z0–9-) — źródło prawdy to specyfikacja modułu.

### Stan
- Pinia tylko dla stanu współdzielonego między stronami (sesja, przestrzeń, uprawnienia). Stan ekranu — lokalnie
  w komponencie/composable.

### Tłumaczenia
- Klucze per moduł z prefiksem modułu (`members.*`, `operator.*`, `shell.*`); pliki w `i18n/locales/` warstwy.
- Kolejność wyboru języka jak dziś: profil użytkownika → zapamiętany wybór → język przeglądarki → `en`.
  Polska reguła liczby mnogiej zostaje.
- `npm run check:locales` sprawdza zgodność kluczy `pl`/`en` **we wszystkich warstwach**.

### Moduły (warstwy)
- Nowy moduł MOST = `layers/<moduł>/` z `nuxt.config.ts` (może być pusty), `app/pages`, `app/components/<domena>/`,
  `app/composables`, `app/app.config.ts` (pozycje menu), `i18n/locales/`.
- Menu: każda warstwa dopisuje pozycje w `app.config.ts` (`most.navigation`: etykieta i18n, ikona, ścieżka,
  wymagane uprawnienie); powłoka scala je i filtruje po uprawnieniach z API. Kolejność pozycji — pole `order`.
- Warstwa nie importuje plików innej warstwy ścieżką względną; wspólne rzeczy są w głównym `app/`.

### Testy
- `test/unit` (node): czysta logika. `test/nuxt` (środowisko `nuxt`): komponenty i strony przez `mountSuspended`,
  mocki auto-importów przez `mockNuxtImport`.
- Każdy ekran: przynajmniej render + główna ścieżka (np. wysłanie formularza woła API z właściwymi danymi)
  + obsługa błędu z API.

## Wygląd — zgodnie z makietami
Punkt odniesienia: artefakt „Blog kulinarny – makiety frontu i panelu admina” (`docs/vision.md`, „Makiety”),
ekrany `AdminDashboard`, `OpKlienci`, `OpUzytkownicy`, `OpPulpit`. Makieta wyznacza wygląd, specyfikacja — zakres
(budujemy tylko ekrany istniejących funkcji; pozycje menu modułów, których jeszcze nie ma, **nie** są pokazywane).

### Tokeny (motyw Nuxt UI w `app.config.ts` + `@theme` w `main.css`)
| Rola | Wartość z makiety |
|---|---|
| Kolor główny (`primary`) | zieleń `#1F5C43` (hover `#14402E`) — własna skala 50–950 zbudowana wokół tej wartości |
| Neutralny (`neutral`) | ciepłe szarości: tło strony `#F6F5F1`, obramowania `#E6E4DE` / `#D5D2CA`, tekst `#1B1F1C`, tekst pomocniczy `#5B635E` |
| Sidebar panelu klienta | `#14211B`, aktywna pozycja `#24362D`, tekst nieaktywny `#B9C7BF` |
| Sidebar Centrum operatora | `#101A15`, aktywna pozycja `#22352B`, nagłówki sekcji `#7F9488`, akcent `#8FD3AE` |
| Stany | sukces `#2F9E62`, ostrzeżenie `#D97706`, błąd `#B42318`, akcent pomarańczowy `#C2410C` |
| Tła pomocnicze | znaczniki/pigułki `#F3F6F2` |
| Typografia | nagłówki **Bricolage Grotesque** 600/700 (H1 32 px), tekst **Inter** 400/500/600 (15 px) — przez `@nuxt/fonts`, **hostowane lokalnie** (bez Google Fonts w przeglądarce — CSP) |
| Kształty | kontrolki 44 px wysokości, promień 10 px; karty białe, obramowanie 1 px, promień 14 px; odstęp treści 28/32 px |

Tryb ciemny: **wyłączony** (makiety są jasne) — `colorMode: false` albo wymuszony jasny; do rozważenia później.

### Układy
- **Panel przestrzeni** (`layouts/default.vue`): ciemny sidebar z nazwą przestrzeni i znacznikiem „ADMIN”,
  pozycje menu z warstw (dziś: Przegląd, Członkowie); treść: tytuł strony (H1, Bricolage) + podtytuł, karty.
- **Centrum operatora** (`layouts/operator.vue`): sidebar „Centrum / OPERATOR” w ciemniejszym odcieniu, menu
  w **sekcjach z nagłówkami** (jak w makiecie; dziś pozycje: Klienci; w sekcji ADMINISTRACJA: Użytkownicy —
  pozostałe sekcje pojawią się z modułami).
- **Górny pasek** (oba układy, jak w makiecie i spec 002 „przełącznik przestrzeni w górnym pasku”): etykieta
  „Przestrzeń” + przełącznik przestrzeni (`USelectMenu`; operator ma pozycję „Wszyscy klienci (Centrum)”),
  po prawej pigułka z rolą („Ty · Operator” / nazwa roli) i menu użytkownika (język, zmiana hasła, wylogowanie).
  Znacznik „2FA włączone” z makiety — pominięty (brak 2FA).
- Na wąskim ekranie sidebar zwijany (`UDashboardSidebar` collapsible / drawer).

### Ekrany
- **Logowanie** (`layouts/auth.vue`): wyśrodkowana karta na tle `#F6F5F1`, nazwa MOST, formularz `UForm`.
- **Przegląd przestrzeni** (`/w/[workspaceId]`): nagłówek „Przegląd” + podtytuł, karty-skróty do dostępnych
  modułów (dziś: Członkowie). KPI, wykresy i „System w tle” z makiety przyjdą ze Statystykami (spec 007).
- **Członkowie**: karta z `UTable` (Osoba: nazwa + e-mail pod spodem, Rola jako pigułka), przycisk główny
  „+ Dodaj członka” (formularz w `UModal`), zmiana roli `USelect` w wierszu, usunięcie z potwierdzeniem —
  reguły ostatniego właściciela i „Owner tylko dla właściciela/operatora” jak dziś (błędy z API).
- **Centrum operatora → Klienci** (dotychczasowe „Przestrzenie”, adres `/operator/workspaces` może zostać):
  **siatka kart** jak w makiecie — inicjały w kolorowym kwadracie, nazwa, adres (slug), język, status, data
  utworzenia; przyciski „Ustawienia” (na razie nieaktywny / ukryty) i **„Wejdź jako klient”** (przejście do
  `/w/[workspaceId]`); wyszukiwarka u góry, paginacja pod siatką. **Po prawej karta „Nowa przestrzeń”** z formularzem
  (nazwa, adres z podglądem sluga, język, właściciel) — zamiast osobnego ekranu. Moduły/kanały/szablony branży
  z makiety — pominięte (nie istnieją).
- **Centrum operatora → Użytkownicy** (`/operator/users`): dziś tylko formularz „Nowy użytkownik”; układ jak
  w makiecie (nagłówek + podtytuł + przycisk główny), tabela użytkowników dopiero, gdy API ją udostępni.
- **Zmiana hasła** (`/account/password`): karta z formularzem.
- Puste stany (np. „Brak przestrzeni — utwórz pierwszą”) i stany ładowania (`USkeleton`) na każdym ekranie.

## Wdrożenie i CI
- `nuxt.config.ts`: hook `prerender:routes` czyszczący trasy → wynik to sama powłoka (`index.html`, `200.html`,
  `404.html`) w `.output/public`.
- `public/staticwebapp.config.json` (z 003c) przeniesiony; `navigationFallback` na `/index.html`.
- `deploy.yml`: build panelu przez `npm run generate` z `NUXT_PUBLIC_API_BASE` (zamiast `VITE_API_BASE_URL`),
  katalog wynikowy `.output/public`. Zmienna environmentu `API_BASE_URL` bez zmian.
- Job CI „Admin panel (Vue)” — **ta sama nazwa**, kroki: `npm ci`, `npm run lint` (ESLint przez `@nuxt/eslint`
  + Prettier), `npm run check:locales`, `npm run test`, `npm run typecheck` (`nuxt typecheck`), `npm run generate`.
- Node 24 jak dziś.

## Parytet — co musi działać tak samo
1. Logowanie, wylogowanie, przywrócenie sesji po odświeżeniu, odświeżanie tokenu jednym żądaniem przy wielu kartach,
   wylogowanie we wszystkich kartach.
2. Bezpieczne przekierowanie po zalogowaniu (`safeRedirect` i jego testy).
3. Start: wybór przestrzeni / przejście do jedynej; przełącznik przestrzeni.
4. Członkowie: lista, dodanie po e-mailu, zmiana roli, usunięcie — z tymi samymi regułami i komunikatami błędów.
5. Centrum operatora: lista przestrzeni, nowa przestrzeń (z właścicielem), nowy użytkownik.
6. Strony 403 i 404, status API, przełącznik języka, tłumaczenia `pl`/`en` kompletne.
7. Wszystkie dotychczasowe testy przeniesione (logika sesji i przekierowań bez zmian zachowania).

Jedyny nowy ekran: **zmiana hasła** (menu użytkownika → „Zmień hasło”, strona `pages/account/password.vue`)
na endpoincie `POST /api/account/password` z 003d — formularz z obecnym i nowym hasłem, błędy z API przy polach.

## Dokumenty
- `docs/frontend.md` — konwencje z tej specyfikacji (po polsku), z krótkimi przykładami plików.
- `docs/adr/0001-frontend-nuxt-nuxt-ui.md` — decyzja: Nuxt 4 (SPA dla panelu, SSR dla frontów) + Nuxt UI;
  rozważone: zostanie przy Vue + Vite, PrimeVue, Vuetify; powody i konsekwencje.
- `CLAUDE.md` — odnośnik do `docs/frontend.md` jako obowiązujących zasad dla `web/`.
- `README.md` — uruchamianie panelu lokalnie (`npm run dev`, proxy do API).

## Kryteria akceptacji
1. Wszystkie punkty parytetu działają lokalnie z API (`npm run dev`) i są pokryte testami tam, gdzie były.
2. Struktura zgodna z sekcją „Struktura”; żadnego pliku z `src/` starego panelu w repo.
3. Job „Admin panel (Vue)” zielony; `nuxt typecheck` bez błędów; ESLint i Prettier bez uwag.
4. `npm run generate` daje samą powłokę SPA w `.output/public`; `deploy.yml` wdraża ją na Static Web App.
5. Nowy moduł da się dodać, tworząc tylko katalog w `layers/` (sprawdzone na szkielecie: pusty moduł z jedną stroną
   i pozycją menu w teście, usunięty przed scaleniem albo zostawiony jako przykład w `docs/frontend.md`).
6. `docs/frontend.md` i ADR w repo.

## Podział na PR
Jeden PR (panel jest mały, a dwa równoległe panele komplikowałyby CI i wdrożenie), z commitami w kolejności:
szkielet Nuxt + Nuxt UI + i18n → klient API, sesja, middleware, layouty → logowanie i start → warstwa `workspaces`
→ warstwa `operator` → testy → CI i `deploy.yml` → dokumenty → usunięcie starego panelu.

## Do sprawdzenia przy realizacji
- Czy Nuxt UI ma wbudowane tłumaczenie `pl` swoich komponentów (dokumentacja mówi o 50+ językach, bez listy
  na stronie integracji); jeśli nie — własny obiekt locale przez `defineLocale`.
- Zgodność wersji: Nuxt 4, Nuxt UI v4, `@nuxtjs/i18n` v10, Pinia, `@nuxt/test-utils` — najnowsze stabilne
  w dniu realizacji, zablokowane w `package-lock.json`.
- Czy `UDashboardGroup` z zapamiętywaniem stanu działa w trybie `ssr: false` z `storage: 'local'`.
- Czy `@nuxt/fonts` pobiera Bricolage Grotesque i Inter w czasie budowania i serwuje je z `'self'`
  (wtedy `font-src 'self'` wystarcza).
- **CSP z 003c** (`web/admin/public/staticwebapp.config.json`: `script-src 'self'`, `style-src 'self'`): Nuxt UI,
  tryb ciemny (`@nuxtjs/color-mode` wstrzykuje skrypt inline) i ewentualne style inline mogą wymagać zmian —
  sprawdzić na zbudowanym panelu w przeglądarce (konsola, naruszenia CSP) i poluzować tylko tyle, ile trzeba
  (hash skryptu zamiast `'unsafe-inline'` tam, gdzie się da), z uzasadnieniem w `docs/frontend.md`.
