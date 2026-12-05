# 001 — Lokalizacja (i18n)

**Cel:** każdy tekst, który widzi człowiek — komunikat z API, interfejs panelu, później strony klientów,
e-maile i raporty — jest wyświetlany w języku użytkownika. Dodanie nowego języka to wyłącznie dodanie plików tłumaczeń,
bez zmian w kodzie.
Wymaga: spec 000. Realizowana **przed** spec 002 (rdzeń), żeby wszystkie kolejne komunikaty od początku powstawały jako klucze.

## Decyzje

| Temat | Decyzja |
|---|---|
| Języki na start | `pl` (domyślny), `en` |
| Język źródłowy | polski — w nim piszemy pierwszą wersję każdego tekstu |
| Łańcuch zastępczy | dokładna kultura (`de-DE`) → język bazowy (`de`) → **angielski** dla nieobsługiwanych języków; **polski**, gdy klient nie podał żadnego języka |
| Backend | kody błędów (klucze) w kodzie, teksty w `.resx`, tłumaczenie **w jednym miejscu**: `ExceptionMiddleware` |
| Panel | `vue-i18n` (Composition API, `legacy: false`), pliki `locales/<język>.json` |
| Odmiana przez liczby | panel: wbudowany mechanizm `vue-i18n` z regułami dla polskiego; backend: niepotrzebna na tym etapie (wrócimy przy raportach i e-mailach, decyzja w `docs/adr/`) |
| Daty, liczby, waluty | formatowanie według języka (`Intl` w panelu, `CultureInfo` w backendzie) |
| Tłumaczenia treści klientów (przepisy, posty) | **poza zakresem** — osobny etap „Później” |

## Backend

### Kody komunikatów

- Każdy moduł ma w `Most.Core/Errors/` statyczną klasę `<Moduł>Errors` ze stałymi kodów, np.:
  ```csharp
  namespace Most.Core.Errors;

  public static class CommonErrors
  {
      public const string NotFound = "common.not_found";
      public const string Forbidden = "common.forbidden";
      public const string Unauthorized = "common.unauthorized";
      public const string Conflict = "common.conflict";
      public const string Duplicate = "common.duplicate";
      public const string ValidationFailed = "common.validation_failed";
      public const string Unexpected = "common.unexpected";
      public const string PageInvalid = "common.page_invalid";
      public const string PageSizeInvalid = "common.page_size_invalid";
  }
  ```
- Format kodu: `<moduł>.<opis_w_snake_case>`. Kod jest **stały** — zmiana tekstu nie zmienia kodu.
- Nazwy zasobów dla `NotFoundException<T>`: kody `resource.<nazwa_encji>` (np. `resource.recipe` → „Przepis” / „Recipe”).

### Wyjątki

- `CustomException` przechowuje `Code` (kod komunikatu) i `Arguments` (`IReadOnlyDictionary<string, object?>`) zamiast gotowego tekstu.
  `Message` wyjątku (do logów) to kod z argumentami — logi są zawsze po angielsku/kodach, niezależne od języka użytkownika.
- `DomainException(string code, object? arguments = null)` — argumenty jako obiekt anonimowy, np. `new { Max = 80 }`.
- `NotFoundException<T>(object key)` → kod `common.not_found`, argument `Resource` = przetłumaczona nazwa z `resource.<t>`.

### Walidacja

- W walidatorach **zawsze** `.WithErrorCode(<Moduł>Errors.X)`, **nigdy** `.WithMessage("tekst")`.
- Placeholdery FluentValidation (np. `{MinLength}`, `{MaxLength}`, `{ComparisonValue}`) są dostępne w tekście tłumaczenia.

### Tłumaczenie

- `Most.Infrastructure/Localization/`:
  - `Resources/Messages.resx` (polski, neutralny) i `Resources/Messages.en.resx`,
  - `MessageLocalizer` (`IMessageLocalizer` w `Most.Application/Abstractions/`): `string Localize(string code, IReadOnlyDictionary<string, object?>? arguments)`;
    brak klucza w danym języku → łańcuch zastępczy; brak klucza w ogóle → zwraca kod i loguje ostrzeżenie.
  - konfiguracja `RequestLocalizationOptions`: obsługiwane kultury z `appsettings` (`Localization:SupportedCultures`), domyślna `pl`,
    własny dostawca realizujący łańcuch zastępczy z tabeli „Decyzje”.
- Kolejność ustalania języka (na tym etapie):
  1. nagłówek `Accept-Language` (panel wysyła wybrany przez użytkownika język),
  2. brak nagłówka → `pl`.
  Preferencje z profilu użytkownika i domyślny język przestrzeni dojdą w spec 002 jako kolejni dostawcy przed `Accept-Language`.
- `ExceptionMiddleware` tłumaczy `code` → `reason` przez `IMessageLocalizer`; dla walidacji tłumaczy każdy `ErrorCode` z jego placeholderami.
- Odpowiedź zawiera nagłówek `Content-Language` z użytym językiem.
- Format błędu bez zmian, `code` to kod komunikatu:
  `{ "code": "common.validation_failed", "reason": "Dane są niepoprawne.", "errors": { "title": ["Tytuł musi mieć od 3 do 80 znaków."] }, "traceId": "...", "statusCode": 400 }`.

### Refaktoryzacja istniejącego kodu (z spec 000)

- Wyjątki z commitów 2–5: zamiast domyślnych tekstów po polsku — kody z `CommonErrors`.
- Walidator stronicowania i pozostałe: `WithErrorCode`.
- Testy jednostkowe i integracyjne aktualizują oczekiwania na kody; integracyjny sprawdza też tłumaczenie `pl` i `en`.

## Panel (`web/admin`)

- `vue-i18n` w trybie Composition API (`legacy: false`), `useI18n()` w komponentach.
- `src/locales/pl.json`, `src/locales/en.json`; klucze zagnieżdżone według obszaru (`common.save`, `nav.recipes`, `health.status`).
- `fallbackLocale: 'en'`; reguła liczby mnogiej dla `pl` (1 / 2–4 / 5+ z wyjątkami 12–14) w `pluralRules`.
- Wybór języka w górnym pasku; zapamiętany w `localStorage`; przy pierwszej wizycie język przeglądarki, jeśli obsługiwany, inaczej `en`.
- Klient API dodaje `Accept-Language` z bieżącym językiem do każdego żądania i wyświetla `reason` z odpowiedzi błędu.
- Daty i liczby przez `$d` / `$n` (`datetimeFormats`, `numberFormats`).
- ESLint z `@intlify/eslint-plugin-vue-i18n`: zakaz tekstów wpisanych w szablonach (`no-raw-text`), brakujące klucze (`no-missing-keys`), nieużywane klucze (`no-unused-keys`).
- CSS: wyłącznie właściwości logiczne (`margin-inline-start`, `padding-inline`, `inset-inline-end`, `text-align: start`) zamiast `left`/`right`.

## Testy i bariery

- **Kompletność tłumaczeń (backend):** test jednostkowy zbiera wszystkie stałe z klas `*Errors` w `Most.Core.Errors` i sprawdza,
  że każda ma wpis w **każdym** `Messages*.resx`, oraz że w plikach nie ma kluczy nieużywanych.
- **Walidatory:** test przechodzi po wszystkich walidatorach z `Most.Application` i sprawdza, że każda reguła ma ustawiony `ErrorCode`
  z klas `*Errors` (brak domyślnych komunikatów FluentValidation).
- **Architektura:** w `Most.Core`, `Most.Application` żadne wywołanie `WithMessage(...)`; wyjątki nie przyjmują gotowego tekstu (konstruktory z kodem).
- **Panel:** `npm run lint` z regułami `vue-i18n` + skrypt w CI porównujący zestaw kluczy `pl.json` i `en.json` (identyczny).
- **Integracyjne:** to samo żądanie z `Accept-Language: pl`, `en` i `de` zwraca odpowiednio polski, angielski i angielski komunikat;
  bez nagłówka — polski.

## Paczki do akceptacji

- Backend: `Microsoft.Extensions.Localization`.
- Panel: `vue-i18n`, `@intlify/eslint-plugin-vue-i18n`.

## Zmiany w dokumentach

- `CLAUDE.md`: zasada językowa, wzorce walidatora i encji z kodami, nowy wzorzec „Lokalizacja”, zasady panelu.
- Obecna spec rdzenia zmienia numer na `002-rdzen-przestrzenie-uprawnienia.md` i dopisuje: `User.PreferredLanguage`,
  `Workspace.DefaultLanguage` jako dostawców języka.

## Kryteria akceptacji

- [ ] W `Most.Core` i `Most.Application` nie ma tekstów dla użytkownika — tylko kody.
- [ ] `GET` nieistniejącego zasobu z `Accept-Language: en` zwraca angielski komunikat, z `pl` polski, z `de` angielski, bez nagłówka polski.
- [ ] Błąd walidacji zwraca przetłumaczone komunikaty pól z wartościami placeholderów (np. limit długości).
- [ ] Odpowiedź ma nagłówek `Content-Language`.
- [ ] Panel przełącza język bez przeładowania strony; wybór zostaje po odświeżeniu.
- [ ] Usunięcie wpisu z `Messages.en.resx` albo `en.json` powoduje czerwony test / lint.
- [ ] Dodanie trzeciego języka (próba lokalna z `de`) nie wymaga zmian w kodzie poza konfiguracją listy kultur.
- [ ] `dotnet build` bez ostrzeżeń, `dotnet test` i `npm run lint` zielone.

## Poza zakresem

Tłumaczenia treści klientów (przepisy, posty, opisy) i tłumaczenie ich przez AI jako szkic; języki pisane od prawej do lewej;
strony klientów w Nuxt (`@nuxtjs/i18n`, adresy `/pl/...` i `/en/...`, `hreflang`) — w specyfikacji szablonu Blog;
e-maile i raporty (odmiana przez liczby w backendzie).
