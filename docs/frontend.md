# Front MOST — konwencje (`web/`)

Obowiązujące zasady dla każdego frontu w `web/`: panel (`web/admin`), blog (`web/blog`, od 006c; jego odrębności
w sekcji „Blog (`web/blog`)”), później Wizytówka. Decyzja i rozważone alternatywy: `docs/adr/0001-frontend-nuxt-nuxt-ui.md`. Specyfikacja, z której
wynikają: `docs/specs/004-fundament-frontu.md`. Zasady ogólne repozytorium (język, i18n, gałęzie) — `AGENTS.md`.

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
decyzji (`AGENTS.md`, „Czego NIE wolno bez pytania”).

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
├── eslint-rules/             # most/no-route-strings
└── test/unit, test/nuxt

web/shared/                   # warstwa wspólna aplikacji MOST (panel; od 006b blog)
├── routes/map.ts             # mapa tras: nazwa → polski adres (grupy panel, blog)
├── routes/module.ts          # moduł Nuxt: ścieżki stron z mapy (hak pages:resolved)
├── markdown/                 # Markdown MOST (006b): parser do drzewa + renderer przez h(), bez v-html
├── text/search.ts            # wyszukiwanie bez polskich znaków i z luźnymi końcówkami (blog, wybierak składników)
├── recipe/ingredient.ts      # linia składnika: ilość, jednostka, nazwa (blog, kroki przepisu w panelu)
├── app/components/MostMarkdown.ts
└── app/composables/useMostLink.ts
```

## Strony i routing

### Adresy: zawsze po polsku, ze slugów

Adresy panelu (i od 006b bloga) są **po polsku, niezależnie od języka interfejsu** (pl/en dotyczy tylko tekstów),
a przestrzeń i treść wskazują **slugi**, nie identyfikatory:

| Nazwa trasy | Adres |
|---|---|
| `home` | `/` (start: middleware przenosi do pierwszej przestrzeni albo do Centrum) |
| `auth.signIn`, `auth.forbidden` | `/logowanie`, `/brak-dostepu` |
| `account.password` | `/konto/haslo` |
| `operator.workspaces`, `operator.users`, `operator.userNew` | `/operator/przestrzenie`, `/operator/uzytkownicy`, `/operator/uzytkownicy/nowy` |
| `workspace.overview`, `workspace.members` | `/{przestrzen}`, `/{przestrzen}/zespol` |
| `site.settings` (006b) | `/{przestrzen}/blog` |
| `content.recipes`, `content.categories` | `/{przestrzen}/przepisy`, `/{przestrzen}/kategorie` (zakładki jednej strony) |
| `content.recipeNew`, `content.recipe` | `/{przestrzen}/przepisy/nowy`, `/{przestrzen}/przepisy/{przepis}` |
| `blog.*` (006b) | `/`, `/przepisy`, `/przepisy/{slug}`, `/kategorie/{slug}`, `/tagi/{slug}`, `/szukaj`, `/o-blogu`, `/polityka-prywatnosci` |
| `blog.recipesPage`, `blog.categoryPage`, `blog.tagPage` (006c) | `/przepisy/strona/{n}`, `/kategorie/{slug}/{n}`, `/tagi/{slug}/{n}` (od 2; slug treści `strona` jest zarezerwowany) |

`{przestrzen}` to slug przestrzeni, `{przepis}` — slug przepisu. API zostaje na identyfikatorach
(`api/workspaces/{workspaceId:guid}/…`): slug zamienia na id middleware (przestrzeń) albo strona (przepis,
`GET recipes/by-slug/{slug}`).

### Mapa tras (`web/shared`) i `useMostLink`

- **Jedno źródło adresów**: `web/shared/routes/map.ts` — logiczna nazwa trasy → szablon ścieżki, w grupach
  `panel` i `blog`. Warstwa `web/shared` jest wspólna dla aplikacji MOST (panel: `extends: ['../shared']`).
- **Strona deklaruje tylko nazwę**: `definePageMeta({ name: 'content.recipe', … })`. Pliki w `pages/` zostają po
  angielsku (`[workspace]/recipes/[recipe].vue`). Polski adres wpisuje moduł `web/shared/routes/module.ts` w haku
  `pages:resolved` (Nuxt odczytał już wtedy `name` z `definePageMeta`), rejestrowany w `nuxt.config.ts` aplikacji:
  `modules: [[mostRoutesModule, { group: 'panel', legacy: … }]]`. Wybrany zamiast `path` w `definePageMeta`, bo
  ścieżka byłaby wtedy napisem powielonym w każdej stronie — tu jest tylko w mapie.
- Hak **przerywa build**, gdy: strona ma nazwę spoza mapy (także nazwę nadaną przez Nuxt, czyli brak `name`),
  trasa z mapy nie ma strony, dwie strony mają tę samą nazwę albo pełna ścieżka dziecka nie zaczyna się od ścieżki
  rodzica. **Trasy zagnieżdżone**: mapa trzyma ścieżki pełne, a hak wpisuje dziecku część względną
  (`/:workspace/przepisy/:recipe` → `przepisy/:recipe` pod `[workspace].vue`). Rodzic bez własnej nazwy (układ, jak
  `pages/[workspace].vue`) bierze ścieżkę swojego dziecka `index`. Testy: `test/unit/routes.test.ts`.
- **Adres w kodzie tylko przez `useMostLink(nazwa, parametry)`** (auto-import z `web/shared`; czysta funkcja, działa
  też w middleware i store): `useMostLink('content.recipe', { workspace: 'rondelek', recipe: 'zurek' })` →
  `/rondelek/przepisy/zurek`. Typowany: zła nazwa, brakujący albo zbędny parametr to błąd TypeScript.
- **Zakaz ścieżek-napisów.** Reguła ESLint `most/no-route-strings` (`eslint-rules/no-route-strings.mjs`, w `app/` i
  `layers/`) zgłasza każdy literał i template literal zaczynający się jak ścieżka (`'/sign-in'`, `` `/w/${id}` ``,
  `to="/operator/users"`). Wolno: sam `'/'`, `/api…`, `/_nuxt…` i pliki z `public/` (z rozszerzeniem, np.
  `/favicon.svg`). Jedyny wyjątek w kodzie: `app/utils/legacyRoutes.ts` (stare adresy).
- **Menu warstw** (`most.navigation`) wskazuje trasę nazwą (`route: 'content.recipes'`), nie ścieżką.
- **Nowa strona** = nazwa w mapie + plik w `pages/` z `definePageMeta({ name })`. Strona w **korzeniu panelu**
  (pierwszy segment stały, np. `/ustawienia`) dopisuje też swój segment do zarezerwowanych slugów przestrzeni
  (`src/Most.Core/Entities/Workspaces/WorkspaceReservedSlugs.cs`) — inaczej przestrzeń o takim slugu zasłoniłaby
  stronę albo odwrotnie. Pilnuje tego `test/unit/routes.test.ts` (czyta listę z pliku C#). Ten sam powód: slug
  przepisu `nowy` jest zarezerwowany (`content.slug_reserved`).

### Przestrzeń i przepis po slugu

- Middleware otwiera przestrzeń z `:workspace`: członek znajduje slug w swoim profilu (`GET /api/account/me`),
  operator, który nie jest członkiem — przez `GET /api/operator/workspaces/by-slug/{slug}`. Potem uprawnienia jak
  wcześniej (`GET /api/account/workspaces/{id}/permissions`, odpowiedź ma też `workspaceSlug`). **Nieznany slug =
  ta sama strona co brak dostępu** (`/brak-dostepu`): nie zdradzamy, czy przestrzeń istnieje.
- Edycja przepisu ładuje go po slugu z adresu (`api.recipes.getBySlug`). Stary slug opublikowanego przepisu też go
  znajduje — strona robi wtedy `router.replace` na aktualny slug. Po zapisie ze zmienionym slugiem strona podmienia
  adres bez przeładowania formularza (i bez pytania o niezapisane zmiany). Po utworzeniu przepisu panel pobiera go
  (`create` zwraca id) i przechodzi na `/{przestrzen}/przepisy/{slug}`. Stary slug szkicu nie ma przekierowania → 404.

### Stare adresy (sprzed 006a)

Zakładki i linki z e-maili działają: jedna strona `pages/legacy.vue` odpowiada na `/w/{uuid}/…`, `/sign-in`,
`/forbidden`, `/account/password`, `/operator/users`, `/operator/users/new` i `/operator/workspaces` (aliasy
trasy), a middleware przenosi na nowy adres (`replace`, query zostaje). Identyfikatory zamienia na slugi przez API
(uprawnienia przestrzeni, przepis po id); `?tab=categories` → `/{przestrzen}/kategorie`; usunięty przepis → lista.
Niezalogowany najpierw loguje się z `redirect` na stary adres. Logika: `app/utils/legacyRoutes.ts` (testy
`test/unit/legacyRoutes.test.ts`, `test/nuxt/middleware.test.ts`). `staticwebapp.config.json` przepisuje każdą
ścieżkę bez rozszerzenia na `index.html`, więc nowe adresy działają bez zmian (test `staticwebapp.test.ts`).

### Strony i dostęp

- CRUD zawsze w tym układzie plików: `index.vue` — lista/start, `new.vue` — dodawanie, `[recipe].vue` —
  szczegóły/edycja. Parametry nazwane pełnie (`[workspace]`, `[recipe]`), nie `[id]`.
- Trasa zagnieżdżona: `parent.vue` + katalog `parent/`; rodzic renderuje `<NuxtPage />` (tak działa
  `pages/[workspace].vue` — układ przestrzeni).
- Strony są **cienkie**: pobranie danych, złożenie komponentów, `definePageMeta`. Bez logiki biznesowej i bez
  `fetch` — tylko `useApi()`.
- Dostęp opisuje wyłącznie `definePageMeta` (typy w `app/types/page-meta.d.ts`), sprawdza go
  `middleware/auth.global.ts`:

  ```ts
  definePageMeta({ name: 'operator.users', layout: 'operator', operator: true })        // Centrum operatora
  definePageMeta({ name: 'workspace.members', permission: { area: 'Members', action: 'View' } }) // w przestrzeni z trasy
  definePageMeta({ name: 'auth.signIn', layout: 'auth', public: true })                // bez logowania
  ```

  Middleware: przywraca sesję (raz), przenosi stare adresy, wysyła niezalogowanych na
  `/logowanie?redirect=…` (`redirect` przyjmuje nowe i stare adresy panelu), sprawdza flagę operatora, otwiera
  przestrzeń ze slugu (brak dostępu albo nieznany slug → `/brak-dostepu`) i sprawdza `permission`. Strony konta
  (`account.*`) zachowują otwartą przestrzeń (menu i przełącznik zostają).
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

Skrócony układ; pełna wersja: `layers/content/app/pages/[workspace]/recipes/index.vue` (filtry, kategorie).

```vue
<!-- layers/content/app/pages/[workspace]/recipes/index.vue -->
<script setup lang="ts">
definePageMeta({ name: 'content.recipes', permission: { area: 'Content', action: 'View' } })

const { t } = useI18n()
const api = useApi()
const workspace = useWorkspaceStore()
const workspaceId = computed(() => workspace.current?.workspaceId ?? '')
const newRecipePath = computed(() =>
  useMostLink('content.recipeNew', { workspace: workspace.current?.workspaceSlug ?? '' }),
)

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
        <UButton :to="newRecipePath" icon="i-lucide-plus" :label="t('recipes.new')" />
      </template>
    </AppPageHeader>
    <USkeleton v-if="status === 'pending'" class="h-40" />
    <UEmpty v-else-if="!data?.items.length" icon="i-lucide-book-open" :title="t('recipes.empty')" />
    <RecipeTable v-else :recipes="data.items" />
    <UPagination v-model:page="page" :total="data?.totalCount ?? 0" :items-per-page="20" />
  </div>
</template>
```

`new.vue` — formularz (`RecipeForm`) i `api.recipes.create`, po sukcesie toast i `navigateTo` na adres nowego przepisu;
`[recipe].vue` — ten sam formularz z danymi z `useAsyncData` (przepis po slugu z adresu).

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
  się scalają). Pola: `label` (klucz i18n), `icon`, `route` (nazwa trasy z mapy; `:workspace` = slug otwartej przestrzeni), `menu` (`'workspace'` albo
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
przestrzeni, karta na „Przeglądzie” i strona `/<przestrzen>/notatki`; potem katalog usunięty.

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
        route: 'example.notes', // w web/shared/routes/map.ts: '/:workspace/notatki'
        menu: 'workspace',
        order: 30,
      },
    },
  },
})
```

```vue
<!-- layers/example/app/pages/[workspace]/notes.vue -->
<script setup lang="ts">
definePageMeta({ name: 'example.notes' })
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

### Markdown treści klientów (006b)

Teksty klientów w Markdown („O blogu”, polityka prywatności) przechodzą przez `web/shared/markdown`:
`parseMarkdown` daje drzewo (czysty TypeScript, wspólny z blogiem), `renderMarkdown(h, …)` tworzy z niego węzły
Vue, a komponent `<MostMarkdown :source>` je pokazuje. Nigdy `v-html`: tekst jest zawsze węzłem tekstowym, surowy
HTML wyświetla się tak, jak go wpisano, a link powstaje tylko dla `https:` i `mailto:` (zewnętrzny z
`rel="nofollow noopener noreferrer"`). Obsługiwana składnia jest w komentarzu `markdown.ts`, w ściądze w panelu
(`SiteMarkdownCheatsheet`) i w `test/unit/markdown.test.ts` — zmiana w jednym miejscu wymaga zmiany w pozostałych.

### Warstwa `content` (spec 005)

Przepisy i ich kategorie: `layers/content/` — menu „Przepisy” (`Content.View`), karta na Przeglądzie, strony
`/{przestrzen}/przepisy` i `/{przestrzen}/kategorie` (lista i zakładka Kategorie), `/{przestrzen}/przepisy/nowy`
(tytuł → szkic → edycja) i `/{przestrzen}/przepisy/{przepis}` (edycja według makiety `AdminRecipeEdit`). Czysta logika w `layers/content/app/utils/`
(`recipeForm.ts`, `recipeTimer.ts`, `recipePublishAt.ts`, `recipeSchema.ts`) z testami w `test/unit/recipe*.test.ts`.

**Klucze składników nadaje panel.** Nowy wiersz składnika dostaje klucz od razu (`crypto.randomUUID()`), więc krok
może go wskazać w „Potrzebne w tym kroku” jeszcze przed pierwszym zapisem; klucze z API wracają w `PUT` bez zmian.
Zmiana kolejności nie zmienia kluczy, a usunięcie składnika od razu usuwa jego klucz ze wszystkich kroków
(`removeIngredient`). API przyjmuje taki klucz jako klucz nowego składnika (`docs/api/admin-content.md`).

**Wybierak składników** (`IngredientPicker`, #97): `USelectMenu` z `multiple`, pole wyszukiwania (fokus po otwarciu
tylko od `md`, na telefonie nie wysuwa klawiatury), lista bez grup, ✓ przy wybranych, limit z resztą listy
wyłączoną. Źródło danych to `items` (`IngredientPickerItem`): etykieta jak linia składnika na blogu
(`web/shared/recipe/ingredient.ts`), wyszukiwanie po nazwie i uwadze regułą bloga (`web/shared/text/search.ts`).
Logika w `utils/ingredientPicker.ts` (testy `test/unit/ingredientPicker.test.ts`); wspólny kod z `web/shared` ma
jeden zestaw testów w `test/unit/shared*.test.ts`.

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

- `layouts/default.vue` — panel przestrzeni: ciemny sidebar (znak przestrzeni, menu z warstw), górny pasek, treść
  na `bg-page`.
- `layouts/operator.vue` — Centrum operatora: ciemniejszy sidebar ze znakiem „Centrum operatora”, menu w sekcjach
  z nagłówkami.
- Znak w nagłówku sidebara: `AppSidebarBrand` — kwadrat 36×36 z pierwszą literą nazwy (Centrum: „M”,
  `bg-operator-accent` + `text-sidebar`, kontrast liter ≥ 4.5:1 sprawdza `test/unit/theme.test.ts`). Rozwinięty:
  nazwa w jednej linii (ucięta wielokropkiem) i „Panel” pod nią (Centrum: bez drugiej linii). Zwinięty: sama
  litera, wyśrodkowana w 64 px w osi ikon menu, pełna nazwa w `title` i `aria-label`. Ten sam znak w szufladzie
  na telefonie.
- `layouts/auth.vue` — logowanie, 403: wyśrodkowana karta.
- Górny pasek (`AppTopBar`), zawsze jeden rząd: przycisk menu (`UDashboardSidebarToggle`, poniżej `lg`) albo
  zwijanie sidebara (`UDashboardSidebarCollapse`, od `lg`), „Przestrzeń” + `WorkspaceSwitcher` (operator:
  „Wszyscy klienci (Centrum)”), pigułka roli („Ty · Operator” / rola), menu użytkownika (język, „Zmień hasło”,
  wylogowanie). Szczegóły na wąskim ekranie: „Responsywność”.
- Sidebar zwijany (od `lg`); szerokość i stan zapamiętane w `localStorage` (`UDashboardGroup storage="local"`).
  Klas widoczności przycisków `UDashboardSidebarToggle` / `UDashboardSidebarCollapse` nie nadpisujemy — mają je
  w motywie Nuxt UI (`lg:hidden` / `hidden lg:flex`); dopisanie `lg:hidden` do „Collapse” ukryło go na każdej
  szerokości i zostawiło telefon bez menu (004c).

## Responsywność

Panel działa na telefonie, tablecie i desktopie. **Mobile-first**: klasy bez prefiksu opisują telefon, a `sm:`,
`md:`, `lg:` rozszerzają układ na szersze ekrany (nie odwrotnie). Wyjątek: drobne poprawki tylko dla telefonu
przy komponencie, którego wygląd desktopowy jest wzorcem (`max-sm:`, `max-md:`).

### Progi (Tailwind) i co się na nich dzieje

| Próg | Szerokość | Panel |
|---|---|---|
| bazowo | < 640 px (telefon) | górny pasek: menu, skrócony przełącznik przestrzeni (wielokropek), ikona użytkownika; rola w menu użytkownika; nagłówek strony: tytuł nad akcjami, przyciski na pełną szerokość; okna (`UModal`) jako arkusz od dołu; pola 16 px |
| `sm` | ≥ 640 px | „Przestrzeń” i pigułka roli w górnym pasku, imię przy ikonie użytkownika; tytuł i akcje obok siebie; okna wyśrodkowane |
| `md` | ≥ 768 px | tabele zamiast kart (Członkowie, Przepisy); akcje edycji przepisu w nagłówku zamiast paska na dole; cele dotyku jak na desktopie |
| `lg` | ≥ 1024 px | sidebar widoczny i zwijany; formularze dwukolumnowe (edycja przepisu: treść + Publikacja/Zdjęcia/SEO) |

Poniżej `lg` sidebar to **szuflada** (`USlideover` z `UDashboardSidebar`, ten sam nagłówek i menu): otwiera ją
przycisk menu po lewej w górnym pasku, zamyka wybór pozycji (zmiana trasy), Escape, kliknięcie obok i „×”;
fokus wraca na przycisk. Działa w obu layoutach (przestrzeń i Centrum).

### Wzorce

- **Tabela → karty.** Komponent listy renderuje oba widoki: `UTable` z `hidden md:block` i listę kart z
  `md:hidden` (`data-testid="…-table"` / `"…-cards"`). Karta: najważniejsze pola, akcje w menu „⋯”
  (`UDropdownMenu`, przycisk 44 × 44 px), cała karta jako link, gdy wiersz prowadzi do szczegółów. Czysty CSS,
  bez `useBreakpoints` — brak mignięcia układu i jednej ścieżki w testach. Przykłady: `MemberTable`, `RecipeTable`.
- **Wiersze formularza zależne od szerokości karty.** Gdy wiersz ma się zmieścić w kolumnie, a nie w oknie
  (składniki przepisu w lewej kolumnie na 1024 px), używamy container queries: `@container` na opakowaniu, układ
  wiersza od `@2xl:` (42 rem), poniżej karta na element (`RecipeIngredientsCard`). Etykiety pól widoczne na kartach,
  w układzie wiersza `@2xl:sr-only` (nagłówki kolumn są nad wierszami).
- **Pasek akcji na dole.** Długi formularz na telefonie ma główne akcje (Zapisz / Opublikuj) w pasku
  `sticky -bottom-5 sm:-bottom-12 … md:hidden` na końcu strony, z `pb-[calc(0.75rem+env(safe-area-inset-bottom))]`; od `md` te same
  przyciski są w nagłówku. Pasek jest w przepływie (nie `fixed`), więc przewinięty do końca stoi pod ostatnią kartą,
  zamiast ją zasłaniać. Ujemne marginesy (`-mx-5 -mb-5 sm:-mx-8 sm:-mb-12`) wyrównują go do krawędzi treści
  layoutu, a ujemne `bottom` — do dolnej krawędzi ekranu (`sticky` liczy odstęp od wnętrza paddingu przewijanego
  `UDashboardPanel`, więc `bottom-0` zostawiłoby pasek 20 px nad krawędzią). Przykład: `recipes/[recipe].vue`.
- **Modal → arkusz.** Poniżej `sm` każdy `UModal` jest arkuszem od dołu ekranu na pełną szerokość — globalnie
  w `app.config.ts` (`modal.compoundVariants`), bez zmian w ekranach.
- **Przesuwanie na liście.** Uchwyt do przeciągania tylko od `md` (HTML5 drag and drop nie działa dotykiem);
  ↑/↓ zawsze, poniżej `md` obok siebie i 44 × 44 px (`RecipeReorderButtons`).

### Zasady

- **Cele dotyku min. 44 × 44 px** poniżej `md`: przyciski z ikoną `size-11` / `max-md:size-11`, małe „×” na
  pigułkach z powiększonym polem kliknięcia (`after:-inset-3`), przełączniki i pola wyboru z etykietą
  `min-h-11`. Kontrolki `lg` (domyślne) mają już 44 px wysokości.
- **Nic tylko po najechaniu myszą**: akcja jest widoczna albo w menu „⋯”; `hover:` tylko jako ozdoba.
- **Pola**: właściwy `type` / `inputmode` (`email`, `search`, `inputmode="decimal"` dla ilości, `UInputNumber`
  dla liczb); na telefonie 16 px (`max-sm:text-base` w `app.config.ts`), więc iOS nie powiększa strony przy
  fokusie. Meta viewport: `width=device-width, initial-scale=1` (`nuxt.config.ts`), **bez** `maximum-scale` /
  `user-scalable=no` — powiększanie zostaje dostępne.
- **Bez przewijania strony w poziomie** na żadnej szerokości od 360 px: elementy flex/grid z tekstem mają
  `min-w-0`, siatki kart `minmax(min(<szerokość>,100%),1fr)`, stałe szerokości (`w-64`) dopiero od `sm:`.
  Przewijanie w poziomie dozwolone tylko wewnątrz elementu, który jest do tego przeznaczony (np. szeroka tabela od `md`).
- **Szerokości kontrolne: 360, 390, 768, 1024, 1440 px.** Każdy ekran sprawdzamy na nich w przeglądarce
  (emulacja szerokości); na 360 px: `document.documentElement.scrollWidth <= clientWidth` (i to samo dla
  przewijanego `UDashboardPanel`).
- **Testy progów**: happy-dom nie liczy media ani container queries, więc testy sprawdzają strukturę obu widoków i
  klasy progów (`md:hidden`, `hidden md:block`, `lg:hidden`), a zachowanie na progach potwierdzają zrzuty.
- Specyfikacja ekranu opisuje także układ na telefonie (co się chowa, co przechodzi do menu, co staje się kartą).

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

## Blog (`web/blog`)

Szablon bloga klienta (spec 006c): Nuxt 4 SSR budowany `nuxt generate` do statycznych plików (Azure Static Web
Apps). Te same zasady co w panelu (i18n, mapa tras, właściwości logiczne CSS, testy), z odrębnościami:

- **Dane tylko z Delivery API**, tylko przy budowaniu (`lib/delivery`). Zmienne: `MOST_DELIVERY_URL`,
  `WORKSPACE_SLUG`, `MOST_BUILD_KEY` (nagłówek `X-Most-Build-Key`), `MOST_MEDIA_ORIGIN` (do `img-src`),
  `MOST_BLOG_FIXTURE_DIR` (atrapa). Czytane w chwili użycia, nigdy w `runtimeConfig`, więc nie trafiają do
  wyniku. `npm run generate:fixture` buduje z `test/fixtures/delivery` (fikcyjna domena `blog.example`), bez
  sieci — tak buduje CI.
- **Moduł `modules/blog-build.ts`** wczytuje dane raz, podaje trasy do prerenderu (bez `crawlLinks`), dopisuje
  kolor akcentu z `/site` i po budowaniu zapisuje `sitemap.xml`, `robots.txt`, `search-index.json`,
  `build-info.json` i `staticwebapp.config.json` (przekierowania 301, CSP ze skrótami).
- **Strony dostają widoki, nie odpowiedzi API** (`lib/blog/view.ts`, `useBlogPage`): w HTML i `_payload` są
  tylko pola potrzebne stronie (pilnuje `npm run check:output`).
- **Mało JS**: z Nuxt UI tylko Tailwind i czcionki (pluginy runtime usunięte w `app:resolve`), komponenty to zwykły
  HTML i CSS, ikony przez `BlogIcon` (kształty z `@iconify-json/lucide`, `scripts/icons.mjs`). Tryb gotowania
  ładowany dopiero po otwarciu (`LazyCookMode`). Wagę mierzy `node scripts/js-weight.mjs <ścieżka>`.
- **SEO**: JSON-LD `Recipe`, `BreadcrumbList`, `WebSite`; kanoniczny adres każdej strony, także stron listy;
  `/szukaj` z `noindex`. Teksty klientów tylko przez `MostMarkdown`.
- **Podgląd**: `npm run preview` serwuje wynik z nagłówkami i kompresją jak Static Web Apps; zrzuty
  `npm run screenshots -- --spec <nr> --origin <adres podglądu>` (zdjęcia z atrapy zastępowane obrazkami
  zastępczymi), Lighthouse lokalnie przez `npx lighthouse`.

CSP bloga (`lib/blog/static.ts`): `script-src 'self' <skróty>` (skrypt `window.__NUXT__`; bloki
`application/json` i `ld+json` się nie wykonują, więc nie potrzebują skrótów), `style-src 'self'`,
`img-src 'self' <MOST_MEDIA_ORIGIN>` (budowanie przerywa się, gdy zdjęcie pochodzi z innego originu),
`connect-src 'self'`, bez zewnętrznych skryptów, czcionek i ciasteczek.

## Testy

- `test/unit` (środowisko `node`): czysta logika — `SessionManager`, klient API, `safeRedirect`, slug, reguła liczby
  mnogiej, wybór języka, mapowanie błędów, CSP, zgodność motywu.
- `test/nuxt` (środowisko `nuxt`, happy-dom): komponenty i strony przez `mountSuspended`; klient API podmieniony
  przez `mockNuxtImport('useApi', () => () => fakeApi)` (`test/nuxt/support/fakeApi.ts`).
- Każdy ekran: render + główna ścieżka (np. wysłanie formularza woła API z właściwymi danymi) + błąd z API (przy
  polu albo toast).
- Teksty w testach po polsku (`usePolish()`), bo polska wersja jest źródłowa.
