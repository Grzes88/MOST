# Spec 006 — szablon Blog „Rondelek”

Decyzje zaakceptowane 08.12.2026 przez Grzegorza: statyczne strony (SSG) na Azure Static Web Apps Free, układ na telefonie według plansz 390 px (`M390*` na płótnie makiet), reszta według propozycji. 006a (polskie adresy, mapa tras `web/shared`) — w `develop`.

## Cel MVP
Blog `rondelek.goodpages.eu` żyje: czytelnik na telefonie znajduje przepis, przelicza porcje i gotuje w trybie krok po kroku; Google indeksuje przepisy (JSON-LD `Recipe`). Koszt hostingu 0 zł. Treść w całości z MOST (panel), bez wdrożenia przy zmianie treści.

## Architektura
- **Statyczne strony** (`web/blog`, Nuxt 4.7, `ssr: true` + `nuxt generate` = prerender wszystkich stron) na **Azure Static Web Apps Free** (jedna SWA na przestrzeń; limit 10 na subskrypcję).
- Przeglądarka czytelnika **nie łączy się z API** — wszystko jest w zbudowanych plikach (strony + indeks wyszukiwarki JSON). Brak CORS, ciasteczek, zimnych startów.
- Jeden kod szablonu, budowany osobno dla każdej przestrzeni (`WORKSPACE_SLUG`, lista blogów w `infra/blogs.json`: slug, domena, nazwa SWA).
- Dane przy budowaniu z Delivery API z **kluczem budowania** (wyższy limit).
- Warstwa `web/shared` (mapa tras, grupa `blog`) — blog ją `extends`; adresy tylko z mapy (`useMostLink`), reguła `most/no-route-strings` także w blogu.

### Kiedy blog się przebudowuje
1. **Po zmianie treści w MOST** (publikacja, zdjęcie z publikacji, edycja opublikowanego przepisu, zmiana slugu, usunięcie, zmiana kategorii, zmiana ustawień bloga): API wywołuje `workflow_dispatch` workflow `blog.yml` (input: `workspace`) przez GitHub API — token fine-grained (tylko `Actions: write` na `Grzes88/MOST`) w Key Vault. Wywołanie w tle, bez blokowania zapisu; błąd → log ostrzeżenia. `concurrency` na przestrzeń (`cancel-in-progress: false`) skleja serię zapisów w jedną kolejną budowę.
2. **Zaplanowane publikacje:** przy budowaniu blog zapisuje `/build-info.json` z `nextPublishAt` (najbliższy zaplanowany przepis z `/site`). Cron w Actions co 15 min czyta ten plik **z SWA** (nie budzi API) i odpala budowę, gdy `now ≥ nextPublishAt`. Opóźnienie ≤ ~15 min + czas budowania.
3. **Nocna przebudowa** (siatka bezpieczeństwa, raz na dobę, poza 6–9 rano PL).
- **Ważne:** zaplanowane workflow GitHuba działają na gałęzi domyślnej (`develop`). Job budowania bloga **zawsze robi checkout `master`** — na produkcję idzie tylko wydany kod szablonu.
- Wdrożenie treści bez ręcznego zatwierdzania (inaczej publikacja czekałaby na klik); osobne środowisko `blog-production` bez recenzentów, z sekretami: token SWA, klucz budowania.

## Zmiany w API (006b)
- **Ustawienia strony przestrzeni** (`WorkspaceSite`, 1:1 z przestrzenią; uprawnienie `Area.Site` View/Edit, domyślnie właściciel):
  nazwa wyświetlana, podtytuł, kolor akcentu (hex; walidacja kontrastu z białym ≥ 4.5:1), logo (media, opcjonalne), e-mail kontaktowy, linki social (YouTube, Instagram, Facebook, TikTok, Pinterest — opcjonalne, tylko https), **„O blogu”** i **„Polityka prywatności”** (Markdown, limit długości), domena bloga (np. `rondelek.goodpages.eu`, do adresów kanonicznych, sitemap i linku „Zobacz na blogu” w panelu).
  Admin API: `GET/PUT api/workspaces/{id}/site`.
- **Delivery:** `GET /api/delivery/{slug}/site` — powyższe + `nextPublishAt` (najbliższy zaplanowany przepis, albo `null`; bez tytułu). ETag/304 jak reszta.
- **Delivery:** `GET /api/delivery/{slug}/redirects?type=Recipe` — `[{ from, to }]` aktualnych przekierowań starych slugów (do reguł 301 w SWA).
- **Klucz budowania:** nagłówek `X-Most-Build-Key` (sekret w Key Vault i w GitHub `blog-production`); z poprawnym kluczem osobna polityka limitu (np. 1200/min), bez niego — jak dziś 120/min na IP. Klucza nie logujemy (repo i logi Actions są publiczne). Klucz nie daje dostępu do szkiców — tylko limit.
- **Wyzwalacz przebudowy** (opisany wyżej) — interfejs `ISiteRebuildTrigger` w Application, implementacja GitHub w Infrastructure, w testach atrapa; konfiguracja: repo, workflow, ref `master`, token. Brak konfiguracji = no-op (dev, testy).
- Panel: strona **„Ustawienia bloga”** `/{przestrzen}/blog` (nazwa trasy `site.settings`, menu warstwy workspaces), podgląd koloru akcentu, edytor Markdown (zwykłe pole tekstowe + podgląd), przycisk „Zobacz na blogu” (gdy domena ustawiona). W edycji opublikowanego przepisu link „Zobacz na blogu” (z mapy tras grupy `blog`).

## Blog (006c) — strony
Adresy z mapy tras (grupa `blog`): `/`, `/przepisy`, `/przepisy/{slug}`, `/kategorie/{slug}`, `/tagi/{slug}`, `/szukaj`, `/o-blogu`, `/polityka-prywatnosci`, 404. Układ na telefonie = plansze `M390*` (Glowna, Przepis, Menu, Szukaj, Gotowanie); desktop = makiety `Main`/`Recipe` bez elementów spoza MVP.
- **Główna:** najnowszy przepis (duże zdjęcie, tytuł, opis, czasy, porcje, poziom, „Zobacz przepis”), pasek kategorii (przewijany poziomo w sobie), siatka najnowszych (2 kolumny na telefonie, `auto-fill minmax(300px)` na desktopie), „Wszystkie przepisy”, blok „Gotuj krok po kroku”, stopka.
- **Przepis:** okruszki, tytuł, opis, zdjęcie (WebP 400/800/1600 przez `srcset`, `alt` z MOST), 3 kafelki czasu/poziomu, „Tryb gotowania”, Udostępnij (Web Share API, fallback kopiuj link) i Drukuj (CSS druku: tylko składniki i kroki), składniki z przelicznikiem porcji (1–12×; grupy składników), „Kopiuj listę zakupów”, kroki (grupy kroków; znaczek minutnika), wskazówka, tagi (linki), „Może też Ci zasmakować” (related).
- **Tryb gotowania:** plansza `M390Gotowanie` — pełny ekran, porcje, „Potrzebne w tym kroku” (z `ingredientKeys`, przeliczone), kilka minutników naraz liczonych od godziny końca (działają po powrocie do karty), dźwięk + wibracja przy końcu (gdy karta aktywna), Wake Lock (ikona stanu; brak wsparcia = ikona przekreślona z podpowiedzią), zapamiętany krok i porcje w `localStorage` per przepis (bez ciasteczek), Wstecz/Dalej, klawisze ←/→. Stan w stronie przepisu, bez osobnej strony w sitemap.
- **Kategoria / tag:** nagłówek + siatka, stronicowanie statyczne (`/kategorie/zupy/2` gdy > 24 — dopisać do mapy).
- **Szukaj:** indeks JSON z budowania (tytuł, opis, kategoria, tagi, nazwy składników), wyszukiwanie w przeglądarce bez polskich znaków diakrytycznych w porównaniu (`zurek` = `żurek`), wynik od razu przy pisaniu, `?q=` w adresie.
- **Menu ☰:** szuflada jak `M390Menu` (Wszystkie przepisy, kategorie z liczbą przepisów, O blogu, social).
- **O blogu / Polityka:** Markdown z `/site` renderowany przy budowaniu (bez surowego HTML).
- Teksty interfejsu w `i18n/locales/pl.json` (tylko pl na razie), `no-raw-text` jak w panelu.

## SEO
- `<title>`, opis, kanoniczny adres (domena z `/site` + ścieżka z mapy), Open Graph i Twitter Card (obraz 1200 px; sprawdzić, czy Facebook/LinkedIn przyjmują WebP — jeśli nie, osobny wariant JPEG 1200×630 w potoku zdjęć MOST).
- JSON-LD `Recipe` (name, image, description, recipeCategory, keywords, recipeYield, prepTime/cookTime/totalTime w ISO 8601, recipeIngredient, recipeInstructions jako `HowToStep`/`HowToSection`, datePublished, author = nazwa bloga) + `BreadcrumbList` + `WebSite` z `SearchAction` (`/szukaj?q=`).
- `sitemap.xml` (z `lastmod`), `robots.txt`, `staticwebapp.config.json` generowany: 301 ze starych slugów (`/redirects`), 404, nagłówki bezpieczeństwa i cache (HTML krótko, `_nuxt` i zdjęcia długo).
- Search Console — w 007.

## Prywatność i wydajność
- Zero ciasteczek, zero zewnętrznych skryptów i czcionek (self-hosting Inter + Bricolage przez `@nuxt/fonts`, jak panel).
- Cel: Lighthouse mobile ≥ 95 (wydajność, dostępność, SEO); JS tylko tam, gdzie potrzebny (przelicznik, tryb gotowania, szukanie, szuflada).
- CSP bez `unsafe-inline`, jeśli Nuxt SSG na to pozwala — inaczej hashe skryptów; opis w PR.

## Infrastruktura (006d)
- SWA Free w Bicep (`infra/modules`), region `eastus2` (West Europe odrzuca tę subskrypcję, jak przy panelu; zasób jest globalny), jedna na wpis w `infra/blogs.json`; własna domena `rondelek.goodpages.eu` — rekord CNAME w Spaceship ustawia Grzegorz (krok w `docs/deploy.md`), walidacja i certyfikat przez SWA.
- Workflow `blog.yml`: `workflow_dispatch` (workspace), `schedule` (co 15 min — kontrola `build-info.json`; nocna pełna), job: checkout `master` → `nuxt generate` → deploy (akcja SWA, `skip_app_build`). Bez drukowania klucza/tokenów.
- Sekrety: klucz budowania (Key Vault + GitHub), token GitHub dla API (Key Vault), token wdrożenia SWA (GitHub).
- Uruchomienie w dwóch wydaniach (decyzja 15.12.2026): v0.6.1 tworzy SWA z wyłączonymi sekretami i domeną, po krokach ręcznych v0.6.2 je włącza; `production` dopuszcza tylko `master`. Kolejność: `docs/deploy.md`, krok 19.

## Podział na PR-y
| PR | Zakres |
|---|---|
| **006b** | API: `WorkspaceSite` + Admin API + panel „Ustawienia bloga”, Delivery `/site` i `/redirects`, klucz budowania z osobnym limitem, wyzwalacz przebudowy (no-op bez konfiguracji). Dokumentacja `docs/api/delivery.md`. |
| **006c** | `web/blog`: wszystkie strony, tryb gotowania, wyszukiwarka, SEO, generowany `staticwebapp.config.json`; testy Vitest + budowanie na danych z atrapy API (fixture) w CI; zrzuty 390/1440. Nowy wymagany check CI „Blog (Vue)”. |
| **006d** | Bicep SWA, `infra/blogs.json`, `blog.yml`, sekrety, domena, `docs/deploy.md`; pierwsze wdrożenie Rondelka. |

Przed startem bloga: poprawić majonez (zdjęcie ≥ 1600 px, alt, porcje), uzupełnić „O blogu” i politykę prywatności.

## Poza MVP
Komentarze, newsletter, konta czytelników, ulubione (aplikacja), reklamy/partnerzy, „Co masz w lodówce” (wyszukiwanie po składnikach), wersja angielska bloga (`/en/…` + hreflang), PWA (nigdy — aplikacja natywna), statystyki (007).
