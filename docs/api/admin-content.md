# Admin API — treści (przepisy i kategorie)

Specyfikacja: [`docs/specs/005-przepisy.md`](../specs/005-przepisy.md) (część 005a). Wszystkie trasy wymagają
zalogowanego użytkownika (JWT) i dostępu do przestrzeni; prefiks `api/workspaces/{workspaceId}/`.
Błędy w formacie z `CLAUDE.md` (`code`, `reason`, `errors`, `traceId`, `statusCode`). Enumy jako tekst (`"Recipe"`, `"Easy"`).

## Trasy

| Metoda | Trasa | Uprawnienie | Odpowiedź |
|---|---|---|---|
| GET | `recipes?status&categoryId&tag&search&page&pageSize&sort` | `Content.View` | `PagedResult<RecipeListItemDto>` |
| GET | `recipes/{id}` | `Content.View` | `RecipeDto` (z `version`) |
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

Lista przepisów:
- `status`: `Draft`, `Scheduled` (opublikowany z datą w przyszłości), `Published` (widoczny teraz). Pole `status`
  w odpowiedziach jest wyliczane tak samo.
- `sort`: `updatedAt`, `title`, `publishedAt`, `createdAt`, z `-` na początku malejąco; domyślnie `-updatedAt`.
- `search` szuka w tytule bez rozróżniania wielkości liter, `tag` — dokładny tag.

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
każdy składnik ma wtedy `key` (składnik „Sól” dostał klucz na serwerze).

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
    "recipe.steps": ["Dodaj co najmniej jeden krok."]
  },
  "statusCode": 400
}
```

Zdjęcie główne dochodzi do warunków kompletności w 005b.

## Kategorie
- Slug z nazwy (z `-2`… przy kolizji); `PUT` z `slug` zmienia go jawnie (409 `content.slug_taken` przy kolizji).
- `PUT content-categories/order` — `ids` musi zawierać każdą kategorię typu dokładnie raz
  (400 `content.category_order_invalid`).
- Usunięcie kategorii z przepisami → 409 `content.category_in_use`.
