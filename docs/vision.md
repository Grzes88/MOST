# MOST — wizja systemu

**MOST** = **M**arketing, **O**bsługa, **S**tatystyki, **T**reści.
Most łączy marki, małe firmy i ich odbiorców.

## Po co jest ten system

MOST to narzędzie, dzięki któremu jedna osoba (operator) prowadzi obecność w internecie
kilku małych firm tak, jakby miała za sobą mały zespół.

- Każdy klient to **przestrzeń** (workspace) we wspólnym systemie: własne treści, kanały
  social media, aplikacje (strona, blog, później sklep lub aplikacja mobilna), użytkownicy i uprawnienia.
- Operator w **Centrum operatora** widzi wszystkich klientów naraz: co wychodzi, co działa,
  co się zepsuło, jak rosną wyniki.
- Z jednej treści lub jednego filmu system przygotowuje posty i krótkie klipy pod każdą platformę.
  **AI proponuje, człowiek akceptuje.**
- Statystyki ze stron i kanałów trafiają w jedno miejsce i same zamieniają się w raporty.
- Małe firmy korzystają **za darmo**. Usługę finansują marki, które płacą za uczciwe,
  oznaczone polecenia **wyłącznie przetestowanych** produktów.
- Każda współpraca daje coś **odbiorcom**: kod dla każdego, prezent do wyczerpania puli
  albo okazjonalny konkurs z jury.

Pierwszym klientem jest blog kulinarny operatora („Moja Kuchnia”).

## Dla kogo

| Kto | Czego potrzebuje |
|---|---|
| **Operator** (właściciel systemu) | Prowadzić wielu klientów z jednego miejsca, bez kopiowania pracy |
| **Właściciel firmy** (klient) | Regularna obecność w sieci, akceptacja postów, miesięczny raport z liczbami |
| **Pracownik klienta** | Dodawanie treści bez dostępu do ustawień i publikacji |
| **Marka / partner** | Dotarcie do konkretnej publiczności i twarde dowody zainteresowania |
| **Odbiorca** (czytelnik, obserwujący) | Wartościowe treści i realne korzyści z współprac |

## Warstwy

1. **Centrum operatora** — widok na wszystkie przestrzenie, uprawnienia, integracje, system. Tylko operator.
2. **Panel klienta** — ta sama aplikacja panelu, złożona z modułów włączonych w przestrzeni i ograniczona rolą.
3. **Aplikacje klientów** — fronty według typu (Wizytówka, Blog, później Sklep i mobilna). Klient rozpoznawany po domenie.
4. **Rdzeń i moduły** — przestrzenie, uprawnienia, treści, dystrybucja, statystyki, shorty, integracje, zadania w tle. Admin API i Delivery API.
5. **Infrastruktura** — jedna baza na środowisko (dev lokalnie w Dockerze, prod w chmurze), magazyn plików, sejf sekretów, pipeline.

## Zasady (nienegocjowalne)

1. Klient = przestrzeń (`WorkspaceId`), a nie nowa baza ani nowa aplikacja.
2. Każde zapytanie do bazy jest filtrowane po przestrzeni. Pominąć filtr może wyłącznie moduł Centrum operatora.
3. Uprawnienia: rola w przestrzeni × obszar × akcja. Operator ma wszystko. Sprawdzane na kontrolerach.
4. Moduł wyłączony w przestrzeni jest niewidoczny, niezależnie od roli.
5. Panel to jedna aplikacja złożona z modułów i konfiguracji, nie kopia na klienta.
6. Fronty to szablony według typu. Dopasowanie: konfiguracja → bloki → front na zamówienie (wyjątek).
7. Integracje: jeden rdzeń, dostawcy z deklaracją pól i możliwości; formularz generowany z deklaracji.
8. Infrastrukturę zmienia się w kodzie i pipeline. Panel tylko pokazuje jej stan.
9. Zadania w tle tylko przez Hangfire, z jedną konwencją i trzema kolejkami (`default`, `publishing`, `video`).
10. AI proponuje, człowiek akceptuje: posty, klipy i raporty.
11. Klienci nie płacą; zarabiamy na oznaczonych współpracach, przychód dzielimy według umowy.
12. Polecamy tylko przetestowane produkty, z uczciwymi plusami i minusami.
13. Każda kampania daje coś odbiorcom. Bez losowań (loterię organizuje wyłącznie marka z zezwoleniem).
14. Raporty i oferty do marek tylko za zgodą na dany kanał; marki dostają wyłącznie dane zbiorcze.
15. Każdy tekst dla człowieka jest tłumaczony (start: polski i angielski); nowy język to tylko nowe pliki tłumaczeń.

## Zakres

### Teraz
- Lokalizacja: polski i angielski w API i panelu
- Rdzeń: przestrzenie, konta, role i uprawnienia, kontekst wykonania
- Centrum operatora (podstawy) i panel klienta
- Moduł Treści z typem Przepis; szablon Blog dla „Moja Kuchnia”
- Dystrybucja: Facebook i Instagram
- Statystyki: Umami i Google Search Console
- Śledzone linki i kody rabatowe od pierwszego dnia

### Później
- Szablon Wizytówka i moduł Oferty
- YouTube, Pinterest, TikTok
- Fabryka shortów
- Raporty dla klientów
- Sieć i partnerzy: katalog produktów, kampanie, nagrody, marki, rozliczenia
- Tłumaczenia treści klientów (z szkicem tłumaczenia przez AI)
- Sklep (prosta sprzedaż) i aplikacja mobilna — dopiero gdy pojawi się klient, który ich potrzebuje

### Nie robimy
- Bazy danych na klienta
- Konfiguracji infrastruktury z panelu
- Własnego pełnego sklepu od zera
- Rejestracji, płatności za dostęp i planów cenowych
- RabbitMQ / Service Bus na start
- Losowań bez zezwolenia
- Banerów typu AdSense i wysyłki ofert bez zgody

## Etapy

| # | Etap | Zawartość |
|---|---|---|
| 1 | Fundament | Repo, AGENTS.md, CI, Docker, szkielet solucji, lokalizacja, przestrzenie, logowanie, role |
| 2 | Treści i blog | Moduł Przepisy, Delivery API, szablon Blog jako przestrzeń nr 1 |
| 3 | Centrum operatora | Pulpit, klienci, użytkownicy, uprawnienia, dziennik zdarzeń |
| 4 | Dystrybucja | Rdzeń integracji, Meta, kolejka i kalendarz, AI do tekstów |
| 5 | Statystyki i raporty | Synchronizacje, agregaty dzienne, raport tygodniowy |
| 6 | Rozszerzenia | Wizytówka, kolejne kanały, fabryka shortów |
| 7 | Sieć i partnerzy | Produkty, kampanie z nagrodami, media kit, marki, rozliczenia |

## Definicja „gotowe” dla etapów 1–2

Blog „Moja Kuchnia” działa na systemie MOST: ma co najmniej 10 przepisów dodanych z panelu,
publikacja na Facebooku i Instagramie odbywa się z panelu, a statystyki ruchu są widoczne w panelu.

## Makiety

Makiety wszystkich ekranów (blog, panel, Centrum operatora, Sieć i partnerzy) są w artefakcie
„Blog kulinarny – makiety frontu i panelu admina”. Makieta jest punktem odniesienia,
specyfikacja jest wiążąca.
