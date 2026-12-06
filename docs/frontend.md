# Front MOST — konwencje (`web/`)

Obowiązujące zasady dla każdego frontu w `web/`: dziś panel (`web/admin`), później fronty klientów (Blog,
Wizytówka). Decyzja i rozważone alternatywy: `docs/adr/0001-frontend-nuxt-nuxt-ui.md`. Specyfikacja, z której
wynikają: `docs/specs/004-fundament-frontu.md`. Zasady ogólne repozytorium (język, i18n, gałęzie) — `CLAUDE.md`.

## Stack

| Obszar | Wybór |
|---|---|
| Framework | Nuxt 4, panel jako SPA (`ssr: false`), budowany `nuxt generate` |
| Komponenty | Nuxt UI v4 (Reka UI, Tailwind CSS v4, Tailwind Variants) |
| Stan | Pinia (`@pinia/nuxt`) — tylko stan współdzielony |
| Tłumaczenia | `@nuxtjs/i18n` v10, strategia `no_prefix`, pliki per warstwa |
| Formularze | `UForm` + Zod |
| Czcionki, ikony | `@nuxt/fonts` (pobierane przy budowaniu), `@nuxt/icon` z `@iconify-json/lucide` (w paczce) |
| Testy | Vitest + `@nuxt/test-utils`, projekty `unit` i `nuxt` |
| Jakość | `@nuxt/eslint` + `@intlify/eslint-plugin-vue-i18n` + Prettier, `nuxt typecheck` |

Wersje są zablokowane dokładnie (bez `^`) w `package.json` i `package-lock.json`. Nowa paczka npm — tylko po
decyzji (`CLAUDE.md`, „Czego NIE wolno bez pytania”).

## Polecenia (`web/admin`)

```bash
npm install            # także `nuxt prepare` (typy w .nuxt/)
npm run dev            # http://localhost:3000, /api/** → MOST_DEV_API_URL (domyślnie http://localhost:5080)
npm run lint           # ESLint + Prettier --check
npm run format         # Prettier --write
npm run check:locales  # zgodność kluczy pl/en we wszystkich warstwach
npm run test           # Vitest: projekty unit i nuxt
npm run typecheck      # nuxt typecheck (vue-tsc)
npm run generate       # powłoka SPA w .output/public (+ skróty CSP w staticwebapp.config.json)
npm run preview        # podgląd .output/public
```

To samo (bez `dev`, `format` i `preview`) robi job CI „Admin panel (Vue)”.

## Struktura

```
web/admin/
├── nuxt.config.ts            # ssr: false, moduły, i18n, runtimeConfig, hooki (powłoka SPA, CSP)
├── app/
│   ├── app.vue               # <UApp> + <NuxtLayout> + <NuxtPage>
│   ├── app.config.ts         # mapowanie kolorów Nuxt UI, warianty komponentów, most.navigation
│   ├── error.vue             # 404 i błędy nieobsłużone
│   ├── assets/css/main.css   # tokeny (@theme), kolory semantyczne Nuxt UI
│   ├── layouts/              # default (przestrzeń), operator (Centrum), auth (logowanie)
│   ├── middleware/auth.global.ts
│   ├── pages/                # powłoka: start, logowanie, 403, układ przestrzeni, konto
│   ├── components/app/       # elementy powłoki (App*)
│   ├── components/<domena>/  # np. workspace/, account/
│   ├── composables/          # useApi, useApiError, useNavigation, useLocaleSwitch, useRoleLabel
│   ├── stores/               # session, workspace, health (Pinia)
│   ├── plugins/              # api.client.ts (klient API), locale.client.ts (wybór języka)
│   └── utils/                # czyste funkcje (auto-import); utils/api/ — SessionManager, klient, typy
├── i18n/                     # i18n.config.ts, locales/ powłoki
├── layers/<moduł>/           # moduły MOST (workspaces, operator, …)
├── public/                   # staticwebapp.config.json, spa-loading.css
├── scripts/                  # check-locales.mjs, csp.mjs
└── test/unit, test/nuxt
```

## Strony i routing

- Adres wynika z pliku w `pages/`. CRUD zawsze w tym układzie: `index.vue` — lista/start, `new.vue` — dodawanie,
  `[recipeId].vue` — szczegóły/edycja. Parametry nazwane pełnie (`[workspaceId]`, `[recipeId]`), nie `[id]`, gdy
  w ścieżce jest więcej niż jeden.
- Trasa zagnieżdżona: `parent.vue` + katalog `parent/`; rodzic renderuje `<NuxtPage />` (tak działa
  `pages/w/[workspaceId].vue` — układ przestrzeni).
- Strony są **cienkie**: pobranie danych, złożenie komponentów, `definePageMeta`. Bez logiki biznesowej i bez
  `fetch` — tylko `useApi()`.
- Dostęp opisuje wyłącznie `definePageMeta` (typy w `app/types/page-meta.d.ts`), sprawdza go
  `middleware/auth.global.ts`:

  ```ts
  definePageMeta({ layout: 'operator', operator: true })                    // Centrum operatora
  definePageMeta({ permission: { area: 'Members', action: 'View' } })      // uprawnienie w przestrzeni z trasy
  definePageMeta({ layout: 'auth', public: true })                          // bez logowania
  ```

  Middleware: przywraca sesję (raz), wysyła niezalogowanych na `/sign-in?redirect=…`, sprawdza flagę operatora,
  otwiera przestrzeń z `:workspaceId` (403/404 z API → `/forbidden`) i sprawdza `permission`. Strony konta
  (`/account/*`) zachowują otwartą przestrzeń (menu i przełącznik zostają).
- Każda strona ma jeden element główny (`<div class="flex flex-col gap-6">`) i nagłówek `<AppPageHeader>`.

## Komponenty

- Katalog = domena (`member/`, `workspace/`, `recipe/`), **nazwa pliku = pełna nazwa komponentu**:
  `components/member/MemberTable.vue` → `<MemberTable />` (Nuxt nie dokleja prefiksu katalogu, bo nazwa już go
  zawiera). Bez importów — auto-import.
- Najpierw komponent Nuxt UI (`UButton`, `UTable`, `UForm`, `UModal`, `USelectMenu`, `UBadge`, `UEmpty`,
  `USkeleton`…). Własny komponent tylko, gdy składa kilka elementów w coś domenowego.
- Wygląd przez klasy Tailwinda i warianty w `app.config.ts`; bez kopiowania styli Nuxt UI, bez `<style>` w SFC
  i bez wartości hex — tylko tokeny (`bg-page`, `bg-sidebar`, `text-muted`, `font-display`…).
- CSS: tylko właściwości logiczne (`ms-*`, `me-*`, `ps-*`, `pe-*`, `start-*`, `end-*`, `text-start`, `border-e`),
  nigdy `left`/`right` (`ml-*`, `mr-*`, `left-*`…).
- Komponent **nie woła API**: dostaje dane przez props, oddaje zdarzenia (`emit`). Wyjątek: komponenty powłoki
  (`App*`, `WorkspaceSwitcher`).
- `<script setup lang="ts">`, `defineProps` z typami, `defineModel` dla `v-model`, `defineExpose` dla metod
  formularza (`reset`, `setErrors`).

### Przykład: komponent domenowy

```vue
<!-- layers/workspaces/app/components/workspace/WorkspaceShortcutCard.vue -->
<script setup lang="ts">
defineProps<{ title: string; description?: string; icon: string; to: string }>()
</script>

<template>
  <UPageCard :title="title" :description="description" :icon="icon" :to="to" />
</template>
```

## Dane i API

- Jeden klient API: `SessionManager` (`app/utils/api/session.ts`; single-flight refresh, Web Locks,
  BroadcastChannel, `credentials: 'include'`) i funkcje endpointów (`app/utils/api/client.ts`), tworzone w pluginie
  `plugins/api.client.ts`. W kodzie: `const api = useApi()`. Nowy endpoint = metoda w `client.ts` + typ
  w `utils/api/types.ts` + test w `test/unit/client.test.ts`.
- Adres API: `runtimeConfig.public.apiBase`, ustawiany zmienną `NUXT_PUBLIC_API_BASE` **w czasie budowania**
  (`deploy.yml`: zmienna `API_BASE_URL` environmentu `production`). Pusty = ścieżki względne `/api/...`, które
  `npm run dev` przekazuje do API (`vite.server.proxy`, cel `MOST_DEV_API_URL`).
- Pobieranie na stronie: `useAsyncData(klucz, () => api…)` — `status` (`pending`/`error`), `refresh()`.
- Błędy API (kody z spec 001) → tekst z i18n przez `useApiError()` (`message`, `notify` — toast). W formularzach
  błędy przy polach: `apiFieldErrors(error, { 'kod.bledu': 'pole' })` → `form.setErrors(...)`.
- Powiadomienia: `useToast()` (`color: 'success'` / `'error'`).

### Przykład: strona listy (CRUD)

Skrócony układ; pełna wersja: `layers/content/app/pages/w/[workspaceId]/recipes/index.vue` (filtry, kategorie).

```vue
<!-- layers/content/app/pages/w/[workspaceId]/recipes/index.vue -->
<script setup lang="ts">
definePageMeta({ permission: { area: 'Content', action: 'View' } })

const { t } = useI18n()
const api = useApi()
const workspace = useWorkspaceStore()
const workspaceId = computed(() => workspace.current?.workspaceId ?? '')

const page = ref(1)
const { data, status } = await useAsyncData(
  () => `recipes-${workspaceId.value}-${page.value}`,
  () => api.recipes.list(workspaceId.value, page.value),
)
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader :title="t('recipes.title')" :description="t('recipes.subtitle')">
      <template #actions>
        <UButton :to="`/w/${workspaceId}/recipes/new`" icon="i-lucide-plus" :label="t('recipes.new')" />
      </template>
    </AppPageHeader>
    <USkeleton v-if="status === 'pending'" class="h-40" />
    <UEmpty v-else-if="!data?.items.length" icon="i-lucide-book-open" :title="t('recipes.empty')" />
    <RecipeTable v-else :recipes="data.items" />
    <UPagination v-model:page="page" :total="data?.totalCount ?? 0" :items-per-page="20" />
  </div>
</template>
```

`new.vue` — formularz (`RecipeForm`) i `api.recipes.create`, po sukcesie toast i `navigateTo` do listy;
`[recipeId].vue` — ten sam formularz z danymi z `useAsyncData`.

## Formularze

- `UForm` + schemat Zod + `state` (`reactive`). Schemat w pliku formularza (albo w `utils/schemas/`, gdy używa go
  kilka formularzy); komunikaty walidacji kluczami i18n (`t('validation.required')`), nigdy tekstem.
- Limity jak w backendzie (np. nazwa przestrzeni 3–80, slug `a-z0-9-`, hasło ≥ 8) — źródło prawdy to
  specyfikacja modułu i walidator komendy.
- Formularz to komponent domenowy: emituje `submit` z danymi, nie woła API. Strona wysyła i mapuje błędy z API na
  pola przez wystawione `setErrors`.

### Przykład: formularz z Zod

```vue
<!-- layers/workspaces/app/components/member/MemberAddForm.vue (skrót) -->
<script setup lang="ts">
import type { FormError, FormSubmitEvent } from '@nuxt/ui'
import * as z from 'zod'
import type { WorkspaceRole } from '~/utils/api/types'

defineProps<{ roles: readonly WorkspaceRole[]; busy?: boolean }>()
const emit = defineEmits<{ submit: [values: { email: string; role: WorkspaceRole }] }>()

const { t } = useI18n()
const form = useTemplateRef('form')
const schema = computed(() =>
  z.object({ email: z.email(t('validation.email')), role: z.enum(['Owner', 'Editor', 'Viewer']) }),
)
const state = reactive<{ email: string; role: WorkspaceRole }>({ email: '', role: 'Viewer' })

function onSubmit(event: FormSubmitEvent<z.output<typeof schema.value>>): void {
  emit('submit', { ...event.data })
}

defineExpose({ setErrors: (errors: FormError[]) => form.value?.setErrors(errors) })
</script>

<template>
  <UForm ref="form" :schema="schema" :state="state" class="flex flex-col gap-4" @submit="onSubmit">
    <UFormField :label="t('members.email')" name="email">
      <UInput v-model="state.email" type="email" class="w-full" />
    </UFormField>
    <UButton type="submit" :loading="busy" :label="t('members.add')" />
  </UForm>
</template>
```

Strona:

```ts
const fields = apiFieldErrors(error, {
  'workspaces.account_not_found': 'email',
  'workspaces.already_member': 'email',
})
if (fields.length > 0) addForm.value?.setErrors(fields)
else apiError.notify(error)
```

## Stan

- Pinia tylko dla stanu współdzielonego między stronami: `useSessionStore` (status, profil, operator, logowanie),
  `useWorkspaceStore` (bieżąca przestrzeń i uprawnienia z API, `can(area, action)`), `useHealthStore`.
- Stan ekranu (formularz, okno, filtr, strona listy) — lokalnie w komponencie albo composable.

## Tłumaczenia

- Każdy tekst dla użytkownika przez klucz: `const { t, d, n } = useI18n()`; zero tekstu w szablonach (pilnuje
  `@intlify/vue-i18n/no-raw-text`), daty i liczby przez `d()` / `n()`, liczba mnoga przez `t('klucz', liczba)`
  (polska reguła w `i18n/i18n.config.ts`).
- Klucze z prefiksem modułu (`shell.*`, `members.*`, `operator.*`); pliki `i18n/locales/{pl,en}.json` w warstwie.
  Ten sam klucz nie może być w dwóch warstwach.
- Klucze z konfiguracji (etykiety menu w `app.config.ts`) tłumaczy `useNavigation` — ESLint ich nie widzi, dlatego
  są wyjątkami w `no-unused-keys` (`eslint.config.mjs`); nowa warstwa dopisuje tam swój prefiks menu.
- Wybór języka: profil użytkownika → zapamiętany wybór (`localStorage`) → język przeglądarki → `en`.
  Zmiana w menu użytkownika zapisuje wybór i profil (`PUT /api/account/preferences`).
- Komponenty Nuxt UI mają wbudowane tłumaczenie `pl` (`@nuxt/ui/locale`); z `@nuxtjs/i18n` `<UApp>` samo podąża za
  bieżącym językiem — bez `defineLocale`.
- `npm run check:locales`: te same klucze `pl`/`en` w każdym katalogu `i18n/locales` i brak duplikatów między
  warstwami.

## Moduły (warstwy)

- Nowy moduł MOST = katalog `layers/<moduł>/` — Nuxt rejestruje go sam, bez zmian w powłoce:

  ```
  layers/<moduł>/
  ├── nuxt.config.ts            # i18n.locales warstwy (może nic więcej nie zawierać)
  ├── app/app.config.ts         # pozycje menu (most.navigation)
  ├── app/pages/…               # strony modułu
  ├── app/components/<domena>/  # komponenty
  ├── app/composables/          # (opcjonalnie)
  └── i18n/locales/pl.json, en.json
  ```

- Menu: warstwa dopisuje pozycje do `most.navigation` (rekord po identyfikatorze `<moduł>.<pozycja>`, więc warstwy
  się scalają). Pola: `label` (klucz i18n), `icon`, `to` (`:workspaceId` podstawiane), `menu` (`'workspace'` albo
  `'operator'`), `section` (klucz nagłówka sekcji, tylko Centrum), `order`, `permission` (`{ area, action }`, pozycja
  znika bez uprawnienia), `description` (karta na „Przeglądzie”), `exact`.
- Warstwa nie importuje plików innej warstwy ścieżką względną; wspólne rzeczy są w głównym `app/`
  (auto-import, `~/…`).
- Pokazujemy tylko pozycje menu funkcji, które istnieją.

- Karty na „Przeglądzie”: warstwa dopisuje kartę do `most.overview` (rekord po identyfikatorze `<moduł>.<karta>`,
  jak menu). Pola: `component` (nazwa komponentu globalnego), `order`, `permission`. Komponent leży w
  `layers/<moduł>/app/components/global/` (Nuxt rejestruje go globalnie), więc Przegląd z warstwy `workspaces`
  renderuje go po nazwie (`<component :is="…">`) bez importu z innej warstwy. Karta to widżet: sama pobiera swoje
  dane przez `useApi()` (jak komponenty powłoki). Przykład: `content.recipes` → `RecipeOverviewCard`.

  ```ts
  // layers/content/app/app.config.ts (fragment)
  overview: {
    'content.recipes': {
      component: 'RecipeOverviewCard',
      order: 10,
      permission: { area: 'Content', action: 'View' },
    },
  },
  ```

### Przykład: nowa warstwa z pozycją menu

Sprawdzone przy 004 (kryterium akceptacji 5): ten katalog, `npm run generate` — pozycja „Notatki” w menu
przestrzeni, karta na „Przeglądzie” i strona `/w/<id>/notes`; potem katalog usunięty.

```ts
// layers/example/nuxt.config.ts
export default defineNuxtConfig({
  i18n: { locales: [{ code: 'pl', file: 'pl.json' }, { code: 'en', file: 'en.json' }] },
})
```

```ts
// layers/example/app/app.config.ts
export default defineAppConfig({
  most: {
    navigation: {
      'example.notes': {
        label: 'example.nav',
        icon: 'i-lucide-notebook-pen',
        to: '/w/:workspaceId/notes',
        menu: 'workspace',
        order: 30,
      },
    },
  },
})
```

```vue
<!-- layers/example/app/pages/w/[workspaceId]/notes.vue -->
<script setup lang="ts">
const { t } = useI18n()
</script>

<template>
  <div class="flex flex-col gap-6">
    <AppPageHeader :title="t('example.title')" :description="t('example.description')" />
  </div>
</template>
```

```json
// layers/example/i18n/locales/pl.json (en.json — te same klucze)
{ "example": { "nav": "Notatki", "title": "Notatki", "description": "Przykładowa warstwa." } }
```

Do tego wyjątek `^example\.nav` w `no-unused-keys` (`eslint.config.mjs`) i testy ekranu w `test/nuxt/`.

### Warstwa `content` (spec 005)

Przepisy i ich kategorie: `layers/content/` — menu „Przepisy” (`Content.View`), karta na Przeglądzie, strony
`/w/[workspaceId]/recipes` (lista i zakładka Kategorie, `?tab=categories`), `recipes/new` (tytuł → szkic → edycja)
i `recipes/[recipeId]` (edycja według makiety `AdminRecipeEdit`). Czysta logika w `layers/content/app/utils/`
(`recipeForm.ts`, `recipeTimer.ts`, `recipePublishAt.ts`, `recipeSchema.ts`) z testami w `test/unit/recipe*.test.ts`.

**Klucze składników nadaje panel.** Nowy wiersz składnika dostaje klucz od razu (`crypto.randomUUID()`), więc krok
może go wskazać w „Potrzebne w tym kroku” jeszcze przed pierwszym zapisem; klucze z API wracają w `PUT` bez zmian.
Zmiana kolejności nie zmienia kluczy, a usunięcie składnika od razu usuwa jego klucz ze wszystkich kroków
(`removeIngredient`). API przyjmuje taki klucz jako klucz nowego składnika (`docs/api/admin-content.md`).

### Wzór: edycja złożonego formularza

Ekran edycji przepisu to wzór dla kolejnych dużych formularzy (oferta, wydarzenie):

- **Stan formularza ≠ model API.** Strona trzyma `RecipeFormState` (teksty tak, jak je wpisano: ilość `1,5`,
  minutnik `20:00`, puste pola jako `''`); `toFormState` / `toRecipeUpdate` mapują w obie strony i mają testy
  jednostkowe. Zod sprawdza stan formularza z tymi samymi limitami co backend (`recipeLimits`).
- **Jeden `UForm` na cały ekran**, karty to komponenty z `defineModel<RecipeFormState>()` zmieniające zagnieżdżone
  pola; pola list mają nazwy ze ścieżką (`ingredients.0.name`, `steps.2.timer`), tak samo jak błędy Zod.
  Błędy z API mapuje `formFieldName` (`recipe.Ingredients[0].Name` → `ingredients.0.name`) i `form.setErrors`.
- **Zapis ręczny**: przycisk „Zapisz” i `Ctrl+S` (`defineShortcuts` z `usingInput`), bez autozapisu. Stan zapisu
  z porównania migawki (`JSON.stringify` stanu) z ostatnio zapisaną; po zapisie strona bierze z API tylko to, co API
  znormalizowało (wersja, slug, tagi, zdjęcie), bez podmieniania formularza (fokus zostaje).
- **Niezapisane zmiany**: `onBeforeRouteLeave` / `onBeforeRouteUpdate` pytają przed wyjściem w panelu,
  `beforeunload` — przed zamknięciem karty.
- **Konflikt wersji (409)**: okno z „Przeładuj” i „Kopiuj moje zmiany” (stan formularza jako JSON); to, co wpisano,
  zostaje w formularzu do chwili przeładowania.
- **Uprawnienia w UI**: `UForm :disabled` dla trybu tylko do odczytu, przyciski bez uprawnienia są ukryte; API i tak
  sprawdza każde uprawnienie.
- **Przeciąganie** listy: natywne HTML5 drag and drop (`useDragReorder`: uchwyt `handle(i)`, wiersz `target(i)`)
  i zawsze przyciski ↑/↓ z `aria-label` dla klawiatury (`RecipeReorderButtons`). Bez paczki.
- **Wgrywanie plików**: `FormData` przez ten sam `SessionManager.request` (bez nagłówka JSON, ponowienie po
  odświeżeniu tokenu działa, bo `FormData` da się wysłać ponownie); w UI stan „Wgrywanie…” ze spinnerem i
  zablokowanym przyciskiem; typ i rozmiar sprawdzone przed wysłaniem.

## Wygląd

Punkt odniesienia: makiety „Blog kulinarny – makiety frontu i panelu admina” (`docs/vision.md`), ekrany
`AdminDashboard`, `OpKlienci`, `OpUzytkownicy`. Tylko tryb jasny (`ui.colorMode: false`).

### Tokeny

Kolory i czcionki: `@theme` w `app/assets/css/main.css` (klasy Tailwinda); mapowanie na kolory semantyczne Nuxt UI
i rozmiary komponentów: `app/app.config.ts`.

| Rola | Token (klasa) | Wartość |
|---|---|---|
| Główny (`primary`, `secondary`, `info`) | skala `most-50…950` | `#1F5C43` (500), hover `#14402E` (600) |
| Neutralny (`neutral`) | skala `warm-50…950` | obramowania `#E6E4DE`/`#D5D2CA`, tekst `#1B1F1C`, pomocniczy `#5B635E` |
| Sukces / ostrzeżenie / błąd | `ok`, `caution`, `danger` | `#2F9E62`, `#D97706`, `#B42318` |
| Tło strony | `bg-page` | `#F6F5F1` |
| Pigułki, znaczniki | `bg-pill` | `#F3F6F2` |
| Akcent | `text-accent` | `#C2410C` |
| Tytuł wyniku w podglądzie SEO | `text-serp` | `#1A0DAB` |
| Sidebar przestrzeni | `bg-sidebar`, `bg-sidebar-active`, `text-sidebar-text` | `#14211B`, `#24362D`, `#B9C7BF` |
| Sidebar Centrum | `bg-operator`, `bg-operator-active`, `text-operator-heading`, `text-operator-accent` | `#101A15`, `#22352B`, `#7F9488`, `#8FD3AE` |
| Czcionki | `font-display` (nagłówki, H1 32 px), `font-sans` (tekst 15 px) | Bricolage Grotesque, Inter |
| Kontrolki | `size: 'lg'` domyślnie | wysokość 44 px (`min-h-11`), promień `rounded-md` ≈ 10 px |
| Karty | `UCard`, `UPageCard` | białe, obramowanie 1 px, `rounded-lg` = 14 px |

Promień: `--ui-radius: 0.4375rem` (7 px), więc `rounded-md` (× 1,5) ≈ 10 px, `rounded-lg` (× 2) = 14 px.
Zmiana koloru semantycznego = zmiana w `app.config.ts` (`ui.colors`) **i** w bloku `@layer theme` w `main.css`
(zob. „CSP”); `test/unit/theme.test.ts` sprawdza zgodność.

Czcionki pobiera `@nuxt/fonts` przy budowaniu (Inter i Bricolage Grotesque, 400–700, latin + latin-ext) i serwuje
z `/_nuxt/fonts/` — przeglądarka nie łączy się z Google Fonts.

### Układy

- `layouts/default.vue` — panel przestrzeni: ciemny sidebar (nazwa przestrzeni + „ADMIN”, menu z warstw),
  górny pasek, treść na `bg-page`.
- `layouts/operator.vue` — Centrum operatora: ciemniejszy sidebar „Centrum / OPERATOR”, menu w sekcjach
  z nagłówkami.
- `layouts/auth.vue` — logowanie, 403: wyśrodkowana karta.
- Górny pasek (`AppTopBar`): zwijanie sidebara, „Przestrzeń” + `WorkspaceSwitcher` (operator: „Wszyscy klienci
  (Centrum)”), pigułka roli („Ty · Operator” / rola), menu użytkownika (język, „Zmień hasło”, wylogowanie).
- Sidebar zwijany; szerokość i stan zapamiętane w `localStorage` (`UDashboardGroup storage="local"`).

## CSP

Panel działa z nagłówkami z `public/staticwebapp.config.json` (spec 003c), bez `'unsafe-inline'`
i `'unsafe-eval'`:

```
default-src 'self'; script-src 'self' <skróty sha256>; style-src 'self'; img-src 'self' data: <origin mediów>; font-src 'self';
connect-src 'self' <origin API>; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'
```

Sprawdzone w 004 na zbudowanym panelu (`npm run generate` + serwer z tymi nagłówkami + API) w przeglądarce:
konsola bez naruszeń CSP na każdym ekranie. Co i dlaczego:

| Źródło treści inline | Rozwiązanie |
|---|---|
| `window.__NUXT__.config` — jedyny skrypt inline powłoki (konfiguracja runtime, w tym `buildId`, inny przy każdym budowaniu) | **skrót sha256** w `script-src`: `scripts/csp.mjs` liczy go po `nuxt generate` (hook `nitro:init` → `close`) i wpisuje w `.output/public/staticwebapp.config.json` w miejsce `__INLINE_SCRIPT_HASHES__`; `deploy.yml` sprawdza, że placeholder zniknął. Jedyne poluzowanie `script-src` |
| import map (`<script type="importmap">`) | wyłączona: `experimental.entryImportMap: false` |
| skrypt trybu ciemnego (`@nuxtjs/color-mode`) | brak: `ui.colorMode: false` (panel jest jasny) |
| `<style>` z kolorami Nuxt UI (plugin `colors`, wstrzykiwany w przeglądarce) | plugin usunięty hookiem `app:resolve`; te same zmienne `--ui-color-*` statycznie w `main.css` (`@layer theme`) |
| `<style>` per ikona (`@nuxt/icon` w trybie CSS) | `icon.mode: 'svg'` — ikony jako `<svg>`, z paczki (`provider: 'none'`, bez Iconify API) |
| ekran ładowania SPA ze stylem inline | `spa-loading-template.html` linkuje `public/spa-loading.css` |
| czcionki z Google Fonts | `@nuxt/fonts` — pliki z `'self'` |

Style ustawiane z JavaScriptu przez CSSOM (`element.style.x = …`, np. pozycjonowanie popoverów Reka UI, `:style`
w Vue) nie podlegają `style-src` i działają. Niedozwolone są: atrybut `style="…"` w HTML powłoki, `<style>`
dodawany w przeglądarce i `setAttribute('style', …)`.

`connect-src`: origin z `API_BASE_URL`, wpisywany w `deploy.yml` (`__API_ORIGIN__`) — ta sama zmienna, z której
budowany jest panel.

`img-src`: origin konta mediów (`https://stmedia<sufiks>.blob.core.windows.net`, spec 005b), wpisywany w `deploy.yml`
(`__MEDIA_ORIGIN__`) po odczycie z Azure; adresy zdjęć przychodzą z API jako absolutne. `test/unit/csp.test.ts`
pilnuje, że w repozytorium są tylko placeholdery.

Nowa biblioteka albo komponent, który wstrzykuje skrypt lub `<style>` inline: najpierw szukamy opcji bez inline
(jak wyżej); dopiero gdy jej nie ma — skrót, z wpisem w tej tabeli. `'unsafe-inline'` nie dodajemy.

## Testy

- `test/unit` (środowisko `node`): czysta logika — `SessionManager`, klient API, `safeRedirect`, slug, reguła liczby
  mnogiej, wybór języka, mapowanie błędów, CSP, zgodność motywu.
- `test/nuxt` (środowisko `nuxt`, happy-dom): komponenty i strony przez `mountSuspended`; klient API podmieniony
  przez `mockNuxtImport('useApi', () => () => fakeApi)` (`test/nuxt/support/fakeApi.ts`).
- Każdy ekran: render + główna ścieżka (np. wysłanie formularza woła API z właściwymi danymi) + błąd z API (przy
  polu albo toast).
- Teksty w testach po polsku (`usePolish()`), bo polska wersja jest źródłowa.
