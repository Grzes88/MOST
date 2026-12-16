# Delivery API — publiczne przepisy dla frontów

Specyfikacja: [`docs/specs/005-przepisy.md`](../specs/005-przepisy.md), część 005d („Delivery API”, „Tryb gotowania —
dane teraz”). Delivery API czytają fronty klientów (Blog w 006, renderowany po stronie serwera). API jest
**publiczne i tylko do odczytu**. Nie wymaga logowania, nie ustawia ciasteczek i nie ma CORS, bo fronty wołają je
ze swojego serwera, nie z przeglądarki. Enumy są zwracane jako tekst (`"Easy"`), daty w UTC (ISO 8601).

## Trasy

Prefiks: `api/delivery/{workspaceSlug}/`, gdzie `workspaceSlug` to slug przestrzeni, np. `rondelek`.

| Metoda | Trasa | Odpowiedź |
|---|---|---|
| GET | `recipes?category&tag&page&pageSize` | `PagedResult<DeliveryRecipeListItemDto>`, od najnowszych |
| GET | `recipes/{slug}` | `DeliveryRecipeDto`; stary slug → **301** |
| GET | `recipes/{slug}/related?limit=3` | `DeliveryRecipeListItemDto[]` z tej samej kategorii |
| GET | `categories?type=Recipe&page&pageSize` | `PagedResult<DeliveryCategoryDto>` w kolejności z panelu |
| GET | `site` | `DeliverySiteDto`: ustawienia bloga (006b) |
| GET | `redirects?type=Recipe&page&pageSize` | `PagedResult<DeliverySlugRedirectDto>`: stare slugi widocznych przepisów (006b) |

- **Widoczny przepis** to przepis opublikowany (`Published`), którego chwila publikacji już nadeszła
  (`publishedAt ≤ teraz`). Szkic i przepis zaplanowany na później są niewidoczne wszędzie: na listach,
  w licznikach kategorii, w „podobnych” i pod własnym adresem.
- `recipes`: `category` to slug kategorii (nieznany daje pustą listę), `tag` musi pasować dokładnie.
  `pageSize` wynosi 1–100, domyślnie 20.
- `related`: pozostałe widoczne przepisy z kategorii przepisu, od najnowszych. `limit` 1–12, domyślnie 3, inna
  wartość daje 400 `common.validation_failed` z błędem przy `limit`. Trasa przyjmuje tylko **aktualny** slug,
  stary daje 404 (front i tak zna aktualny slug z `recipes/{slug}`).
- `categories`: wszystkie kategorie typu (także z `recipeCount: 0`; front decyduje, czy je pokazać).

## Przestrzeń z adresu i izolacja

1. `DeliveryContextMiddleware` (`src/Most.Infrastructure/Context/`) odczytuje `{workspaceSlug}`, ustawia
   **anonimowego** czytelnika (`ActorKind.Anonymous`, bez uprawnień) i przestrzeń w kontekście wykonania. Token
   wysłany przy okazji jest pomijany, więc właściciel też nie zobaczy przez Delivery swojego szkicu.
2. Handlery w `Features/Content/Delivery/` wykonują zwykłe zapytania z globalnym filtrem przestrzeni. Nie używają
   `IgnoreQueryFilters` ani `context.Actor`, czego pilnuje `DeliveryConventionTests`.
3. **Domena (006):** rozpoznawanie przestrzeni po domenie bloga dochodzi wyłącznie w
   `DeliveryContextMiddleware.ResolveAsync` i `DeliveryWorkspaceStore`. Handlery i kontrolery się nie zmieniają.

Przestrzeń jest trzymana w cache 5 minut. Zawieszenie przestrzeni unieważnia ten cache od razu, tak samo jak dla
panelu. Nieznane slugi nie trafiają do cache.

## 404 bez rozróżniania przyczyny

Nieznana, zawieszona albo demo przestrzeń, slug przestrzeni w złym formacie, szkic, przepis zaplanowany na później
i nieistniejący przepis dostają **ten sam** 404: ten sam kod, treść i nagłówki. Różni się tylko `traceId`:

```json
{
  "code": "content.delivery_not_found",
  "reason": "Nie znaleziono strony.",
  "errors": null,
  "traceId": "00-6f1c…-01",
  "statusCode": 404
}
```

Język `reason` wynika z `Accept-Language` (`pl` domyślnie, `en`), nigdy z przestrzeni, bo inaczej język odpowiedzi
zdradzałby, że przestrzeń istnieje. Listy, kategorie i `related` niedostępnej przestrzeni też dają ten 404, a nie
pustą listę. Obie drogi kosztują podobnie, 1–2 zapytania do bazy.

## Przepis — `GET recipes/{slug}`

```json
{
  "slug": "zurek-na-zakwasie",
  "title": "Żurek na zakwasie",
  "summary": "Kwaśna zupa na zakwasie żytnim.",
  "language": "pl",
  "image": {
    "alt": "Żurek w glinianej misce",
    "width": 1600,
    "height": 1067,
    "variants": [
      { "url": "https://stmedia….blob.core.windows.net/media/0193…/0194…/400.webp", "width": 400, "height": 267 },
      { "url": "https://stmedia….blob.core.windows.net/media/0193…/0194…/800.webp", "width": 800, "height": 533 },
      { "url": "https://stmedia….blob.core.windows.net/media/0193…/0194…/1600.webp", "width": 1600, "height": 1067 }
    ]
  },
  "category": { "name": "Zupy", "slug": "zupy" },
  "tags": ["wielkanoc", "zupy"],
  "servings": 4,
  "difficulty": "Easy",
  "times": {
    "prepMinutes": 20, "cookMinutes": 40, "totalMinutes": 60,
    "prepTime": "PT20M", "cookTime": "PT40M", "totalTime": "PT1H"
  },
  "ingredients": [
    { "key": "0193a5f2-7c1e-7b2a-9d3e-111111111111", "quantity": 500, "unit": "ml", "name": "Zakwas na żurek", "note": null, "group": "Zupa", "text": "500 ml Zakwas na żurek" },
    { "key": "0193a5f2-7c1e-7b2a-9d3e-222222222222", "quantity": 0.5, "unit": "kg", "name": "Biała kiełbasa", "note": "parzona", "group": "Zupa", "text": "0,5 kg Biała kiełbasa (parzona)" },
    { "key": "0193a5f2-7c1e-7b2a-9d3e-333333333333", "quantity": null, "unit": null, "name": "Sól", "note": "do smaku", "group": "Zupa", "text": "Sól (do smaku)" }
  ],
  "steps": [
    { "text": "Ugotuj kiełbasę w 1,5 l wody.", "timerSeconds": 1200, "timerLabel": "gotowanie kiełbasy", "ingredientKeys": ["0193a5f2-7c1e-7b2a-9d3e-222222222222"] },
    { "text": "Wlej zakwas i zagotuj.", "timerSeconds": null, "timerLabel": null, "ingredientKeys": ["0193a5f2-7c1e-7b2a-9d3e-111111111111"] }
  ],
  "tip": "Najlepszy na drugi dzień.",
  "publishedAt": "2026-12-07T08:00:00+00:00",
  "updatedAt": "2026-12-07T07:14:03.512+00:00",
  "seo": { "title": "Żurek na zakwasie — przepis", "description": "Przepis na żurek." }
}
```

- **schema.org/Recipe** (JSON-LD buduje front): `title` → `name`, `summary` → `description`, `image.variants[].url`
  → `image`, `times.*Time` → `prepTime`/`cookTime`/`totalTime`, `servings` → `recipeYield`, `ingredients[].text`
  → `recipeIngredient`, `steps[].text` → `recipeInstructions` (`HowToStep`), `category.name` → `recipeCategory`,
  `tags` → `keywords`, `publishedAt` → `datePublished`, `updatedAt` → `dateModified`, `language` → `inLanguage`.
- **Tryb gotowania:** `quantity` dotyczy porcji bazowych (`servings`), a front przelicza ją na wybraną liczbę.
  `quantity: null` oznacza ilość „do smaku” bez przeliczania. `steps[].ingredientKeys` wskazują `ingredients[].key`
  („Potrzebne w tym kroku”). Brak `timerLabel` oznacza, że front pokazuje „Krok N”. `group` to nagłówek grupy
  na liście składników.
- `ingredients[].text` to linia do wyświetlenia dla porcji bazowych, z liczbą zapisaną w języku przestrzeni
  (`0,5` dla `pl`).
- `image` ma wymiary największego wariantu. Bez zdjęcia jest `null`, ale opublikowanie wymaga zdjęcia z tekstem
  alternatywnym, więc `null` zdarza się tylko przy przepisach opublikowanych przed 005b.
- `seo.title`/`seo.description` przyjmują wartości z panelu, a gdy są puste — `title`/`summary`.
- Odpowiedź **nie zawiera** identyfikatorów treści, kategorii, zdjęć ani użytkowników, a także `version`,
  `status`, `createdAt`, `createdBy` ani `updatedBy`.

## Lista — `GET recipes`

```json
{
  "items": [
    {
      "slug": "zurek-na-zakwasie",
      "title": "Żurek na zakwasie",
      "summary": "Kwaśna zupa na zakwasie żytnim.",
      "image": { "alt": "Żurek w glinianej misce", "width": 1600, "height": 1067, "variants": [ … ] },
      "category": { "name": "Zupy", "slug": "zupy" },
      "tags": ["wielkanoc", "zupy"],
      "servings": 4,
      "difficulty": "Easy",
      "times": { "prepMinutes": 20, "cookMinutes": 40, "totalMinutes": 60, "prepTime": "PT20M", "cookTime": "PT40M", "totalTime": "PT1H" },
      "publishedAt": "2026-12-07T08:00:00+00:00",
      "updatedAt": "2026-12-07T07:14:03.512+00:00"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1
}
```

`related` zwraca tablicę takich samych pozycji (bez stronicowania; najwyżej `limit`).

## Kategorie — `GET categories?type=Recipe`

```json
{
  "items": [
    { "name": "Zupy", "slug": "zupy", "recipeCount": 12 },
    { "name": "Desery", "slug": "desery", "recipeCount": 0 }
  ],
  "page": 1,
  "pageSize": 100,
  "totalCount": 2,
  "totalPages": 1
}
```

`recipeCount` liczy tylko przepisy widoczne teraz.

## Ustawienia bloga — `GET site`

Ustawienia z panelu („Ustawienia bloga”); przestrzeń bez zapisanych ustawień dostaje wartości domyślne (nazwa
przestrzeni, akcent `#C2410C`, reszta `null`):

```json
{
  "name": "Rondelek",
  "tagline": "Kuchnia domowa krok po kroku",
  "accentColor": "#C2410C",
  "contactEmail": "kontakt@example.com",
  "socialLinks": {
    "youTube": "https://www.youtube.com/@rondelek",
    "instagram": null,
    "facebook": null,
    "tikTok": null,
    "pinterest": null
  },
  "about": "## O mnie\n\nGotuję od lat…",
  "privacyPolicy": null,
  "domain": "rondelek.goodpages.eu",
  "language": "pl",
  "nextPublishAt": "2026-12-14T08:00:00+00:00"
}
```

- `about` i `privacyPolicy` to Markdown w podzbiorze MOST (`web/shared/markdown/markdown.ts`): bez surowego HTML,
  linki tylko `https:` i `mailto:`. Front renderuje go tym samym parserem, nigdy jako HTML.
- `accentColor` ma zawsze kontrast z białym co najmniej 4,5:1, linki social są https na domenach swoich serwisów
  (pilnuje API przy zapisie).
- `domain` ustawia operator; front używa jej do adresów kanonicznych i mapy strony. `null` = jeszcze brak.
- `language` to domyślny język przestrzeni.
- `nextPublishAt`: chwila najbliższego zaplanowanego przepisu albo `null`. Bez tytułu i slugu — zdradza tylko, kiedy
  warto przebudować blog.

## Przekierowania — `GET redirects?type=Recipe`

Stare slugi **widocznych** przepisów, do reguł 301 w hostingu bloga. Stronicowane jak kategorie (`pageSize` 1–100,
domyślnie 100), w stałej kolejności (`from`):

```json
{
  "items": [{ "from": "zurek", "to": "zurek-staropolski" }],
  "page": 1,
  "pageSize": 100,
  "totalCount": 1,
  "totalPages": 1
}
```

## Stary slug — 301

Po zmianie slugu opublikowanego przepisu stary adres dalej działa:

```http
GET /api/delivery/rondelek/recipes/zurek HTTP/1.1

HTTP/1.1 301 Moved Permanently
Location: /api/delivery/rondelek/recipes/zurek-staropolski
Cache-Control: public, max-age=60
ETag: "…"

{ "redirectTo": "zurek-staropolski" }
```

`Location` to pełna ścieżka w Delivery API, a `redirectTo` to aktualny slug, z którego front buduje własny adres
strony (i sam odpowiada przeglądarce 301). Przekierowanie działa tylko do przepisu, który jest widoczny.
W przeciwnym razie zwracany jest 404 jak wyżej.

## Cache HTTP

| Odpowiedź | `Cache-Control` | `ETag` |
|---|---|---|
| 200, 301 | `public, max-age=60` | tak, silny: skrót SHA-256 treści JSON |
| 304 | jak 200 (te same `Cache-Control` i `ETag`), bez treści | tak |
| 4xx (404, 400) | `no-store` | nie |
| 429 | bez nagłówka (z `Retry-After`) | nie |

- Żądanie z `If-None-Match` równym aktualnemu `ETag` (także `*` albo listą tagów) dostaje **304** bez treści.
  Każda zmiana przepisu, kategorii albo widoczności zmienia treść, a więc i `ETag`.
- `Vary` nie jest ustawiany, bo treść 200/301 nie zależy od nagłówków żądania (języka, tokenu). Język mają tylko
  błędy, a te mają `no-store`.
- Zmiana w panelu jest widoczna w cache pośrednim po najwyżej 60 s.

## Limit żądań

- Osobna polityka `Delivery`: **120 żądań na minutę na adres IP klienta** (okno stałe), z licznikiem niezależnym
  od logowania. Konfigurowana jak pozostałe limity: `RateLimiting:Delivery:PermitLimit` i
  `RateLimiting:Delivery:Window` (w Container Apps zmienne `RateLimiting__Delivery__PermitLimit`,
  `RateLimiting__Delivery__Window`). Produkcja używa wartości domyślnej, więc Bicep jej nie ustawia.
- Po przekroczeniu: **429** `common.too_many_requests` z nagłówkiem `Retry-After` (sekundy).
- Za ingressem Container Apps (`ForwardedHeaders:Enabled=true`) limit liczy adres z `X-Forwarded-For`, a dokładniej
  ostatni wpis dopisany przez ingress. Adres dopisany przez klienta na początku nagłówka nic nie zmienia.
- Żądania o nieznane przestrzenie też zużywają limit.

### Klucz budowania (006b)

Blog jest budowany statycznie i przy budowaniu woła Delivery API wiele razy z jednego adresu. Dlatego budowanie
wysyła nagłówek **`X-Most-Build-Key`** z kluczem z Key Vault (`Delivery--BuildKey`, `docs/deploy.md`, krok 18):

- Poprawny klucz: osobna partycja limitu `DeliveryBuild`, **1200 żądań/min** (`RateLimiting:DeliveryBuild:*`).
- Brak klucza, zły klucz albo kilka wartości nagłówka: zwykły limit 120/min na IP. Odpowiedź na zły klucz jest
  **identyczna** jak bez klucza (status, treść, nagłówki), więc klucza nie da się zgadywać.
- API porównuje skróty SHA-256 w stałym czasie i nigdy nie zapisuje klucza w logach. Klucz nie daje dostępu do
  szkiców ani innych danych — tylko wyższy limit.
- Bez skonfigurowanego klucza (dev, testy) nagłówek jest pomijany.

## Wersjonowanie modelu

- Model odpowiedzi jest publicznym kontraktem frontów. W ramach `api/delivery/…` wolno tylko **dodawać** pola.
  Front ignoruje pola, których nie zna.
- Usunięcie albo zmiana znaczenia lub typu pola to zmiana niezgodna wstecz. Wymaga nowej wersji tras
  (`api/delivery/v2/…`), utrzymania starej do czasu przejścia wszystkich frontów i wpisu w tym pliku.
- Pole, które może nie mieć wartości, zawsze jest w odpowiedzi jako `null` (nie znika).

| Wersja | Wydanie | Zmiany |
|---|---|---|
| 1 | v0.5.0 (005d) | Pierwsza wersja: przepisy, lista, podobne, kategorie. |
| 2 | 006b | Dodane trasy `site` i `redirects`; nagłówek `X-Most-Build-Key`. Istniejące odpowiedzi bez zmian. |
