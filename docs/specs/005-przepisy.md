# 005 — Przepisy: moduł Treści, ekrany w panelu, Delivery API

**Cel:** właściciel bloga dodaje, edytuje i publikuje przepisy w panelu, a blog (spec 006) pobiera opublikowane
przepisy przez publiczne Delivery API. To pierwszy moduł przestrzeni zbudowany na fundamencie z 004.
Wymaga: 002 (przestrzenie, uprawnienia), 003 (Azure, Storage, wdrożenie), 004 (panel na Nuxt + Nuxt UI, warstwy).
Status: zatwierdzona · 06.12.2026

Zakres: model treści z typem **Przepis**, kategorie i tagi, publikacja i planowanie, zdjęcie główne, Admin API,
ekrany panelu według makiety `AdminRecipeEdit`, Delivery API dla frontów.
Poza zakresem: szablon Blog i rozpoznawanie domeny (006), statystyki ugotowań i KPI z makiety `AdminDashboard` (007),
współprace reklamowe i linki śledzone (sekcja „Współpraca” w makiecie — sieć partnerów), autozapis, galeria
i zdjęcia kroków, wersje językowe treści, włączanie/wyłączanie modułów przestrzeni,
akceptacja publikacji (`RequiresPublishApproval`), import przepisów.

## Pojęcia

| Pojęcie | Opis |
|---|---|
| **Treść** (`ContentItem`) | Wspólna część każdej treści przestrzeni: tytuł, adres, opis, status, daty, kategoria, tagi, zdjęcie, SEO. Typ treści (`ContentType`) — dziś tylko `Recipe`; później np. `Offer`, `Event`. |
| **Przepis** (`RecipeDetails`) | Część specyficzna dla przepisu: porcje, czasy, poziom, składniki, kroki, wskazówka. |
| **Kategoria** (`ContentCategory`) | Lista kategorii przestrzeni dla danego typu treści (np. Zupy, Desery), z kolejnością. |
| **Tag** | Wolne słowa kluczowe przy treści (np. „wielkanoc”), bez osobnego słownika. |
| **Status** | `Draft` (szkic), `Published` (opublikowany). „Zaplanowany” = `Published` z datą publikacji w przyszłości. |
| **Adres** (`Slug`) | Część adresu URL przepisu, unikalna w przestrzeni i typie treści. |

Planowanie **nie** wymaga zadań w tle: przepis z `Status = Published` i `PublishedAt` w przyszłości jest
niewidoczny w Delivery API, dopóki ta chwila nie nadejdzie. Hangfire nie jest potrzebny w tej specyfikacji.

## Model danych (moduł `Content`, schemat `content`)

### `ContentItem` — `IWorkspaceOwned`
- `Id`, `WorkspaceId`, `Type` (`Recipe`), `Title` (3–120), `Slug` (a–z, 0–9, `-`, do 120; unikalny w
  (`WorkspaceId`, `Type`)), `Summary` (krótki opis, do 300), `CategoryId?`, `Tags` (do 15, każdy 2–40 znaków,
  małe litery, bez duplikatów; kolumna `text[]` albo `jsonb`), `Status`, `PublishedAt?`, `CoverImageId?`,
  `SeoTitle?` (do 70), `SeoDescription?` (do 160), `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`,
  wersja do optymistycznej współbieżności (`xmin`, jak `RefreshToken`).
- `Recipe` — `RecipeDetails` jako **owned type zapisany w `jsonb`** (`ToJson()`), żeby lista składników i kroków
  była jednym dokumentem z zachowaną kolejnością.
- Metody domenowe: `CreateRecipe(...)`, `Update(...)`, `ChangeSlug(...)`, `Publish(at, now)`, `Unpublish()`,
  `SetCover(...)`. Niezmienniki w encji (`DomainException` z kodami `ContentErrors`).
- Slug domyślnie z tytułu przez transliterację (polskie znaki: ą→a, ć→c, ę→e, ł→l, ń→n, ó→o, ś→s, ź/ż→z),
  przy kolizji dopisek `-2`, `-3`…

### `RecipeDetails` (jsonb)
- `Servings` (1–50, porcje bazowe), `PrepMinutes` (0–1440), `CookMinutes` (0–2880), `Difficulty` (`Easy`, `Medium`, `Hard`),
  `Tip?` (wskazówka, do 1000).
- `Ingredients` (1–60): `Key` (stały identyfikator składnika w przepisie, `Guid` nadawany przy dodaniu, nie zmienia się
  przy edycji ani zmianie kolejności), `Quantity` (liczba dziesiętna > 0 albo brak — np. „do smaku”), `Unit?` (do 20,
  wolny tekst; panel podpowiada: g, kg, ml, l, szt., łyżka, łyżeczka, szklanka, szczypta, ząbek), `Name` (1–100),
  `Note?` (do 100), `Group?` (do 40, np. „Ciasto”, „Krem” — nagłówki grup na liście składników).
- `Steps` (1–40): `Text` (1–2000), `TimerSeconds?` (1–86 400), `TimerLabel?` (do 40, np. „gotowanie kiełbasy”;
  domyślnie „Krok N”), `IngredientKeys` (0–20, **„Potrzebne w tym kroku”** dla trybu gotowania; każdy klucz musi
  wskazywać istniejący składnik, bez powtórzeń → `ContentErrors.StepIngredientUnknown`). Usunięcie składnika usuwa
  jego klucz ze wszystkich kroków.
- Krok to **jedna czynność do wykonania przy garnku** (tryb gotowania pokazuje jeden krok na ekranie). Panel podpowiada,
  gdy krok ma ponad 400 znaków („Rozważ podzielenie kroku — w trybie gotowania jeden krok to jeden ekran”); to
  podpowiedź, nie błąd.

### `ContentCategory` — `IWorkspaceOwned`
- `Id`, `WorkspaceId`, `Type`, `Name` (2–60), `Slug` (unikalny w (`WorkspaceId`, `Type`)), `SortOrder`.
- Usunięcie kategorii z przypisanymi treściami → `ContentErrors.CategoryInUse` (najpierw przenieś treści).

### `ContentSlugRedirect` — `IWorkspaceOwned`
- `WorkspaceId`, `Type`, `OldSlug`, `ContentItemId`, `CreatedAt`. Powstaje, gdy zmienia się slug **opublikowanej** treści
  (stare linki i pozycje w Google nie giną). Unikalny (`WorkspaceId`, `Type`, `OldSlug`); slug nie może kolidować
  z żadnym aktywnym przekierowaniem innej treści.

### `MediaAsset` — `IWorkspaceOwned`
- `Id`, `WorkspaceId`, `ContentType` (MIME), `Width`, `Height`, `SizeBytes`, `AltText?` (do 200), `BlobPath`
  (prefiks wariantów), `CreatedAt`, `CreatedBy`. Usuwany razem z plikami, gdy nie jest używany przez żadną treść.

## Uprawnienia (obszar `Content`, macierz z 002 bez zmian)

| Operacja | Wymagane |
|---|---|
| Lista, szczegóły, kategorie | `Content.View` |
| Utworzenie przepisu, wgranie zdjęcia | `Content.Create` |
| Zmiana **szkicu** | `Content.Edit` |
| Zmiana **opublikowanego** przepisu (zmienia stronę na żywo) | `Content.Edit` **i** `Content.Publish` |
| Publikacja, zaplanowanie, wycofanie publikacji | `Content.Publish` |
| Usunięcie (tylko szkic; opublikowany najpierw wycofać) | `Content.Delete` |
| Kategorie: dodanie, zmiana, kolejność, usunięcie | `Content.Edit` (usunięcie: `Content.Delete`) |

Wynik dla ról domyślnych: Właściciel — wszystko; Redaktor — tworzy i edytuje szkice, nie publikuje;
Podgląd — tylko czyta.

## Admin API (`api/workspaces/{workspaceId}/…`)

| Metoda | Trasa | Opis |
|---|---|---|
| GET | `recipes?status&categoryId&tag&search&page&pageSize&sort` | Lista: tytuł, slug, status (z „zaplanowany” liczonym z daty), kategoria, data publikacji, data zmiany, miniatura |
| GET | `recipes/{id}` | Pełny przepis z wersją (`version`) |
| POST | `recipes` | Nowy szkic (min. tytuł; reszta może być pusta w szkicu — walidacja kompletności przy publikacji) |
| PUT | `recipes/{id}` | Zapis całości z `version`; konflikt → 409 `content_concurrency_conflict` |
| POST | `recipes/{id}/publish` | `{ publishAt? }` — teraz albo w przyszłości; sprawdza kompletność |
| POST | `recipes/{id}/unpublish` | Wycofanie do szkicu |
| DELETE | `recipes/{id}` | Tylko szkic |
| GET/POST/PUT/DELETE | `content-categories[/{id}]?type=Recipe` | Kategorie; `PUT content-categories/order` — kolejność |
| POST | `media` (multipart) | Wgranie zdjęcia → `MediaAsset` z adresami wariantów |
| PUT | `media/{id}` | `AltText` |

Kompletność do publikacji (`ContentErrors.RecipeIncomplete` z listą braków): tytuł, slug, opis, kategoria, porcje,
co najmniej 1 składnik i 1 krok, zdjęcie główne z tekstem alternatywnym (warunek zdjęcia dochodzi w 005b razem
z `MediaAsset`). Szkic może być niekompletny.

Lista domyślnie sortowana po dacie zmiany malejąco; paginacja jak w Centrum operatora.

## Zdjęcia
- Formaty wejściowe: JPEG, PNG, WebP; maks. 10 MB; typ sprawdzany po zawartości (sygnatura pliku), nie po rozszerzeniu.
- Przetwarzanie w API przy wgraniu: obrót według EXIF, **usunięcie metadanych EXIF** (lokalizacja GPS z telefonu!),
  warianty WebP o szerokości 400, 800, 1600 px (bez powiększania mniejszych), zapis wymiarów.
  Biblioteka o licencji MIT/Apache/BSD (np. SkiaSharp albo NetVips) — **nie** ImageSharp (licencja komercyjna powyżej progu).
- Magazyn: **osobne konto Storage na media** (`stmedia<sufiks>`) z kontenerem `media` **publicznym do odczytu**
  (anonimowy odczyt pojedynczych plików, bez listowania); zapis tylko tożsamością `id-most-api`, klucze konta
  wyłączone. Konto z kopiami bazy (`stmost…`) zostaje prywatne. Ścieżka: `{workspaceId}/{assetId}/{width}.webp`.
  Nagłówek `Cache-Control: public, max-age=31536000, immutable` (nazwy plików się nie zmieniają).
- Adresy w API absolutne (bazowy adres mediów z konfiguracji). Własna domena `media.goodpages.eu` i CDN — później
  (Blob Storage nie wystawia HTTPS na własnej domenie bez CDN).
- Bicep: konto, kontener, rola *Storage Blob Data Contributor* dla `id-most-api`, zmienna `Media__PublicBaseUrl`;
  CSP panelu: `img-src` dopuszcza adres konta mediów.

## Panel — warstwa `layers/content` (według makiety `AdminRecipeEdit`)

- Pozycja menu **„Przepisy”** (widoczna przy `Content.View`), karta na Przeglądzie przestrzeni (liczba przepisów,
  szkice, najbliższe zaplanowane — z listy).
- **`/w/[workspaceId]/recipes`** — lista: wyszukiwarka, filtry (status: wszystkie / szkice / zaplanowane /
  opublikowane, kategoria), tabela z miniaturą, tytułem, kategorią, statusem (pigułka: szkic szary,
  zaplanowany z datą, opublikowany zielony) i datą zmiany; przycisk główny „+ Nowy przepis”; pusty stan.
  Zakładka/sekcja **„Kategorie”**: lista z przeciąganiem kolejności, dodanie, zmiana nazwy, usunięcie.
- **`/w/[workspaceId]/recipes/new`** — tytuł → utworzenie szkicu → przejście do edycji.
- **`/w/[workspaceId]/recipes/[recipeId]`** — edycja jak w makiecie:
  - nagłówek: okruszki „Przepisy › Edycja”, tytuł, stan zapisu („Niezapisane zmiany” / „Zapisano 07:14”),
    **Zapisz** i **Opublikuj** / **Zaplanuj** / **Wycofaj** zależnie od statusu i uprawnień; „Podgląd” wyłączony
    z podpowiedzią „Dostępny po uruchomieniu bloga” (006);
  - lewa kolumna: **Podstawowe informacje** (tytuł, krótki opis, kategoria, przygotowanie, gotowanie, porcje bazowe,
    poziom, tagi jako pigułki z „+ tag”), **Składniki** (wiersze: ilość, jednostka z podpowiedziami, składnik, uwagi;
    dodawanie, usuwanie, zmiana kolejności przeciąganiem; podpowiedź „Ilość jako liczba — przeliczanie porcji
    działa automatycznie”; opcjonalne grupy składników), **Kroki** (numerowane pola tekstowe z opcjonalnym minutnikiem
    mm:ss i jego nazwą; pod każdym krokiem **„Potrzebne w tym kroku”** — wybór składników z listy przepisu jako
    pigułki; dodawanie, usuwanie, kolejność), **Wskazówka**;
  - prawa kolumna: **Publikacja** (status, data i godzina publikacji w strefie przeglądarki, zapis w UTC),
    **Zdjęcia** (zdjęcie główne: przeciągnij lub wybierz, podgląd, tekst alternatywny, zmiana/usunięcie),
    **SEO** (adres/slug z edycją, tytuł i opis SEO z licznikami znaków, podgląd wyniku Google na podstawie
    domeny bloga — do 006 `<przestrzeń>.goodpages.eu` jako przykład; znacznik „Dane strukturalne Recipe są kompletne”
    = kompletność do publikacji).
  - Ostrzeżenie przy wyjściu z niezapisanymi zmianami; konflikt wersji (409) → komunikat z opcją przeładowania.
  - Redaktor widzi opublikowany przepis tylko do odczytu (z informacją, że zmiany wymagają uprawnienia publikacji).
- Formularze `UForm` + Zod z tymi samymi limitami co backend; błędy API przy polach.

## Delivery API (publiczne, tylko do odczytu)

Dla frontów klientów (Blog w 006, renderowany po stronie serwera). Przestrzeń wskazana **slugiem w trasie**;
rozpoznawanie przestrzeni po domenie dochodzi w 006.

| Metoda | Trasa | Opis |
|---|---|---|
| GET | `api/delivery/{workspaceSlug}/recipes?category&tag&page&pageSize` | Opublikowane i widoczne (`PublishedAt ≤ teraz`), od najnowszych |
| GET | `api/delivery/{workspaceSlug}/recipes/{slug}` | Pełny przepis; stary slug → 301 z `Location` do nowego (i `redirectTo` w treści) |
| GET | `api/delivery/{workspaceSlug}/categories?type=Recipe` | Kategorie z liczbą widocznych przepisów |
| GET | `api/delivery/{workspaceSlug}/recipes/{slug}/related?limit=3` | Z tej samej kategorii (makieta „Może też Ci zasmakować”) |

- `[AllowAnonymous]`, osobna polityka rate limitingu (np. 120 żądań/min na IP), **bez ciasteczek i bez CORS
  z credentials** (wołane z serwera frontu), `Cache-Control: public, max-age=60` + `ETag` / 304.
- Izolacja: slug → przestrzeń → kontekst wykonania z tą przestrzenią i `ActorKind` anonimowym, dalej **zwykłe
  zapytania z filtrem przestrzeni** (bez `IgnoreQueryFilters`). Nieznana albo zawieszona przestrzeń, przestrzeń demo
  i szkice → 404 bez rozróżniania przyczyny.
- Model odpowiedzi stabilny i wersjonowany w dokumentacji (`docs/api/delivery.md`): pola potrzebne do
  `schema.org/Recipe` (nazwa, opis, zdjęcia z szerokościami, czasy w ISO 8601 `PT30M`, porcje, składniki jako tekst
  i jako dane liczbowe, kroki, kategoria, tagi, daty publikacji i zmiany, SEO). JSON-LD buduje front.
- Dla trybu gotowania: składniki z `key`, `quantity`, `unit`, `name`, `note`, `group`; kroki z `timerSeconds`,
  `timerLabel` i `ingredientKeys` — front przelicza ilości na wybraną liczbę porcji i pokazuje składniki kroku.
- Nie zwraca identyfikatorów użytkowników ani pól wewnętrznych (`CreatedBy`, wersja).

## Tryb gotowania — dane teraz, ekran w 006

Ekran jest częścią publicznego bloga (006, makieta `CookMode`), ale **dane muszą powstać w 005**, żeby przepisy
wpisywane od pierwszego dnia działały w trybie gotowania bez poprawiania. Zakres ekranu w 006 (do zapisania w 006):
- przycisk **„Gotuj krok po kroku”** na stronie przepisu; tryb pełnoekranowy, ciemny, duże przyciski (min. 56–60 px),
  **Wstecz** / **Dalej** / **Zakończ**, przesuwanie palcem i klawisze strzałek, pasek postępu „Krok 2 z 6”;
- **jeden krok na ekranie**, duży tekst, pod nim **„Potrzebne w tym kroku”** z ilościami przeliczonymi na wybraną
  liczbę porcji (wybór porcji przed startem, domyślnie porcje bazowe);
- **minutnik** z kroku: start/pauza/reset, kilka minutników naraz (np. zupa się gotuje, a my kroimy dalej), widoczne
  na każdym ekranie trybu jako pasek, dźwięk i wibracja po czasie, powiadomienie przeglądarki za zgodą;
  minutnik liczy od zapisanej godziny końca (działa po zablokowaniu telefonu i powrocie);
- **ekran nie gaśnie** (Screen Wake Lock API, pigułka „Ekran nie zgaśnie”; bez wsparcia przeglądarki — pigułka znika);
- postęp zapamiętany w przeglądarce (powrót do tego samego kroku po odświeżeniu), bez konta czytelnika.
- Później (poza 006): sterowanie głosem („dalej”), lista zakupów ze składników, statystyka użycia trybu w Analityce.

## Lokalizacja
- Kody błędów w `ContentErrors` z tłumaczeniami `pl`/`en` (zgodnie z 001); etykiety poziomu trudności i statusów
  w tłumaczeniach panelu.
- Treść przepisu jest w języku przestrzeni (`Workspace.DefaultLanguage`); wersje językowe — później.

## Testy i kryteria akceptacji
1. Testy domeny: niezmienniki `ContentItem` i `RecipeDetails`, slug i transliteracja, kompletność do publikacji.
2. Testy integracyjne każdej komendy i zapytania, w tym 401/403 dla każdej roli z tabeli uprawnień,
   konflikt wersji (409), przekierowanie po zmianie slugu opublikowanego przepisu.
3. **Izolacja:** przepis i kategoria przestrzeni A niewidoczne z przestrzeni B (Admin i Delivery API).
4. Delivery: szkic → 404, zaplanowany przed czasem → 404, po czasie → 200; zawieszona/demo przestrzeń → 404;
   `ETag`/304; limit żądań; odpowiedź zawiera `key`, `group`, `timerLabel` i `ingredientKeys`.
   Domena: klucz składnika w kroku musi istnieć; usunięcie składnika czyści go z kroków.
5. Zdjęcia: odrzucony plik nie-obraz z rozszerzeniem `.jpg`; EXIF usunięty (test na pliku z GPS); warianty istnieją.
6. Panel: testy ekranów (lista z filtrami, edycja z dodaniem składnika i kroku, publikacja i planowanie,
   błąd kompletności przy polach, konflikt wersji, tryb tylko-do-odczytu dla Redaktora).
7. Testy architektury: kontrolery Delivery są jedynymi `[AllowAnonymous]` poza logowaniem/odświeżaniem i health.
8. Na produkcji: przepis dodany w panelu, opublikowany i widoczny przez `GET api/delivery/<slug>/recipes/<slug>`.

## Podział na PR
- **005a** — model, migracja `content`, Admin API przepisów i kategorii, uprawnienia, przekierowania slugów, testy.
- **005b** — media: konto Storage w Bicepie, wgrywanie i przetwarzanie zdjęć, `MediaAsset`, CSP panelu, testy.
- **005c** — panel: warstwa `layers/content` (lista, kategorie, nowy, edycja według makiety), karta na Przeglądzie.
- **005d** — Delivery API, rate limiting, cache, dokumentacja `docs/api/delivery.md`.
Po 005d wydanie `v0.5.0` (jeśli 004 wyjdzie wcześniej jako `v0.4.0`).

## Decyzje (zatwierdzone 06.12.2026)
1. **Edycja opublikowanego przepisu wymaga `Publish`** — Redaktor bez publikacji widzi opublikowany przepis tylko do
   odczytu. „Wersja robocza” opublikowanego przepisu — później.
2. **Zdjęcia pod publicznym adresem kontenera Azure** (`https://stmedia….blob.core.windows.net/media/…`) do czasu CDN;
   adresy zawierają losowe identyfikatory.
3. **Kategorie per typ treści** (unikalne w (`WorkspaceId`, `Type`)).
4. **Pierwsza przestrzeń: blog „Rondelek — domowe przepisy na co dzień”**, slug `rondelek` (zamiast roboczej
   „Moja Kuchnia”). Do 006 przykładowy adres bloga w podglądzie SEO: `rondelek.goodpages.eu`.
