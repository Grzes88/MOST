# Admin API — treści (przepisy, kategorie, zdjęcia)

Specyfikacja: [`docs/specs/005-przepisy.md`](../specs/005-przepisy.md) (części 005a i 005b). Wszystkie trasy wymagają
zalogowanego użytkownika (JWT) i dostępu do przestrzeni; prefiks `api/workspaces/{workspaceId}/`.
Błędy w formacie z `docs/backend.md` (wzorzec 9) (`code`, `reason`, `errors`, `traceId`, `statusCode`). Enumy jako tekst (`"Recipe"`, `"Easy"`).

## Trasy

| Metoda | Trasa | Uprawnienie | Odpowiedź |
|---|---|---|---|
| GET | `recipes?status&categoryId&tag&search&page&pageSize&sort` | `Content.View` | `PagedResult<RecipeListItemDto>` |
| GET | `recipes/{id}` | `Content.View` | `RecipeDto` (z `version`) |
| GET | `recipes/by-slug/{slug}` | `Content.View` | `RecipeDto`; stary slug opublikowanego przepisu też (zob. „Slug i przekierowania”) |
| POST | `recipes` `{ title }` | `Content.Create` | 201 + id nowego szkicu |
| PUT | `recipes/{id}` (całość z `version`) | `Content.Edit`; opublikowany/zaplanowany także `Content.Publish` | 204 |
| POST | `recipes/{id}/publish` `{ publishAt? }` | `Content.Publish` | 204 |
| POST | `recipes/{id}/unpublish` | `Content.Publish` | 204 |
| DELETE | `recipes/{id}` (tylko szkic) | `Content.Delete` | 204 |
| GET | `content-categories?type=Recipe&page&pageSize` | `Content.View` | `PagedResult<ContentCategoryDto>` (wg `sortOrder`) |
| GET | `content-categories/{id}` | `Content.View` | `ContentCategoryDto` |
| POST | `content-categories` `{ type, name }` | `Content.Edit` | 201 + id |
| PUT | `content-categories/{id}` `{ name, slug? }` | `Content.Edit` | 204 |
| PUT | `content-categories/order` `{ type, ids }` | `Content.Edit` | 204 |
| DELETE | `content-categories/{id}` | `Content.Delete` | 204 |
| GET | `media/{id}` | `Content.View` | `MediaAssetDto` |
| POST | `media` (multipart: `file`, `altText?`) | `Content.Create` | 201 + `MediaAssetDto` |
| PUT | `media/{id}` `{ altText }` | `Content.Edit` | 200 + `MediaAssetDto` |
| DELETE | `media/{id}` (tylko nieużywane) | `Content.Delete` | 204 |

Lista przepisów:
- `status`: `Draft`, `Scheduled` (opublikowany z datą w przyszłości), `Published` (widoczny teraz). Pole `status`
  w odpowiedziach jest wyliczane tak samo.
- `sort`: `updatedAt`, `title`, `publishedAt`, `createdAt`, z `-` na początku malejąco; domyślnie `-updatedAt`.
- `search` szuka w tytule bez rozróżniania wielkości liter, `tag` — dokładny tag.
- `thumbnail` — najmniejszy wariant zdjęcia głównego (`{ url, width, height }`, najwyżej 400 px szerokości) albo
  `null` bez zdjęcia.

## Przepis (`GET recipes/{id}`, ciało `PUT recipes/{id}`)

```json
{
  "version": 752,
  "title": "Żurek na zakwasie",
  "slug": "zurek-na-zakwasie",
  "summary": "Kwaśna zupa na zakwasie żytnim.",
  "categoryId": "01a24c46-292f-7de0-89b1-f864e52a3532",
  "tags": ["wielkanoc", "zupy"],
  "seoTitle": "Żurek",
  "seoDescription": "Przepis na żurek.",
  "coverImageId": "01a24c8d-70cc-7d6a-9d92-e08889326a73",
  "recipe": {
    "servings": 4,
    "prepMinutes": 20,
    "cookMinutes": 40,
    "difficulty": "Easy",
    "tip": "Najlepszy na drugi dzień.",
    "ingredients": [
      { "key": "0193a5f2-7c1e-7b2a-9d3e-111111111111", "quantity": 500, "unit": "ml", "name": "Zakwas na żurek", "note": null, "group": "Zupa" },
      { "key": "0193a5f2-7c1e-7b2a-9d3e-222222222222", "quantity": 4, "unit": "szt.", "name": "Biała kiełbasa", "note": null, "group": "Zupa" },
      { "key": null, "quantity": null, "unit": null, "name": "Sól", "note": "do smaku", "group": "Zupa" }
    ],
    "steps": [
      { "text": "Ugotuj kiełbasę w 1,5 l wody.", "timerSeconds": 1200, "timerLabel": "gotowanie kiełbasy", "ingredientKeys": ["0193a5f2-7c1e-7b2a-9d3e-222222222222"] },
      { "text": "Wlej zakwas i zagotuj.", "timerSeconds": null, "timerLabel": null, "ingredientKeys": ["0193a5f2-7c1e-7b2a-9d3e-111111111111"] },
      { "text": "Dopraw solą.", "timerSeconds": null, "timerLabel": null, "ingredientKeys": [] }
    ]
  }
}
```

`GET` zwraca to samo oraz `id`, `status`, `publishedAt`, `createdAt`, `createdBy`, `updatedAt`, `updatedBy`;
każdy składnik ma wtedy `key` (składnik „Sól” dostał klucz na serwerze). Zamiast `coverImageId` `GET` zwraca
`coverImage` — całe zdjęcie (`MediaAssetDto`, niżej) albo `null`.

### Zdjęcie główne
- `coverImageId` w `PUT` — zdjęcie wgrane wcześniej przez `POST media`; `null` albo brak pola usuwa zdjęcie
  z przepisu (samo zdjęcie zostaje). `PUT` to zapis całości, więc panel odsyła `coverImage.id` z `GET`.
- Zdjęcie musi należeć do tej samej przestrzeni: identyfikator spoza niej (albo nieistniejący) →
  400 `content.cover_image_invalid`.

### Klucze składników (tryb gotowania)
- `key` składnika nie zmienia się przy edycji ani zmianie kolejności — wysyłaj go z powrotem.
- Nowy składnik: `key` puste (serwer nada) albo nowy `Guid` z panelu — wtedy kroki z tego samego zapisu mogą
  go od razu wskazać w `ingredientKeys`.
- `ingredientKeys` kroku (0–20, bez powtórzeń) muszą wskazywać składniki przepisu → inaczej
  400 `content.step_ingredient_unknown` / `content.step_ingredient_duplicate`.
- Usunięcie składnika usuwa jego klucz ze wszystkich kroków (klucze składników usuniętych w tym samym zapisie są
  pomijane bez błędu).
- `quantity` to liczba dziesiętna > 0 albo `null` („do smaku”); przeliczanie porcji robi front.

### Limity
Tytuł 3–120, slug a–z/0–9/`-` do 120, opis do 300, do 15 tagów (2–40 znaków, małe litery, bez powtórzeń),
SEO tytuł do 70, opis do 160. Porcje 1–50, przygotowanie 0–1440 min, gotowanie 0–2880 min, wskazówka do 1000.
Składniki do 60 (nazwa 1–100, jednostka do 20, uwagi do 100, grupa do 40), kroki do 40 (tekst 1–2000, minutnik
1–86 400 s, nazwa minutnika do 40). W szkicu wszystko poza tytułem i slugiem może być puste.

### Wersja i konflikty
`version` z `GET` trzeba odesłać w `PUT`. Jeśli ktoś zmienił przepis w międzyczasie →
409 `content.concurrency_conflict` (panel proponuje przeładowanie).

### Slug i przekierowania
Nowy przepis dostaje slug z tytułu (transliteracja polskich znaków, `-2`, `-3`… przy kolizji). Zmiana slugu
**opublikowanego** przepisu zapisuje stary slug jako przekierowanie (`content.content_slug_redirects`); stary slug
jest wtedy zajęty dla innych treści (409 `content.slug_taken`). Powrót do własnego starego slugu usuwa przekierowanie.

Slugi `nowy` i `strona` są zarezerwowane (adres strony dodawania w panelu, `/{przestrzen}/przepisy/nowy`, i strony
listy na blogu, `/przepisy/strona/2`): slug z tytułu je pomija (`nowy-2`, `strona-2`), a zmiana slugu na jeden
z nich → 400 `content.slug_reserved`. Przepisy, które miały taki slug przed rezerwacją, zachowują go.

`GET recipes/by-slug/{slug}` (`Content.View`) zwraca `RecipeDto` przepisu o tym slugu — panel otwiera tak adres
`/{przestrzen}/przepisy/{slug}`. Stary slug opublikowanego przepisu (przekierowanie) też go znajduje; wtedy `slug`
w odpowiedzi jest inny niż w zapytaniu, a panel podmienia adres (`router.replace`). Stary slug szkicu nie zostawia
przekierowania → 404.

### Publikacja
`POST recipes/{id}/publish` bez ciała albo z `{ "publishAt": null }` publikuje teraz; data w przyszłości planuje,
w przeszłości → 400 `content.publish_at_in_past`. Niekompletny przepis → 400 `content.recipe_incomplete` z brakami
per pole:

```json
{
  "code": "content.recipe_incomplete",
  "reason": "Przepis nie jest gotowy do publikacji. Uzupełnij brakujące pola.",
  "errors": {
    "summary": ["Podaj krótki opis."],
    "categoryId": ["Wybierz kategorię."],
    "recipe.servings": ["Podaj liczbę porcji."],
    "recipe.ingredients": ["Dodaj co najmniej jeden składnik."],
    "recipe.steps": ["Dodaj co najmniej jeden krok."],
    "recipe.coverImage": ["Dodaj zdjęcie główne."]
  },
  "statusCode": 400
}
```

Zdjęcie główne jest wymagane razem z tekstem alternatywnym (005b): bez zdjęcia — `content.cover_image_required`,
ze zdjęciem bez tekstu alternatywnego — `content.cover_image_alt_text_required` (oba pod kluczem `recipe.coverImage`).
Przepisy opublikowane przed 005b bez zdjęcia nadal da się czytać, zmieniać i wycofać; ponowna publikacja wymaga
zdjęcia.

## Kategorie
- Slug z nazwy (z `-2`… przy kolizji); `PUT` z `slug` zmienia go jawnie (409 `content.slug_taken` przy kolizji).
- `PUT content-categories/order` — `ids` musi zawierać każdą kategorię typu dokładnie raz
  (400 `content.category_order_invalid`).
- Usunięcie kategorii z przepisami → 409 `content.category_in_use`.

## Zdjęcia (`media`, 005b)

`POST media` — `multipart/form-data` z polem `file` (JPEG, PNG albo WebP, do 10 MB) i opcjonalnym `altText`
(do 200 znaków). Typ pliku rozpoznawany po zawartości (sygnaturze), nie po nazwie ani nagłówku. Przy wgraniu API:
sprawdza rozmiar w pikselach z nagłówka **przed** dekodowaniem (do 40 MP), obraca zdjęcie według EXIF, usuwa
wszystkie metadane (EXIF z GPS, XMP, profil ICC) i zapisuje warianty WebP o szerokości 400, 800 i 1600 px — bez
powiększania (zdjęcie 600 px ma warianty 400 i 600). **Oryginał nie jest przechowywany.**

```json
{
  "id": "01a24c8d-70cc-7d6a-9d92-e08889326a73",
  "contentType": "image/jpeg",
  "width": 3000,
  "height": 4000,
  "sizeBytes": 72235,
  "altText": "Żurek w glinianej misce",
  "variants": [
    { "url": "https://stmedia….blob.core.windows.net/media/01a24c8d-6bae-…/01a24c8d-70cc-…/400.webp", "width": 400, "height": 533 },
    { "url": "https://stmedia….blob.core.windows.net/media/01a24c8d-6bae-…/01a24c8d-70cc-…/800.webp", "width": 800, "height": 1067 },
    { "url": "https://stmedia….blob.core.windows.net/media/01a24c8d-6bae-…/01a24c8d-70cc-…/1600.webp", "width": 1600, "height": 2133 }
  ],
  "createdAt": "2026-12-06T18:11:07.596167+00:00"
}
```

- `contentType`, `width`, `height`, `sizeBytes` opisują wgrany plik (wymiary po obrocie według EXIF); każdy
  wariant to `image/webp`, od najmniejszego.
- Adresy są absolutne (`Media:PublicBaseUrl`): pliki leżą w publicznym kontenerze `media` pod
  `{workspaceId}/{assetId}/{width}.webp` z `Cache-Control: public, max-age=31536000, immutable` — plik pod danym
  adresem nigdy się nie zmienia (nowe zdjęcie = nowe `id`). Kontenera nie da się listować.
- Błędy wgrania: brak pliku albo plik ponad 10 MB → 400 `common.validation_failed` z `errors.file`; całe żądanie
  ponad limit endpointu (10 MB + 64 KB) → 413 `common.request_too_large`; inny format →
  400 `content.media_type_unsupported`; za dużo pikseli → 400 `content.media_too_many_pixels`; plik uszkodzony →
  400 `content.media_invalid`.
- `PUT media/{id}` `{ "altText": "…" }` — pusty tekst usuwa opis; do 200 znaków (`errors.altText`).
- `DELETE media/{id}` — usuwa wiersz i pliki wariantów; zdjęcie użyte w treści (np. jako zdjęcie główne) →
  409 `content.media_in_use`.
- Zdjęcia innej przestrzeni nie istnieją (404) — również jako `coverImageId` (400 `content.cover_image_invalid`).
