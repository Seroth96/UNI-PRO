# Specyfikacja wymagań – UNI-PRO MVP

## 1. Wymagania funkcjonalne (RF)

### RF-1. Słowniki domenowe (konfigurowalne, z danymi startowymi / seed)
Aplikacja musi opierać strukturę tabeli produkcji i wycinania na słownikach w bazie danych (nie hardcodować kolumn na sztywno w kodzie):

1. **Słownik typów wentylatorów / zleceń (`FanType`):**
   - `WP` – wentylator promieniowy
   - `WPM` – wentylator promieniowy modułowy do zabudowy
   - `WT` – wentylator transportowy (domyślnie bez listy detali CNC, tak jak `USLUGA`; lista części zostanie uzupełniona później)
   - `USLUGA` – usługa (np. wyważanie, remont, wirnik wg wzoru – domyślnie bez pełnej listy detali CNC, z możliwością ręcznego włączenia potrzebnych pozycji)
   - Możliwość dodawania/edycji kolejnych typów w przyszłości.

2. **Słownik części do wycinania CNC (`CuttingPart`):**
   - **Zasada kluczowa:** Każda część to **osobny rekord** w bazie (nawet jeśli na papierowej tabeli dzielą jedną kolumnę przedzieloną poziomą linią).
   - Pola: `Id`, `Code` (skrót), `Name` (pełna nazwa z legendy), `IsCnc` (bool), `DisplayOrder` (kolejność wyświetlania), `ColumnGroup` (opcjonalny klucz grupy części, które na papierowej tabeli dzielą kolumnę). Aplikacja nie łączy ich w jedną kolumnę: każda część ma własną kolumnę, a pole zostaje w słowniku jako informacja.
   - **Pełny seed słownika części (zgodny z legendą UNI-PRO):**
     1. `Ł` – Łopatki (CNC)
     2. `TW` – Tarcza wlotowa (CNC)
     3. `S` – Spirala (CNC)
     4. `TW2` – Tarcza wlotowa druga WPM (CNC)
     5. `TN` – Tarcza nośna (CNC)
     6. `BN` – Bok nośny (CNC)
     7. `PNK` – Płyta nośna korpusu WPM (CNC)
     8. `BW` – Bok wlotu (CNC)
     9. `PBK` – Płyta boczna korpusu WPM (CNC) *(w legendzie zapisywane też jako PKB)*
     10. `Ti` – Tarcza izolacyjna (CNC)
     11. `Pan` – Panel izolacyjny WPM (CNC)
     12. `Pai` – Pasek do izolacji (CNC)
     13. `Kszt` – Kształtka
     14. `Rw` – Ramka wylotowa (CNC)
     15. `Pt` – Podest tarcza
     16. `Pn` – Podest płyta pod silnik lub całość z bokami do gięcia
     17. `PNS` – Płyta nośna silnika WPM (CNC)
     18. `Pb` – Podest boki 1 i 2 *(w aplikacji dwa osobne boki: `Pb1` – Podest bok 1 i `Pb2` – Podest bok 2, każdy z własną kolumną i statusem)*
     19. `PBS` – Płyta boczna silnika 1 i 2 WPM (CNC) *(w aplikacji `PBS1` i `PBS2`, tak jak `Pb`)*
     20. `KW` – Kołnierz wlotu (CNC)
     21. `PW` – Płyta wlotu WPM (CNC)
     22. `KU` – Kołnierz ustalający (CNC)
     23. `Tul` – Tuleja wlotu
     24. `Re` – Pokrywa rewizji
     25. `U` – Uszczelniacz
     26. `WS` – Wspornik

3. **Słownik przypisania części do typu wentylatora (`FanTypePart`):**
   - Relacja wiele-do-wielu (`FanTypeId`, `CuttingPartId`, `IsDefault`).
   - **Domyślne przypisania (seed):**
     - **Wspólne (dla `WP` i `WPM`):** `Ł`, `TW`, `TN`, `Pai`, `Kszt`, `Rw`, `Pt`, `KU`, `Tul`, `Re`, `U`, `WS`.
     - **Tylko dla `WP`:** `S`, `BN`, `BW`, `Ti`, `Pn`, `Pb1`, `Pb2`, `KW`.
     - **Tylko dla `WPM`:** `TW2`, `PNK`, `PBK`, `Pan`, `PNS`, `PBS1`, `PBS2`, `PW`.
     - **Dla `USLUGA` i `WT`:** brak domyślnych części (wszystkie startowo `NotApplicable`, z możliwością ręcznego odblokowania pojedynczych detali).

4. **Słownik etapów głównych produkcji (`ProductionStage`):**
   - `W` – Wycinanie / kompletacja detali CNC
   - `Pst` – Piasta, taper
   - `Sp` – Spawanie zakończone
   - `Mal/Śr` – Malowanie / śrutowanie zakończone
   - `Wy` – Proces wyważania wirnika
   - `Sil` – Silnik gotowy
   - `M` – Montaż końcowy z silnikiem i sprawdzenie
   - `GOT` – Gotowe (zakończone / gotowe do wysyłki)

5. **Słownik materiałów (`Material`):** pola `Id`, `Code`, `Name`, `DisplayOrder`, `IsDefault`.
   - `CZ` – Stal czarna (domyślny)
   - `304` – Stal nierdzewna 304
   - `316` – Stal kwasoodporna 316 (tzw. kwasówka)
   - Materiał wybiera się na zamówieniu. Możliwość dodawania kolejnych materiałów w przyszłości.

### RF-2. Wspólny model statusu dla etapów i części CNC
- Każdy etap główny oraz każda część CNC w ramach zamówienia ma **4-stanowy enum (`TaskStatus`)**:
  - `Todo` – Do zrobienia (wizualnie: pusty okrąg, kolor szary)
  - `InProgress` – W trakcie (wizualnie: częściowo wypełniony okrąg, kolor bursztynowy). Dla części CNC ten sam status nazywa się „Przygotowane do wycięcia”.
  - `Done` – Gotowe (wizualnie: zielony okrąg ze znacznikiem wyboru)
  - `NotApplicable` – Nie dotyczy (wizualnie: spokojna jasnoszara kreska)
  - Każdy status ma inny kształt i kolor, więc jest czytelny także na wydruku czarno-białym.
- Przy tworzeniu nowego zamówienia aplikacja automatycznie generuje rekordy etapów głównych (domyślnie `Todo`) oraz rekordy części CNC na podstawie słownika `FanTypePart` (przypisane do typu -> `Todo`, nieprzypisane -> `NotApplicable`).
- **Zamówienia wielosztukowe (`Quantity > 1`):** postęp można śledzić **per sztuka** (np. wycięte 5 z 12). Dla każdego etapu głównego i każdej części CNC zamówienia z `Quantity > 1` istnieje status wiersza głównego oraz status każdej sztuki `1..Quantity`.
  - Dla `Quantity == 1` nie ma podziału na sztuki, zachowanie jak dotychczas.
  - Status wiersza głównego jest przeliczany ze statusów sztuk: `Done`, gdy wszystkie sztuki są `Done`; `NotApplicable`, gdy wszystkie są `NotApplicable`; `Todo`, gdy wszystkie są `Todo`; w pozostałych przypadkach `InProgress`.
  - Ustawienie statusu wiersza głównego ustawia ten status dla wszystkich sztuk naraz; ustawienie statusu pojedynczej sztuki aktualizuje ją i przelicza wiersz główny.

### RF-3. Moduł: Lista zamówień
- Tworzenie, edycja, archiwizacja i usuwanie zamówień.
- Pola zamówienia:
  - `LP` (zapisany numer zamówienia w tabeli miesiąca produkcji; nowe zamówienie dostaje numer o jeden większy od największego w bieżącym miesiącu, niezależnie od terminu; numery są przeliczane **wyłącznie przy przeniesieniu na kolejny miesiąc**, kiedy zamówienia z wcześniejszych miesięcy widoczne w nowej tabeli dostają `1..k` według terminów; usunięcie i edycja terminu nie zmieniają numerów; w formularzu nie jest polem do wpisania; równoczesne dodanie, przeniesienie do miesiąca ani przywrócenie nie dają tego samego numeru)
  - `ModelOrService` (np. `WP-DEMO-100`, `ExDEMO-ATEX-WPM-DEMO-200`, `Wyważanie wirnika`)
  - `FanTypeId` (wybór ze słownika: `WP`, `WPM`, `WT`, `USLUGA`)
  - `MaterialId` (wybór ze słownika materiałów: stal czarna, 304, 316; domyślnie stal czarna)
  - `Company` (skrót/nazwa firmy, np. `KLIENT-A`, `KLIENT-C`, `KLIENT-B`)
  - `Quantity` (`#` – liczba sztuk, int >= 1)
  - `Deadline` (termin realizacji – data; w formularzu wystarczy podać dzień i miesiąc, a rok wynika z miesiąca produkcji wybranego nad tabelą)
  - `IsUrgent` (wyróżnienie kolorystyczne pilnych/przeterminowanych zleceń, jak zakreślacz na papierze)
  - `MotorNote` (krótka notatka przy silniku, np. `D`, `P`, `E`, `GAL`)
  - `Notes` (opcjonalne uwagi ogólne)
  - `ProductionMonth` (rok + miesiąc, np. `2026-11`, do grupowania miesięcznego)
- Filtrowanie po miesiącu, firmie, typie wentylatora, wyszukiwarka tekstowa oraz filtr „Ukryj gotowe (`GOT = Done`)”.
- Sortowanie listy: według `LP` (po przeniesieniu na nowy miesiąc zamówienia przeniesione są uporządkowane według terminów, nowe dochodzą na końcu).
- **Tabela przyszłego miesiąca nie jest dostępna, dopóki ten miesiąc się nie rozpocznie** (granica: północ `Europe/Warsaw`): wybór miesiąca w interfejsie jest ograniczony do bieżącego, a API odrzuca późniejszy miesiąc kodem 400. Przeniesienie numeracji (LP) następuje przy pierwszym dostępie do nowego miesiąca.
- **Tabele są per miesiąc produkcji i przenoszą nieskończone zamówienia.** Tabela miesiąca M pokazuje zamówienia z miesiąca M oraz zamówienia z wcześniejszych miesięcy, które nie zostały jeszcze **zapłacone** (stan „Zapłacone” i „Wysłane” kończy przenoszenie). Zamówienie zapłacone lub wysłane w miesiącu M zostaje w tabeli miesiąca M, a w następnym miesiącu przestaje się pojawiać. Samo `GOT = Done` i stan „Do wysyłki” nie kończą przenoszenia.
  - Aplikacja pamięta momenty kroków wysyłki (UTC): „Do wysyłki”, „Zapłacone”, „Wysłane”. Granicą miesiąca jest północ w strefie czasowej `Europe/Warsaw`. Zamówienia z `GOT = Done` sprzed wprowadzenia wysyłki traktowane są jako wysłane w dniu ukończenia `GOT`.
  - **Numery LP są pamiętane osobno dla każdego miesiąca:** przy przeniesieniu zamówienia na następny miesiąc (przeliczenie LP wg terminów) jego dotychczasowy numer zostaje zapisany w historii, więc tabela wcześniejszego miesiąca nadal pokazuje numery, jakie zamówienia miały w tamtym miesiącu.
  - Aplikacja pamięta też datę kliknięcia „gotowe” etapu: `CompletedAt` jest ustawiane przy przejściu etapu w `Done`, czyszczone przy wyjściu ze `Done`, a ponowne oznaczenie ustawia nową datę.
- **Wysyłka zamówienia.** Zamówienie z `GOT = Done` jest podświetlone, a przyciski `Edytuj` i `Usuń` zastępuje kolejny krok: „Do wysyłki”, potem „Zapłacone”, potem „Wysłane” (zawsze w tej kolejności, z możliwością cofnięcia o jeden krok). Stan wysyłki jest widoczny na całym rekordzie, a zamówienie w trakcie wysyłki (stan wiersza głównego) jest zablokowane przed zmianami statusów i edycją do czasu cofnięcia.
- **Wysyłka sztuk (`Quantity > 1`).** Każda sztuka z `GOT = Done` może osobno przejść kroki „Do wysyłki” → „Zapłacone” → „Wysłane” (po kolei, z cofaniem o jeden krok). Wiersz główny osiąga dany krok dopiero, gdy osiągną go wszystkie sztuki, z datą najpóźniejszej z nich, więc zamówienie przenosi się na kolejne miesiące, dopóki nie zapłacono za wszystkie sztuki. Sztuka w trakcie wysyłki jest zablokowana przed zmianą swoich etapów i części, a pozostałe sztuki są edytowalne. Gdy choć jedna sztuka jest w wysyłce, zmiany statusów w wierszu głównym, zmiana typu wentylatora, zmniejszenie liczby sztuk poniżej takiej sztuki i usunięcie zamówienia są odrzucane (409); `Edytuj` pozostaje dostępne. Wysyłka całego zamówienia działa tylko przy jednakowym stanie wszystkich sztuk (inaczej 409). Stare zamówienia bez stanu sztuk dziedziczą stan zamówienia.
- **Przywracanie usuniętych zamówień.** Usuwanie jest miękkie (dane zostają w bazie), więc przypadkowo usunięte zamówienie można przywrócić: widok „Usunięte” z przyciskiem „Przywróć” oraz „Cofnij usunięcie” zaraz po usunięciu. Przywrócone zamówienie zachowuje statusy, sztuki i stan wysyłki oraz `LP`, o ile numer jest wolny; w przeciwnym razie dostaje kolejny numer (`max + 1`).
- **Usuwanie zamówień.** Przycisk `Usuń` (z potwierdzeniem) nie jest dostępny, gdy cokolwiek w zamówieniu jest już gotowe (zielony status w etapach, częściach CNC lub sztukach), gdy zamówienie jest w trakcie wysyłki albo zostało przeniesione z poprzedniego miesiąca; backend odrzuca takie usunięcie (409).
  - Przeniesione zamówienia są oznaczone w tabeli znaczkiem `↪ <miesiąc>` (w podpowiedzi miesiąc produkcji); na wydruku znaczka nie ma.

### RF-4. Moduł: Zbiorcza tabela produkcji (etapy główne)
- Widok tabelaryczny odpowiadający papierowej „Zbiorczej tabeli produkcji”:
  - Kolumny: `LP`, `Typ / Model / Usługa`, `Firma`, `#`, `Termin` (dzień i miesiąc, `dd.MM`, pełna data w podpowiedzi), `W`, `Pst`, `Sp`, `Mal/Śr`, `Wy`, `Sil` (ze statusem + krótką notatką `MotorNote`), `M`, `GOT`.
- **Szybka edycja jednym kliknięciem:** Kliknięcie w komórkę etapu przełącza status cyklicznie (`Todo` -> `InProgress` -> `Done` -> `NotApplicable` -> `Todo`) i natychmiast zapisuje zmianę przez API (optimistic UI lub lekki PATCH).
- **Tooltip:** Najechanie na skrót w nagłówku kolumny wyświetla pełną nazwę etapu ze słownika.
- Wyróżnienie wizualne wierszy z `IsUrgent = true` lub przekroczonym terminem (gdy `GOT != Done`).
- **Wiersz główny przy stanach mieszanych wysyłki sztuk** pokazuje znaczki podsumowania `Wysłane k/M`, `Zapłacone k/M`, `Do wysyłki k/M` (tylko niezerowe, także na wydruku, czarno-białe), a przycisk wysyłki całego zamówienia jest ukryty. Podwiersz sztuki ma własny przycisk kolejnego kroku, `Cofnij` i znaczek stanu; sztuka „Wysłane” ma wyciszony tekst.
- **Czerwony `Termin` po terminie** (`/produkcja` i `/cnc`) znika dopiero po oznaczeniu zamówienia jako „Zapłacone” (albo „Wysłane”). Samo `GOT = Done`, „Do wysyłki” ani gotowe części CNC go nie gaszą; zielony wiersz może więc mieć czerwony termin.
- **Wydruk `/produkcja` i `/cnc` nie ma teł wierszy** (ani zielonych, ani czerwonych/różowych): komórki wierszy są białe, żeby wydruk czarno-biały był czysty. Podświetlenia działają tylko na ekranie. Wyjątkiem jest nagłówek tabeli (w `/cnc` razem z wierszem stref): ma jasnoszare tło z czarnym, pogrubionym tekstem, drukowane także przy wyłączonych grafikach tła.
- Materiał jest pokazany jako mały znaczek przy modelu (`304`, `316`), z pełną nazwą w tooltipie. Dla stali czarnej (domyślnej) znaczka nie ma.
- **Stała legenda na dole ekranu** (jak w `/cnc`, bez przycisku i bez okna): cztery ikony statusów oraz etapy ze słownika `productionStages` (skrót i pełna nazwa), generowana ze słownika. Legenda jest ukryta w druku.
- Kolumny `#` i `Termin` są przyklejone (`sticky`) po lewej stronie, razem z `LP`, `Typ / Model / Usługa` i `Firma`; to samo w tabeli `/cnc`.
- **Druk:** zawsze co najmniej 30 wierszy, brakujące są puste (do ręcznego uzupełnienia); A4 **pionowo** (`/cnc` zostaje poziomo, więc oba wydruki łatwo odróżnić), co najmniej 31 wierszy na stronie, tytuł „Zbiorcza tabela produkcji – <miesiąc>”. **Wydruk zawsze zawiera pełną tabelę wybranego miesiąca, niezależnie od aktywnych filtrów** (typ, wyszukiwarka, „Ukryj gotowe”); filtry działają tylko na ekranie i po zamknięciu okna drukowania zostają. Nagłówki kolumn i nazwy modeli są duże i pogrubione, kolumna `Sil` jest dwa razy szersza od pozostałych etapów (także na ekranie), żeby `MotorNote` był czytelny.
- **Zamówienia wielosztukowe (`Quantity > 1`):** wiersz główny ma przycisk rozwijania podwierszy (po jednym na każdą sztukę `1..Quantity`) ze statusami etapów per sztuka. Dla `Quantity == 1` przycisku nie ma. Kliknięcie komórki w wierszu głównym ustawia status dla wszystkich sztuk naraz, kliknięcie komórki podwiersza zmienia tylko tę sztukę i przelicza wiersz główny (reguły w RF-2). Domyślnie wydruk pokazuje wyłącznie wiersze główne; podwiersze są drukowane tylko wtedy, gdy użytkownik włączy taką opcję.

### RF-5. Moduł: Tabela detali CNC (wycinanie)
- Widok tabelaryczny generowany dynamicznie na podstawie słowników `CuttingPart` i `FanTypePart`.
- Kolumny: `LP`, `Model / Usługa`, `Firma`, `#`, `Termin` (dzień i miesiąc, `dd.MM`, pełna data w podpowiedzi) + kolumny części CNC. Nie ma osobnej kolumny z typem wentylatora, bo wynika z nazwy modelu. Interfejs nie pokazuje oznaczenia „CNC” przy częściach (ani w słowniku, ani w legendzie, ani w podpowiedziach).
- **Każda część ma własną kolumnę** (bez łączenia par w kolumny z nagłówkiem typu `S / TW2`). Wszystkie kolumny części są takie same dla każdego zamówienia, a części niedotyczące danego typu pokazują status „Nie dotyczy”.
- **Strefy kolumn części.** Kolumny są pogrupowane w 3 strefy wyliczane z przypisań domyślnych `FanTypePart` do typów `WP` i `WPM` (to jedyne dwa kody zapisane w kodzie; kodów części się nie zapisuje): **Wspólne** (przypisane do `WP` i `WPM`), **WP / inne** (wszystkie pozostałe: tylko `WP`, tylko inne typy, bez przypisań, kolumny usuniętych części) i **WPM** (przypisane do `WPM`, a nie do `WP`), zawsze na końcu. W obrębie strefy obowiązuje `DisplayOrder`. Nad kodami jest wiersz z nazwami stref, a strefy oddzielają pionowe separatory (także w podwierszach sztuk, pustych wierszach i druku). Strefa bez kolumn nie jest wyświetlana. Gdy typ `WP` lub `WPM` nie ma żadnych przypisań (np. usunięty albo zmieniony kod), wszystkie kolumny trafiają do jednej strefy „WP / inne”.
- Filtrowanie po typie (`Wszystkie` / `WP` / `WPM` / `WT` / `USLUGA`):
  - Gdy typ ma przypisane części w słowniku `FanTypePart`, pokazujemy tylko kolumny przypisane do tego typu. Dotyczy to także `WT`: jego części pochodzą ze słowników tak samo jak dla pozostałych typów.
  - Dla `Wszystkie` oraz typu bez przypisań w słowniku pokazujemy wszystkie części. Filtr dotyczy tylko ekranu: **wydruk zawsze ma wszystkie kolumny części** (28).
- Kliknięcie w komórkę przełącza 4-stanowy status identycznie jak w tabeli głównej.
- **Zielone podświetlenie wiersza (tylko ekran):** w `/cnc` wiersz główny jest zielony, gdy nie ma w nim nic więcej do wycięcia: każda część o statusie innym niż `NotApplicable` jest `Done` (dla `Quantity > 1`: każda sztuka `1..Quantity`). Wiersz, którego wszystkie części to `NotApplicable`, też jest zielony. Liczy się faktyczny stan części w zamówieniu, a nie domyślne przypisania typu; `GOT` nie ma tu znaczenia. Zielony wiersz nie ma różowego tła pilnego ani po terminie; czerwony `Termin` działa niezależnie (RF-4).
- **Zamówienia wielosztukowe (`Quantity > 1`):** wiersz główny ma przycisk rozwijania podwierszy (po jednym na każdą sztukę `1..Quantity`) ze statusami części CNC per sztuka (np. wycięte 5 z 12). Dla `Quantity == 1` przycisku nie ma. Kliknięcie w wierszu głównym ustawia status dla wszystkich sztuk naraz, kliknięcie sztuki zmienia tylko ją i przelicza wiersz główny (reguły w RF-2). Domyślnie wydruk pokazuje wyłącznie wiersze główne; podwiersze są drukowane tylko wtedy, gdy użytkownik włączy taką opcję.
- **Tooltip:** Najechanie na każdy skrót (`Ł`, `TW`, `PNK` itd.) wyświetla jego pełną nazwę z legendy.
- **Legenda skrótów jest cały czas widoczna na dole widoku** (bez przycisku i bez okna), generowana w 100% ze słownika z bazy. Zawiera cztery ikony statusów oraz wszystkie części w tych samych strefach co tabela (skrót, pełna nazwa, w podpowiedzi typy domyślne). Legenda nie jest drukowana, bo przy długiej liście zaśmiecałaby wydruk.
- **Druk:** A4 poziomo, zawsze co najmniej 30 wierszy (brakujące są puste), wszystkie kolumny części mieszczą się na jednej stronie (zwarty układ, wąska kolumna `LP`, wąskie marginesy), tytuł „Zbiorcza tabela produkcji wentylatorów – detale CNC – <miesiąc>”. Przy około 30 zamówieniach tabela mieści się na jednej stronie.

- **Blokada archiwum (dotyczy `/produkcja`, `/cnc` i `/obecnosc`):** tabele starsze niż 2 miesiące wstecz względem bieżącego miesiąca w `Europe/Warsaw` są tylko do odczytu (w grudniu 2026 edytowalne są grudzień, listopad i październik). API zwraca `409` z komunikatem „Tabela starsza niż 2 miesiące jest zablokowana do edycji.”, a interfejs pokazuje pasek „Widok archiwalny (tylko do odczytu)” i wyłącza akcje edycji. Niezapłacone zamówienia przeniesione z dawnych miesięcy pozostają edytowalne, bo należą do bieżącej tabeli.
- **Miesiąc przy statusie wysyłki:** zmiana statusu wysyłki (np. „Zapłacone”) w tabeli wcześniejszego miesiąca zapisuje datę w tym miesiącu, więc zamówienie zostaje w tabeli tego miesiąca i nie przenosi się na bieżący.

### RF-6. Moduł: Zarządzanie słownikami (prosty panel administracyjny)
- Podgląd i prosta edycja słowników (`Typy wentylatorów`, `Części CNC`, `Przypisania części do typów`), aby w przyszłości można było dodać nowy detal bez zmian w kodzie.

### RF-7. Moduł: Lista obecności (prosty moduł dodatkowy)
- Zarządzanie listą pracowników (imię, nazwisko, aktywny/nieaktywny).
- Widok miesięczny **pionowy**: wiersze = dni wybranego miesiąca (weekendy wyróżnione wizualnie), a każdy pracownik ma własną grupę kolumn (`Od`, `Do`, `Podpis`), więc tabela poszerza się wraz z liczbą pracowników.
- Kliknięcie w dzień pozwala szybko oznaczyć status: `Obecny` (domyślnie 07:00–15:00), `Urlop`, `L4`, `Nieobecny`, `Nieobecność usprawiedliwiona`.
- W soboty, niedziele i polskie święta ustawowe można wpisać `Obecny` z godzinami (praca liczy się normalnie) albo `L4` (L4 obejmuje dni kalendarzowe). `Urlop` i obu nieobecności nie da się tam zapisać, a wpisów tego typu zapisanych wcześniej aplikacja nie pokazuje i nie liczy (zostają w bazie).
- Godziny pracy wynikają wyłącznie z godziny rozpoczęcia i zakończenia (różnica `Do` − `Od`, domyślnie 07:00–15:00 = 8 h); nadgodziny to po prostu dłuższy zakres. Dla nieobecności godziny są zerowane.
- Wyczyszczenie wpisu dnia to soft delete: pole jest puste i dzień nie liczy się do sum ani wypłaty, ale wpis zostaje w bazie. Fizycznie dane kasuje najwyżej skrypt uruchamiany świadomie, nigdy aplikacja.
- Weekendy i polskie święta ustawowe (w tym Wigilia, Boże Ciało) są wyszarzone na ekranie i wydruku.
- Proste podsumowanie w wierszu pod dniami: suma dni obecnych, suma godzin, dni urlopu/L4.
- Wydruk A4 pionowo z kolumnami `Od`, `Do`, `Podpis`, dzielony na arkusze po 4 pracowników; dwa tryby: „Drukuj dla pracowników” (puste pola dla dni obecności, widoczne `L4`/`U`/`N`/`NU`, bez wiersza `Razem`) oraz pełna wersja biurowa z godzinami i wierszem `Razem`. Aplikacja ma działać także w Firefoksie.
- **Historia stawek pracownika:** stawka godzinowa i premia godzinowa za obecność (`>= 0`, do dwóch miejsc po przecinku, premia domyślnie 2,00 zł) obowiązują od wybranego dnia. Dla dnia obowiązuje wpis o najpóźniejszej dacie „od” nie późniejszej niż ten dzień; brak wpisu oznacza 0. Jeden aktywny wpis na pracownika i dzień; usuwanie to soft delete; wpisów z datą w miesiącu zablokowanym (starszym niż 2 miesiące) nie można dodawać, edytować ani usuwać. Istniejący wpis można edytować (data, stawka, premia). Nie ma wpisów startowych: historia jest pusta, dopóki ktoś nie doda stawki.
- **Wynagrodzenie za miesiąc:** podstawa = godziny dni `Obecny` × stawka z danego dnia; premia = godziny dni `Obecny` × premia z danego dnia; urlop = 8 h × 100% stawki z danego dnia za każdy dzień roboczy oznaczony `Urlop`, bez premii; L4 = 1/30 średniego etatu (168 h) × 80% stawki z danego dnia za każdy dzień kalendarzowy oznaczony L4 (z weekendami i świętami), bez premii, a limit 33/14 dni (zasiłek z ZUS) nie jest uwzględniany; nieobecność i nieobecność usprawiedliwiona są niepłatne. Każdy składnik jest zaokrąglany do grosza raz, z sumy miesiąca (połówki w górę), a suma do wypłaty to suma zaokrąglonych składników. Okno „Wynagrodzenia” pokazuje przy pracy i urlopie liczbę dni i godzin, a przy L4 liczbę dni kalendarzowych.
- Wynagrodzenia otwiera w `/obecnosc` przycisk „Wynagrodzenia”: duże okno dla wybranego miesiąca z godzinami, stawką, premią, składnikami, sumą każdego pracownika i łączną sumą do wypłaty. „Edytuj” przy pracowniku otwiera drugie okienko z historią stawek, dodawaniem, edycją i usuwaniem (data domyślnie 1. dzień oglądanego miesiąca); nowa stawka nie nadpisuje starej. Stawkami zarządza się tylko w tym oknie (nie w panelu pracowników). Datę wybiera się z list (dzień, miesiąc, rok), bez natywnego pola daty. Okno widzi każdy z dostępem do aplikacji (aplikacja nie ma ról). Nie jest drukowane.

---

## 2. Wymagania niefunkcjonalne (RNF)

### RNF-1. Architektura i jakość kodu
- **Backend:** .NET Web API, EF Core. Provider bazy wybiera `Database:Provider`: `Sqlite` (domyślny, dev i Docker) albo `SqlServer` (Azure SQL, z ponawianiem połączeń). Każdy provider ma własny zestaw migracji uruchamianych przy starcie; seed słowników jest częścią migracji.
- **Frontend:** Angular (standalone components, Angular Signals: `signal()`, `computed()`, `input()`), ścisły TypeScript (`strict: true`, zakaz `any` i `unknown`).
- **Styl kodu:** Bez zbędnych komentarzy, krótkie inicjalizatory kolekcji w C# (`[]`), prosty podział warstw (bez zbędnego MediatR/CQRS i over-engineeringu).
- **Testowalność:** Testy jednostkowe dla logiki domenowej (m.in. generowanie części CNC ze słownika dla `WP`/`WPM`/`USLUGA`, przełączanie statusów, podsumowanie listy obecności).

### RNF-2. UI/UX i stylowanie (identyfikacja wizualna UNI-PRO)
- **Język aplikacji (UI):** Cały interfejs użytkownika (nawigacja, nagłówki, etykiety, przyciski, nazwy statusów, komunikaty walidacji, toasty, modale, format dat i liczb `pl-PL`) musi być w 100% po polsku. Nazwy w kodzie (klasy, zmienne, endpointy API, tabele i kolumny w bazie) pozostają po angielsku.
- **Kolory przewodnie zgodne z marką UNI-PRO:**
  - Kolor główny (Primary): głęboki granat / kobalt (`#1B2A8F` / `#142170`) – nagłówki, górny pasek nawigacji, główne przyciski.
  - Kolor akcentowy (Accent): wyrazisty żółty (`#F7E600` / `#FFD600`) – logo/badge UNI-PRO, aktywne zakładki, akcenty wyróżniające.
  - Tło i powierzchnie: jasne, czyste tło robocze (`#F8F9FA` / `#FFFFFF`) z wyraźnymi krawędziami komórek (`#DEE2E6`) dla maksymalnej czytelności gęstych tabel produkcyjnych.
  - Kolory semantyczne statusów: `Done` (stonowana zieleń), `InProgress` (bursztyn/niebieski), `Todo` (neutralny), `NotApplicable` (jasnoszary/wyszarzony), pilne/po terminie (wyraźny czerwony/różowy akcent jak zakreślacz na wydruku).
- **Ergonomia pracy na hali / w biurze:**
  - Przyklejone (sticky) nagłówki tabel i pierwsze kolumny (`LP`, `Typ / Model`, `Firma`, `#`, `Termin`) przy przewijaniu poziomym, w tabeli produkcji i w szerokiej tabeli CNC.
  - Stała legenda na dole ekranu w `/produkcja` (4 ikony statusów + etapy ze słownika `productionStages`), tak jak w `/cnc`; ukryta w druku.
  - Tryb przyjazny do druku (`@media print`) dla tabeli produkcji i tabeli CNC (ukrycie nawigacji, przycisków akcji i legendy, dopasowanie do strony A4 poziomo, co najmniej 31 wierszy na stronie w obu tabelach). Podwiersze sztuk zamówień wielosztukowych są drukowane tylko po włączeniu opcji przez użytkownika.

### RNF-3. Proces pracy i weryfikacja
- Małe, niezależne PR-y (jeden cel na PR).
- Przed każdym PR: `dotnet build`, `dotnet test`, `npm run build` muszą przejść bez błędów.
- Każdy PR aktualizuje `docs/PROJECT_STATE.md`.

### RNF-4. Ochrona danych produkcyjnych
- Dane produkcyjne (Azure SQL) mają kopie niezależne od bazy w Azure Blob (RNF-6), poza przywracaniem do punktu w czasie samej usługi.
- W trybie SQLite (lokalny sandbox) aplikacja sama tworzy spójne kopie bazy: jedną dziennie w katalogu `backups` obok bazy (30 dni, pierwsza z każdego miesiąca na stałe) i snapshot przed każdą migracją, nigdy nieusuwany automatycznie. Bez udanego snapshotu migracja się nie wykonuje.
- Development i testy nigdy nie łączą się z produkcyjną bazą ani magazynem. Jedyny wyjątek to odczyt dziennej kopii z Blob przez workflow `deploy-staging`, gdy odtwarza bazę Staging (RNF-5).
- PR zmieniający migracje pokazuje w komentarzu pełny SQL zmian. Operacje mogące niszczyć lub przepisywać dane wymagają ręcznego zatwierdzenia etykietą `approved-data-migration`.

### RNF-5. Hosting w kontenerze (Azure Container Apps, scale-to-zero)
- Produkcja działa wyłącznie w Azure Container Apps (plan Consumption, 0–1 replik, 0,25 vCPU / 0,5 GiB) pod domyślnym adresem HTTPS usługi, bez własnej domeny.
- Dostęp wymaga logowania Microsoft Entra ID (Easy Auth, jeden tenant), tylko dla dwóch przypisanych kont.
- Po każdym pushu na `main` obraz z `Dockerfile` trafia na `ghcr.io/seroth96/uni-pro` (tagi `edge` i `sha-<hash>`) i jest automatycznie wdrażany po digeście na Staging (0–1 replik).
- Przed wdrożeniem na Staging jego baza jest zasilana najnowszą dzienną kopią produkcyjną `unipro-daily-*.json.gz` z Azure Blob (tylko odczyt, logowanie OIDC) wyłącznie wtedy, gdy: ręczne uruchomienie ma zaznaczone `restore_backup` (domyślnie odznaczone), push na `main` zmienia `backend/Migrations/SqlServer/` albo pochodzi z PR-a z etykietą `need-restore`. W pozostałych przypadkach wdrożenie nie dotyka bazy ani działającej rewizji. Na czas odtwarzania aktywna rewizja Stagingu jest dezaktywowana, plik istnieje tylko w czasie joba, a błąd odtworzenia zatrzymuje wdrożenie. W podsumowaniu workflow jest powód decyzji i nazwa kopii albo informacja o pominięciu. Staging korzysta z tej samej rejestracji Entra ID co produkcja i ma wyłączony `BlobBackup` (workflow sprawdza to przy każdym wdrożeniu).
- Produkcja zmienia się wyłącznie przez ręczny release z `main` z wersją `MAJOR.MINOR.PATCH`: obraz `v<wersja>`, wdrożenie po digeście, a po nim zablokowana gałąź `release/v<wersja>`, tag `v<wersja>` i GitHub Release. Tag `latest` nie jest publikowany.
- Na produkcji reguła cron utrzymuje 1 replikę pn–pt 7:00–15:00 czasu polskiego, poza nią 0–1. Logowanie do Azure przez OIDC, wartości Azure wyłącznie w sekretach GitHub.
- Frontend nie odpytuje `/api/health` cyklicznie, żeby otwarta karta nie blokowała uśpienia kontenera: sprawdza przy starcie i po każdym powrocie na kartę.
- Opcja `Auth:RequireEasyAuthHeader` (domyślnie wyłączona, na produkcji włączona razem z Easy Auth) wymaga nagłówka `X-MS-CLIENT-PRINCIPAL` dla `/api/*` poza `/api/health`; bez niego API zwraca `401`.
- Dane produkcyjne w Azure przechowuje Azure SQL (`Database:Provider=SqlServer`); SQLite w kontenerze Azure nie jest używany do danych produkcyjnych.
- Aplikacja pokazuje środowisko i wersję: `GET /api/app-info` (chroniony jak pozostałe `/api/*`) zwraca `{ environment, version, commitSha }`. Środowisko pochodzi z `App:Environment` (`Staging`, `Local`, `Production`; bez wartości `Local` w trybie Development, inaczej `Production`), a wersja i commit z argumentów budowania obrazu (`edge` lub `v<wersja>`, 7 znaków SHA). Na Stagingu widać bursztynowy baner „STAGING – środowisko testowe” i prefiks `[STAGING] ` w tytule karty (lokalnie `[LOCAL] `). We wszystkich środowiskach jest jednoliniowa stopka z wersją i commitem. Baner i stopka nie zmieniają wysokości tabel `/produkcja` i `/cnc` i nie drukują się. Frontend pobiera te dane raz przy starcie.

### RNF-6. Azure SQL i kopie w Azure Blob
- Przy `SqlServer` i włączonej sekcji `BlobBackup` aplikacja tworzy logiczne kopie wszystkich tabel (z rekordami usuniętymi i historią LP) jako `json.gz` w Azure Blob: dzienną `unipro-daily-RRRR-MM-DD.json.gz` (30 dni, pierwsza z każdego miesiąca na stałe) i przed każdą migracją niepustej bazy `pre-migration-RRRRMMDD-HHmmss-<Nazwa>.json.gz`, nigdy nieusuwaną automatycznie.
- Gdy kopia w Blob jest włączona i snapshot przed migracją się nie uda, aplikacja nie startuje. Gdy jest wyłączona, migruje z ostrzeżeniem w logu.
- Teksty zamówienia dłuższe niż limit (model/usługa 500, firma 300, uwaga o silniku 300, uwagi 4000 znaków) są odrzucane przez API (400), a nie obcinane.
- Jednorazowe przeniesienie danych z SQLite wykonuje `scripts/migrate-sqlite-to-sqlserver`: 1:1 z oryginalnymi `Id`, w jednej transakcji, tylko do bazy bez danych biznesowych i z nietkniętymi słownikami (jedyny wyjątek od zakazu kasowania: wiersze seeda w tej świeżej bazie), z raportem liczności i kodem błędu przy niezgodności.
- Połączenie z Azure SQL ponawia błędy przejściowe tak, by start i pierwsze zapytanie przetrwały wybudzanie bazy serverless (do ok. 60 s).
- Migracje SQL Server podlegają tej samej kontroli `migration-guard` co SQLite.
- Kopię `json.gz` odtwarza `scripts/restore-backup` (ścieżka pliku jako argument, connection string w `UNIPRO_RESTORE_SQLSERVER`). Odmawia bazy, której nazwa nie kończy się na `-staging` (chyba że podano `--allow-non-staging`), oraz kopii z migracją nieznaną kodowi. Usuwa tabele `dbo` (nie bazę), migruje do wersji kopii, w jednej transakcji wstawia wszystkie wiersze z oryginalnymi `Id` i weryfikuje klucze obce, a potem migruje do bieżącej wersji. Logi zawierają tylko nazwę pliku, datę kopii, migracje i liczby wierszy, a przy błędzie etap, tabelę i numer błędu SQL. Nigdy nie zawierają danych ani nazw serwera i bazy.
