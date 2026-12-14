# UNI-PRO: stan projektu

Źródło prawdy o stanie projektu. Każdy PR musi aktualizować ten plik.

## Środowiska
- **Produkcja:** wyłącznie Azure (sekcja „Produkcja w Azure”), od 2026-12-08.
- **Staging:** osobna aplikacja w Azure Container Apps z własną bazą Azure SQL Serverless (darmowa, z auto-pause). Dostaje każdą zmianę z `main`, a jego bazę można warunkowo zasilić dzienną kopią produkcyjną, więc może zawierać prawdziwe dane, w tym pracowników i obecności (sekcja „Zasilanie Stagingu kopią produkcyjną”).
- **Lokalne (Docker, SQLite w `./data`, port 8080):** jednorazowy sandbox deweloperski i testowy. Można go uruchamiać, zatrzymywać, przebudowywać i resetować razem z bazą. Nie łączy się z zasobami produkcyjnymi.

## Struktura folderów
```
.github/workflows/claude.yml   akcja @claude (issue, komentarze, PR)
.github/workflows/ci.yml       build i testy (SQLite i SQL Server), smoke test obrazu Dockera, potem opus-review i qa-verify
.github/workflows/issue-flow.yml  Issue z etykietą analyze (analiza) lub approved (implementacja i PR)
.github/workflows/migration-guard.yml  podgląd SQL migracji w PR i blokada ryzykownych operacji
.github/workflows/deploy-staging.yml  po pushu na main: obraz na GHCR, warunkowe zasilenie bazy Staging kopią i wdrożenie na Staging
.github/workflows/deploy-release.yml  ręczny release: obraz v<wersja>, wdrożenie na produkcję, gałąź, tag i GitHub Release
.github/scripts/deploy-container-app.sh  wspólne wdrożenie rewizji w Container Apps po digeście i weryfikacja
.github/CODEOWNERS             właściciel: @Seroth96
.claude/skills/uni-pro-feature/  skill: analiza, akceptacja, implementacja i PR z kryteriami akceptacji
.claude/agents/system-analyst.md  subagent (Opus): potrzeba biznesowa → specyfikacja Issue
.claude/agents/qa-verifier.md  subagent (Sonnet): weryfikacja PASS/FAIL przed merge
.claude/skills/uni-pro-start/  skill: uruchom aplikację w Dockerze i podaj link
.claude/skills/uni-pro-stop/   skill: zatrzymaj Dockera i serwery dev
backend/                       .NET Web API (EF Core: SQLite lub SQL Server)
backend.Tests/                 testy xunit (WebApplicationFactory)
scripts/migrate-sqlite-to-sqlserver/  jednorazowe przeniesienie danych z unipro.db do Azure SQL
scripts/restore-backup/       odtworzenie bazy SQL Server z kopii json.gz (zasilanie Stagingu, odtwarzanie awaryjne)
frontend/                      Angular (standalone, Signals)
docs/PROJECT_STATE.md          ten plik
docs/REQUIREMENTS.md           specyfikacja wymagań (RF i RNF)
CLAUDE.md                      zasady pracy
README.md                      opis projektu, uruchomienie, proces zespołu agentów
UniPro.slnx                    rozwiązanie .NET
Directory.Build.props          UseAppHost=false (bez generowania lokalnych .exe)
Dockerfile                     multi-stage: Angular, publish .NET, aspnet 10 (alpine)
docker-compose.yml             lokalny sandbox: serwis unipro, port 8080, wolumen ./data, App__Environment=Local
.dockerignore                  wykluczenia kontekstu budowania
```

## Endpointy API
| Metoda | Ścieżka | Opis |
|---|---|---|
| GET | `/api/health` | `{ status: "ok", database: bool }`, sprawdza dostępność bazy przez otwarcie połączenia; dostępny bez nagłówka Easy Auth. Frontend (`HealthService`) pyta raz przy starcie i po każdym powrocie na kartę, bez cyklicznego odpytywania |
| GET | `/api/app-info` | `{ environment, version, commitSha }`; `environment` to `App:Environment` (`Staging`, `Local`, `Production`, bez rozróżniania wielkości liter; inna wartość daje `Production`), a bez niej `Local` w trybie Development i `Production` poza nim; `version` i `commitSha` to `App:Version` i `App:CommitSha` (domyślnie `dev` i `local`). Chroniony nagłówkiem Easy Auth jak pozostałe `/api/*`. Frontend (`AppInfoService`) pyta raz przy starcie |
| GET | `/api/dictionaries` | komplet słowników w jednym żądaniu: `fanTypes`, `cuttingParts`, `fanTypeParts`, `productionStages`, `materials`, posortowane po `DisplayOrder` |
| GET | `/api/dictionaries/fan-types` | typy wentylatorów / zleceń (`WP`, `WPM`, `WT`, `USLUGA`) |
| GET | `/api/dictionaries/materials` | materiały (`CZ` stal czarna, domyślny, `304`, `316`) |
| GET | `/api/dictionaries/cutting-parts` | części CNC; opcjonalnie `?fanTypeCode=WP` zwraca części przypisane do typu (kod bez rozróżniania wielkości liter; `WT`, `USLUGA` i nieznany kod zwracają `[]`) |
| GET | `/api/dictionaries/production-stages` | etapy główne produkcji |
| POST / PUT / DELETE | `/api/dictionaries/fan-types[/{id}]` | `{ code, name, displayOrder }`; kod zapisywany wielkimi literami i unikalny również względem usuniętych (409); DELETE to soft delete (`RemovedAt`), zawsze dozwolony, przypisania części zostają w bazie |
| POST / PUT / DELETE | `/api/dictionaries/cutting-parts[/{id}]` | `{ code, name, displayOrder, columnGroup }` (opcjonalne `isCnc`, domyślnie `true`: interfejs go nie wysyła ani nie pokazuje, kolumna zostaje w bazie i w odpowiedziach); kod unikalny również względem usuniętych (409); nowa część dostaje wiersze `NotApplicable` w istniejących zamówieniach; DELETE to soft delete, zawsze dozwolony (wiersze zamówień zostają) |
| POST / PUT / DELETE | `/api/dictionaries/materials[/{id}]` | `{ code, name, displayOrder, isDefault }`; kod unikalny również względem usuniętych (409); ustawienie `isDefault` zdejmuje flagę z poprzedniego domyślnego, zdjęcie flagi z jedynego domyślnego daje 400; DELETE to soft delete, materiał domyślny nie może być usunięty (409), używany może |
| PUT | `/api/dictionaries/fan-types/{fanTypeId}/parts` | body `{ "cuttingPartIds": [1, 2] }` zastępuje domyślne przypisania części dla typu; nie zmienia istniejących zamówień; nieznany `id` daje 400, brak typu 404 |
| GET | `/api/orders` | lista zamówień z `stages` i `cuttingParts`, sortowana po `orderNumber` (LP), `productionMonth`, `id`; filtry query: `month` (`RRRR-MM`; miesiąc późniejszy niż bieżący w `Europe/Warsaw` daje 400 „Tabela przyszłego miesiąca nie jest dostępna, dopóki ten miesiąc się nie rozpocznie.”), `company` (zawiera, bez rozróżniania wielkości liter), `fanTypeCode`, `search` (`modelOrService`, `company`, `motorNote`, `notes`), `hideDone` (ukrywa zamówienia z `GOT = Done`), `includeCarryOver` (domyślnie `false`; z `month` dodaje zamówienia z wcześniejszych miesięcy, które nie zostały jeszcze wysłane albo zostały wysłane dopiero od początku wybranego miesiąca; interfejs zawsze wysyła `true`; od zmiany „druk zawsze całej tabeli” interfejs prosi wyłącznie o `month` i `includeCarryOver=true`, a filtry typu, wyszukiwarkę i „Ukryj gotowe” stosuje po stronie klienta, więc wydruk ma pełną listę miesiąca; filtry API zostają dla innych klientów). **Przy `month` równym bieżącemu miesiącowi pierwsze wywołanie wykonuje przeniesienie (rollover) LP** (opis niżej) |
| GET | `/api/orders/{id}` | szczegóły zamówienia ze `stages` i `cuttingParts`, 404 gdy brak |
| POST | `/api/orders` | tworzy zamówienie i generuje etapy oraz części CNC, zwraca 201 z `Location`; 400 przy błędach walidacji |
| PUT | `/api/orders/{id}` | aktualizuje pola zamówienia ; przy zmianie `fanTypeId` części `Todo`/`NotApplicable` są dopasowywane do domyślnych przypisań nowego typu, a `InProgress`/`Done` zostają |
| GET | `/api/orders/removed` | lista usuniętych zamówień (`id`, `orderNumber`, `modelOrService`, `fanTypeCode`, `company`, `quantity`, `deadline`, `productionMonth`, `removedAt`), od ostatnio usuniętych |
| POST | `/api/orders/{id}/restore` | przywraca usunięte zamówienie (zachowuje statusy, sztuki i stan wysyłki oraz `LP`, o ile jest wolny w tabeli; gdy numer jest zajęty albo zamówienie przegapiło przeniesienie na bieżący miesiąc, dostaje `max + 1`), zwraca zamówienie; 404 dla nieusuniętego lub nieznanego |
| PATCH | `/api/orders/{id}/shipping` | body `{ "status": "ReadyToShip", "month": "2026-11" }` (`month` opcjonalny, `RRRR-MM`, interfejs zawsze wysyła miesiąc wybrany w tabeli; błędny format 400, miesiąc późniejszy niż bieżący 400, miesiąc zablokowany 409; gdy `month` jest wcześniejszy niż bieżący miesiąc w `Europe/Warsaw`, nowy krok dostaje datę końca ostatniego dnia tego miesiąca zamiast „teraz”, więc zamówienie oznaczone jako „Zapłacone” w listopadzie zostaje w tabeli listopadowej i nie przechodzi na grudzień); kolejność wysyłki: `None` → `ReadyToShip` („Do wysyłki”, wymaga `GOT = Done`) → `Paid` („Zapłacone”) → `Shipped` („Wysłane”); dozwolony jest tylko krok do przodu lub o jeden krok wstecz (inaczej 409). Każdy krok zapamiętuje moment (UTC). Zwraca zamówienie |
| DELETE | `/api/orders/{id}` | 409, gdy zamówienie ma jakikolwiek etap, część CNC (także w sztukach) w statusie `Done`, jest w trakcie wysyłki albo pochodzi z poprzedniego miesiąca (`canDelete` w odpowiedzi mówi z góry, czy usunięcie jest możliwe). Poza tym soft delete: ustawia `RemovedAt`, etapy i części zostają w bazie; zamówienie znika z listy, `GET`, `PUT`, `PATCH` zwracają 404; 204 |
| (blokada miesięcy) | `POST`/`PUT`/`DELETE` `/api/orders`, `POST /api/orders/{id}/restore`, `PATCH` etapów, części, sztuk i wysyłki oraz `PUT`/`DELETE /api/attendance/{employeeId}/{date}` | **Tabele starsze niż 2 miesiące są tylko do odczytu:** edytowalny jest bieżący miesiąc w `Europe/Warsaw` oraz dwa poprzednie (w grudniu 2026: `2026-12`, `2026-11`, `2026-10`), starsze dają `409 Conflict` z komunikatem „Tabela starsza niż 2 miesiące jest zablokowana do edycji.” (`MonthLock`, próg `Orders:EditableMonthsBack`, domyślnie 2; testy ogólne ustawiają duży próg, a `MonthLockTests` używa domyślnego). Dla zamówień liczy się **miesiąc efektywny**: niezapłacone zamówienie przenosi się do bieżącego miesiąca, więc jest edytowalne bez względu na miesiąc produkcji (inaczej nie dałoby się domknąć starych zaległości), a zapłacone/wysłane należy do miesiąca `PaidAt` (lub miesiąca produkcji, jeśli późniejszy). `POST`/`PUT` sprawdzają też `productionMonth` z żądania, `PATCH` wysyłki także `month`, `restore` miesiąc produkcji |
| PATCH | `/api/orders/{id}/stages/{stageId}` | body `{ "status": "InProgress" }`, `stageId` to `id` etapu ze słownika (`productionStages`), zwraca zaktualizowany etap (z `doneCount`); w zamówieniu wielosztukowym ustawia ten status na wszystkich sztukach |
| PATCH | `/api/orders/{id}/cutting-parts/{cuttingPartId}` | body `{ "status": "Done" }`, `cuttingPartId` to `id` części ze słownika, zwraca zaktualizowaną część (z `doneCount`); w zamówieniu wielosztukowym ustawia ten status na wszystkich sztukach |
| PATCH | `/api/orders/{id}/units/{unitNumber}/stages/{stageId}` | status jednej sztuki (`unitNumber` 1..`Quantity`); przelicza wiersz główny (`Done` gdy wszystkie sztuki `Done`, `NotApplicable` gdy wszystkie `NotApplicable`, `Todo` gdy wszystkie `Todo`, inaczej `InProgress`; dla `GOT` ustawia/czyści `CompletedAt`). Zwraca `{ unitNumber, stageId, status, main }`, gdzie `main` to przeliczony etap z `doneCount`. 404 dla `Quantity == 1`, nieznanej sztuki lub etapu |
| PATCH | `/api/orders/{id}/units/{unitNumber}/cutting-parts/{cuttingPartId}` | jak wyżej dla części CNC; zwraca `{ unitNumber, cuttingPartId, status, main }` |
| GET | `/api/employees` | lista pracowników (bez usuniętych), sortowana po `displayOrder`, nazwisku, imieniu; `?includeInactive=false` pomija nieaktywnych (domyślnie wszyscy) |
| POST / PUT / DELETE | `/api/employees[/{id}]` | `{ firstName, lastName, displayOrder, isActive }` (`isActive` domyślnie `true`; imię i nazwisko wymagane, do 64 znaków); DELETE to soft delete (`RemovedAt`), wpisy obecności zostają w bazie; nieznany lub usunięty `id` daje 404. `POST` nie tworzy żadnego wpisu stawki. Odpowiedzi nie zawierają stawek |
| GET / POST | `/api/employees/{id}/rates` | `GET`: `[{ id, effectiveFrom, hourlyRate, hourlyBonusRate }]` bez usuniętych, od najnowszego. `POST`: `{ effectiveFrom, hourlyRate, hourlyBonusRate? }` (premia domyślnie 2,00), 201; 400 przy braku daty lub stawki, wartości ujemnej, powyżej 99 999 999,99 albo z więcej niż 2 miejscami po przecinku; 409, gdy aktywny wpis z tym dniem istnieje albo miesiąc jest zablokowany; 404 dla nieznanego lub usuniętego pracownika |
| PUT | `/api/employees/{id}/rates/{rateId}` | `{ effectiveFrom, hourlyRate, hourlyBonusRate? }` (bez premii zostaje dotychczasowa), 200; walidacja jak w `POST`; 409, gdy inny aktywny wpis ma ten dzień albo stara lub nowa data jest w zablokowanym miesiącu; 404 dla nieznanego lub usuniętego |
| DELETE | `/api/employees/{id}/rates/{rateId}` | soft delete wpisu stawki, 204; 409 dla wpisu z zablokowanego miesiąca; 404 dla nieznanego lub już usuniętego. Przywracanie na razie w bazie (`RemovedAt = NULL`) |
| PUT | `/api/employees/order` | `{ ids: [id, ...] }`; ustawia `displayOrder` kolejno według podanych `id` (0, 1, 2, ...), co zmienia kolejność kolumn na liście obecności; pusta lub powtarzająca się lista daje 400, nieznany lub usunięty `id` 404; 204 |
| GET | `/api/attendance?month=RRRR-MM` | `{ month, employees: [{ id, firstName, lastName, isActive, entries: [{ date, status, hours, notes, startTime, endTime }], summary: { presentDays, totalHours, vacationDays, sickLeaveDays, absentDays }, pay: { hourlyRate, hourlyBonusRate, workHours, sickLeaveDays, basePay, bonusPay, sickLeavePay, total } }] }`; `pay` liczy `PayCalculator`: każdy dzień według stawki z tego dnia, premia tylko za `Present`, L4 = 8 h × 80% stawki bez premii, urlop i nieobecności niepłatne, składniki zaokrąglone raz do grosza (`AwayFromZero`), `total` to ich suma; `hourlyRate` i `hourlyBonusRate` to wpis obowiązujący ostatniego dnia miesiąca; aktywni pracownicy oraz nieaktywni, którzy mają wpisy w tym miesiącu (usunięci nigdy); błędny `month` daje 400. W weekendy i polskie święta (`Attendance/WorkCalendar.cs`) wpisy inne niż `Present` są pomijane w `entries`, `summary` i `pay` |
| PUT | `/api/attendance/{employeeId}/{date}` | `{ status, notes, startTime, endTime }`, `date` w formacie `RRRR-MM-DD`; tworzy lub aktualizuje wpis dnia; `status`: `Present`, `Vacation`, `SickLeave`, `Absent`, `Excused`. Dla `Present` serwer **zawsze sam liczy `hours` z różnicy `endTime - startTime`** (`GG:MM`; brakujący czas dostaje domyślny: `startTime` 07:00, `endTime` 15:00; koniec musi być później niż początek, inaczej 400; ręcznego pola `hours` nie ma, a przysłane jest ignorowane), np. 07:00–15:30 = 8,5. Dla `Vacation`, `SickLeave`, `Absent`, `Excused` serwer zeruje `startTime`, `endTime` i `hours`. `notes` do 500 znaków; 400 przy błędnych danych, 404 dla nieznanego pracownika. W soboty, niedziele i polskie święta ustawowe przyjmowany jest tylko `Present`; inny status daje `400` (`errors.status`) |
| DELETE | `/api/attendance/{employeeId}/{date}` | czyści wpis dnia (puste pole): soft delete (`RemovedAt`), 204 także gdy wpisu nie było. Ponowny `PUT` tworzy nowy wiersz, a wyczyszczony zostaje w bazie; przywracanie na razie w bazie |

Endpointy zwracają DTO (`backend/Dictionaries/DictionaryDtos.cs`, `backend/Orders/OrderDtos.cs`), nie encje EF. JSON w camelCase, enumy jako stringi (`Todo`, `InProgress`, `Done`, `NotApplicable`).

Zamówienie (`OrderRequest`): `orderNumber` (opcjonalny; gdy brak lub `<= 0`, nowe zamówienie dostaje `max + 1` spośród aktywnych zamówień numerowanych w danym miesiącu, niezależnie od terminu; `PUT` z innym `productionMonth` też nadaje `max + 1` w nowym miesiącu), `modelOrService`, `fanTypeId`, `materialId` (opcjonalny; przy tworzeniu bez wartości zamówienie dostaje materiał domyślny, czyli stal czarną, a w `PUT` brak wartości zostawia dotychczasowy materiał; nieistniejący `id` daje 400), `company`, `quantity` (`>= 1`), `deadline` (`RRRR-MM-DD`), `isUrgent`, `motorNote`, `notes`, `productionMonth` (`RRRR-MM`). **Zamówienie w trakcie wysyłki (`Do wysyłki`, `Zapłacone`, `Wysłane`) jest zablokowane:** `PUT` i `PATCH` statusów etapów, części i sztuk zwracają 409 („Cofnij status wysyłki, aby je zmienić”). Interfejs nie wysyła `orderNumber` (LP jest zawsze nadawany automatycznie). **Numeracja LP:** `OrderNumber` to zapisany numer zamówienia w tabeli miesiąca, a `NumberedMonth` mówi, dla którego miesiąca numer jest ważny. Edycja terminu i usunięcie zamówienia nie zmieniają numerów (luki są dozwolone do następnego przeniesienia). **Rollover** (`OrderNumbering.EnsureRolloverAsync`) wykonuje się leniwie, idempotentnie i w jednej transakcji przy pierwszym dostępie do bieżącego miesiąca (`GET /api/orders?month=<bieżący>`, `POST /api/orders` z bieżącym miesiącem, przywracanie): zamówienia z wcześniejszych miesięcy widoczne w tabeli (niewysłane albo wysłane w tym miesiącu) dostają LP `1..k` według `Deadline` (remis: dotychczasowy numer, potem `Id`), a ewentualne zamówienia samego miesiąca dostają kolejne numery. Zamówienie, które wróci do tabeli później (np. po cofnięciu wysyłki), jest dopisywane na końcu. Odpowiedzi nie mają już pola `listNumber`. Błędy walidacji zwracają 400 (`ValidationProblem`, klucze w camelCase, komunikaty po polsku). Błędny `month` w filtrze też daje 400, nieznany `fanTypeCode` daje pustą listę.

Pozostałe ścieżki `/api/...` zwracają 404. Wszystko inne trafia do `index.html` (Angular SPA, pliki z `wwwroot`).

Lokalnie w trybie dev backend nasłuchuje na `http://localhost:5241`, w Dockerze na `http://localhost:8080`.

## Modele bazy
Domyślnie baza SQLite: `Data Source=unipro.db` (`ConnectionStrings:Default`), w Dockerze `Data Source=/app/data/unipro.db`. Katalog pliku bazy jest tworzony przy starcie, jeśli nie istnieje. Z `Database:Provider=SqlServer` ten sam klucz zawiera connection string SQL Server (patrz „Azure SQL”).

Przy starcie aplikacja wykonuje `Database.Migrate()`, a przed nim snapshot istniejącej bazy (sekcja „Kopie zapasowe i migracje”). Seed słowników jest częścią migracji `InitialDictionaries` (dane w `backend/Data/DictionarySeedData.cs`, podpięte przez `HasData`), więc wykonuje się dokładnie raz na bazę i nie nadpisuje późniejszych zmian w danych. Zmiana seeda w przyszłości = zmiana w `DictionarySeedData.cs` i nowa migracja (EF wygeneruje w niej insert/update/delete różnicy).

| Tabela | Pola | Seed |
|---|---|---|
| `FanTypes` | `Id`, `Code` (unikalny), `Name`, `DisplayOrder` | 4: `WP` (wentylator promieniowy), `WPM` (promieniowy modułowy do zabudowy), `WT` (transportowy), `USLUGA`; kolejność w UI: WP, WPM, WT, USLUGA |
| `Materials` | `Id`, `Code` (unikalny), `Name`, `DisplayOrder`, `IsDefault` | 3: `CZ` stal czarna (domyślny), `304` stal nierdzewna, `316` stal kwasoodporna |
| `CuttingParts` | `Id`, `Code` (unikalny), `Name`, `IsCnc`, `DisplayOrder`, `ColumnGroup` (nullable) | 28 części `Ł` do `WS` (Pb i PBS rozdzielone na boki `Pb1`/`Pb2`, `PBS1`/`PBS2` migracją `SplitPodestSides`; `HasData` w `DictionarySeedData` nadal ma 26 części, bo zmiana seedu wymusiłaby zmianę modelu, a dane dochodzą migracją); `ColumnGroup` dla par `S-TW2`, `BN-PNK`, `BW-PBK`, `Ti-Pan`, `Pn-PNS`, `KW-PW` oraz `Pb` (Pb1+Pb2) i `PBS` (PBS1+PBS2) |
| `FanTypeParts` | klucz złożony (`FanTypeId`, `CuttingPartId`), `IsDefault` | 38: `WP` 19 (12 wspólnych + 7 własnych), `WPM` 19, `WT` i `USLUGA` brak (części dla `WT` do uzupełnienia nową migracją) |
| `ProductionStages` | `Id`, `Code` (unikalny), `Name`, `DisplayOrder` | 8: `W`, `Pst`, `Sp`, `Mal/Śr`, `Wy`, `Sil`, `M`, `GOT` |
| `Orders` | `Id`, `OrderNumber`, `ModelOrService`, `FanTypeId` (FK, restrict), `MaterialId` (FK, restrict), `Company`, `Quantity`, `Deadline` (`DateOnly`), `IsUrgent`, `MotorNote`, `Notes`, `ProductionMonth` (`RRRR-MM`), `NumberedMonth` (miesiąc, dla którego ważny jest `OrderNumber`; migracja `AddOrderNumberedMonth` ustawia `NumberedMonth = ProductionMonth`), `CreatedAt`, `ReadyToShipAt`, `PaidAt`, `ShippedAt` (UTC, nullable; stan wysyłki wynika z ostatniej ustawionej daty), `RemovedAt`; indeks (`ProductionMonth`, `OrderNumber`) | brak |
| `OrderStages` | `Id`, `OrderId` (cascade), `ProductionStageId`, `Status` (string), `CompletedAt` (UTC, nullable: moment kliknięcia „gotowe”, ustawiany przy przejściu w `Done`, czyszczony przy wyjściu); unikalny indeks (`OrderId`, `ProductionStageId`) | brak |
| `OrderCuttingParts` | `Id`, `OrderId` (cascade), `CuttingPartId`, `Status` (string); unikalny indeks (`OrderId`, `CuttingPartId`) | brak |
| `OrderUnitStages` | `Id`, `OrderId` (cascade), `UnitNumber`, `ProductionStageId`, `Status` (string), `RemovedAt`; unikalny indeks (`OrderId`, `UnitNumber`, `ProductionStageId`) | brak |
| `OrderUnitCuttingParts` | `Id`, `OrderId` (cascade), `UnitNumber`, `CuttingPartId`, `Status` (string), `RemovedAt`; unikalny indeks (`OrderId`, `UnitNumber`, `CuttingPartId`) | brak |
| `Employees` | `Id`, `FirstName`, `LastName` (do 64 znaków), `IsActive` (domyślnie `true`), `DisplayOrder`, `RemovedAt` (soft delete) | brak |
| `AttendanceEntries` | `Id`, `EmployeeId` (FK, restrict), `Date` (`DateOnly`), `Status` (string: `Present`, `Vacation`, `SickLeave`, `Absent`, `Excused`), `Hours` (`decimal?`, liczone z `StartTime`/`EndTime`), `StartTime`, `EndTime` (`TimeOnly?`, migracja `AddAttendanceTimes`), `Notes` (do 500 znaków), `RemovedAt` (soft delete, migracja `AddAttendanceSoftDelete`); unikalny indeks (`EmployeeId`, `Date`) tylko dla nieusuniętych | brak |
| `EmployeeRates` | `Id`, `EmployeeId` (FK, restrict), `EffectiveFrom` (`DateOnly`), `HourlyRate`, `HourlyBonusRate` (`decimal(10,2)`), `RemovedAt` (soft delete); unikalny indeks (`EmployeeId`, `EffectiveFrom`) tylko dla nieusuniętych. Migracja `AddEmployeeRates` (SQLite i SQL Server) tworzy pustą tabelę: nie ma wpisów startowych, historia jest pusta, dopóki ktoś nie doda stawki. Wstawianie wpisów od 2000-01-01 usunięto z tej migracji przed pierwszym releasem; baza, która zastosowała ją wcześniej, zachowuje te wpisy do czasu odtworzenia | brak |

**Sztuki zamówienia.** Zamówienia z `Quantity == 1` nie mają wierszy w tabelach `OrderUnit*`. Dla `Quantity > 1` każda sztuka `1..Quantity` ma własny status każdego etapu i każdej części CNC (także usuniętych i `NotApplicable`, żeby przywrócenie części było spójne), a wiersze `OrderStages`/`OrderCuttingParts` są wierszem głównym, przeliczanym ze sztuk. Reguły (`backend/Orders/OrderUnits.cs`):
- Tworzenie zamówienia: sztuki startują ze statusami wiersza głównego (`Todo`, a części wg domyślnych przypisań typu).
- `PATCH` wiersza głównego nadpisuje wszystkie sztuki; `PATCH` sztuki przelicza wiersz główny (reguła w opisie endpointu).
- `PUT` ze zmianą `Quantity`: `1 → N` kopiuje statusy wiersza głównego do wszystkich sztuk; `M → N` (`M > 1`) dopisuje sztuki `M+1..N` ze statusami startowymi (etapy `Todo`, części wg słownika) i przelicza wiersz główny (zakończony wiersz wraca do `InProgress`, a `GOT` traci `CompletedAt`); `M → N` mniejsze (`N > 1`) usuwa sztuki `> N` i przelicza wiersz główny; `M → 1` usuwa sztuki, a wiersz główny zostaje bez zmian.
- Zmiana typu wentylatora dopasowuje części `Todo`/`NotApplicable` również w sztukach, a potem przelicza wiersz główny. Nowa część słownika dostaje `NotApplicable` we wszystkich sztukach istniejących zamówień wielosztukowych.
- „Usuwanie” sztuk jest miękkie (`RemovedAt`, zgodnie z zasadą soft delete); ponowne zwiększenie `Quantity` przywraca wiersze ze statusami startowymi, a nie z przeszłości.
- `OrderDto.units`: lista sztuk (`unitNumber`, `stages` jako `stageId` + `status`, `cuttingParts` jako `cuttingPartId` + `status`); `[]` dla `Quantity == 1`. `stages[].doneCount` i `cuttingParts[].doneCount` to liczba sztuk `Done` (`null` dla `Quantity == 1`), np. do wyświetlania `5/12`.
- `Quantity` ma górny limit 500 (400 `quantity`), żeby literówka nie tworzyła setek tysięcy wierszy.
- Teksty zamówienia mają limity (po przycięciu spacji): `modelOrService` 500, `company` 300, `motorNote` 300, `notes` 4000 znaków (`OrderTextLimits`); dłuższe dają 400. SQLite sam długości nie pilnuje, a SQL Server ma kolumny o tych samych rozmiarach.

`Status` to enum `ProductionTaskStatus` (`Todo`, `InProgress`, `Done`, `NotApplicable`), zapisywany w bazie jako tekst. Przy tworzeniu zamówienia powstają wiersze `OrderStages` dla wszystkich etapów (`Todo`) i `OrderCuttingParts` dla wszystkich części: `Todo`, gdy para (typ, część) ma `IsDefault = true` w `FanTypeParts`, w przeciwnym razie `NotApplicable`.

**Soft delete (zasada: aplikacja nigdy nie kasuje danych fizycznie).** `FanTypes`, `CuttingParts`, `Materials`, `Orders`, `Employees`, `AttendanceEntries` i `EmployeeRates` mają nullable `RemovedAt` (UTC; interfejs `ISoftDeletable`, rozszerzenie `Active()` w `backend/Data/SoftDelete.cs`). `DELETE` tylko ustawia `RemovedAt`; przywrócenie = wyzerowanie kolumny. Dla zamówień jest to endpoint i widok „Usunięte” (patrz niżej); słowniki przywraca się na razie w bazie. Reguły:
- Słowniki (`GET /api/dictionaries...`), `PUT .../parts` i listy wyboru w UI pokazują wyłącznie aktywne pozycje; usunięty element nie może być wybrany ani przypisany do nowych zamówień (400 `fanTypeId`/`materialId`, 404 przy edycji lub ponownym usunięciu).
- Zamówienie, które używa już usuniętego typu lub materiału, nadal je wyświetla: `OrderDto` ma `fanTypeRemoved`, `materialRemoved` i `isRemoved` przy częściach CNC. Zamówienie może zachować usuniętą wartość przy zapisie (`PUT`), ale nie można do niej wrócić po zmianie. Usunięte części w statusie `NotApplicable` są ukrywane, pozostałe tworzą w tabeli CNC osobną, wyszarzoną kolumnę.
- Kod usuniętego elementu pozostaje zajęty (409 z podpowiedzią „zajęty przez usunięty element”), a `OrderNumber` usuniętego zamówienia nie jest ponownie używany.
- Przypisania części do typów (`FanTypeParts`) nigdy nie są kasowane: odznaczenie ustawia `IsDefault = false`, a przypisania do usuniętych części i typów zostają w bazie. Materiał domyślny nie może zostać usunięty.

Migracje: `backend/Migrations/` (`InitialDictionaries`, `AddOrders`, `AddMaterialsAndTransportFans`, `AddOrderStageCompletedAt`, `AddSoftDelete`, `AddOrderUnits`, `RemoveOrderArchive`, `AddOrderShipping`, `SplitPodestSides`, `AddAttendance`, `AddOrderNumberHistory`, `AddEmployeeRates`, `AddAttendanceSoftDelete`). `AddOrderNumberHistory` tworzy tabelę historii numerów LP. `AddOrderShipping` dodaje daty wysyłki i oznacza istniejące zamówienia z `GOT = Done` jako wysłane (z datą ukończenia `GOT`, a bez niej z datą `2000-01-01`), żeby nie zaczęły się przenosić na kolejne miesiące. `RemoveOrderArchive` usuwa kolumnę `Orders.IsArchived`: archiwizacja nie jest potrzebna, bo tabele pokazują zamówienia danego miesiąca, a nieukończone przechodzą na kolejny miesiąc (w interfejsie nie ma już pola „Zarchiwizowane” ani filtra „Pokaż zarchiwizowane”). `AddSoftDelete` dodaje `RemovedAt` do czterech tabel. `AddOrderUnits` tworzy tabele `OrderUnitStages` i `OrderUnitCuttingParts` i dla istniejących zamówień z `Quantity > 1` tworzy sztuki, kopiując statusy z wierszy głównych (test migracji na bazie sprzed zmiany). `AddMaterialsAndTransportFans` zmienia nazwy typów `WP` i `WPM`, dodaje typ `WT` i słownik materiałów oraz kolumnę `Orders.MaterialId` (istniejące zamówienia dostają stal czarną, co sprawdza test migracji). `AddOrderStageCompletedAt` dodaje nullable `OrderStages.CompletedAt` bez przepisywania istniejących danych. Nową migrację generuj w kontenerze SDK (lokalnie Smart App Control blokuje `dotnet ef`) z `dotnet-ef` w wersji 10.0.15, komendami z akapitu „Dwa zestawy migracji”. `DesignTimeDbContextFactory` pozwala narzędziu działać bez startu aplikacji.

**Dwa zestawy migracji.** Od dodania SQL Server każda zmiana modelu wymaga dwóch migracji (test `Both_migration_sets_match_the_model` pilnuje, że żadnej nie brakuje), a `dotnet ef` zawsze potrzebuje `--context`:

- SQLite: `dotnet ef migrations add <Nazwa> --context AppDbContext --project backend --output-dir Migrations`
- SQL Server: `dotnet ef migrations add <Nazwa> --context SqlServerAppDbContext --project backend --output-dir Migrations/SqlServer`

Ręczny SQL z migracji (przekształcanie danych) trzeba powtórzyć w obu, w SQL Server z literałami `N'...'` (bez tego polskie znaki się psują). `InitialSqlServer` zawiera pełny schemat, seed i powtórzony podział `Pb`/`PBS` z `SplitPodestSides`, więc świeże słowniki obu providerów są identyczne.

## Kopie zapasowe i migracje
Kopie plikowe poniżej dotyczą trybu SQLite, czyli lokalnego sandboxa. Produkcję chronią Azure SQL i kopie w Azure Blob (sekcja „Azure SQL”).

Kopie robi `SqliteBackupService` (`backend/Data/`) przez `VACUUM INTO`: spójna, samodzielna kopia działającej bazy razem z danymi z WAL, bez zatrzymywania aplikacji. Plik powstaje najpierw jako `.tmp` i dopiero po udanym zapisie dostaje właściwą nazwę, więc przerwany zapis nie udaje gotowej kopii. Katalog: `backups` obok pliku bazy, w Dockerze `/app/data/backups`, czyli `./data/backups` na komputerze. Kopie leżą na tym samym dysku co baza, więc nie chronią przed jego awarią.

Konfiguracja (sekcja `DatabaseBackup`): `Enabled` (domyślnie `true`), `Directory` (opcjonalny inny katalog), `DailyRetentionDays` (domyślnie 30). Bez kopii obywa się baza `:memory:`, brak pliku bazy i `Enabled: false` (tak ustawiają testy ogólne w `ApiFactory`).

- **Dzienna** `unipro-daily-RRRR-MM-DD.db` (data w `Europe/Warsaw`): `DailyBackupWorker` przy starcie i co godzinę tworzy brakującą kopię na dziś, więc nocne wyłączanie laptopa nie przeszkadza. Kopie starsze niż `DailyRetentionDays` są usuwane, ale pierwsza zachowana z każdego miesiąca zostaje na stałe. Błąd kopii dziennej trafia do logu i nie zatrzymuje aplikacji.
- **Przed migracją** `pre-migration-RRRRMMDD-HHmmss-<Migracja>.db`: powstaje przy starcie, gdy baza istnieje i ma oczekujące migracje (log wymienia je wszystkie). Jeśli kopia się nie uda, aplikacja nie startuje i niczego nie migruje. Te pliki nigdy nie są usuwane automatycznie (przy pętli restartów po nieudanej migracji przybywa ich z każdą próbą).

**Przywracanie:** zatrzymaj aplikację (`docker compose down`), odłóż na bok `data/unipro.db`, `data/unipro.db-wal` i `data/unipro.db-shm`, skopiuj wybraną kopię jako `data/unipro.db` i uruchom aplikację. Przywracając snapshot sprzed migracji, uruchom poprzednią wersję aplikacji, bo nowa od razu zmigruje bazę ponownie.

**CI migracji** (`.github/workflows/migration-guard.yml`, job `migration-guard`): gdy PR zmienia `backend/Migrations/`, generuje `dotnet ef migrations script` od ostatniej niezmienionej migracji z gałęzi bazowej (zwykle ostatniej na `main`; przy edycji istniejącej migracji od tej przed nią), wpisuje listę plików i SQL w jeden aktualizowany komentarz PR (pełny skrypt także jako artefakt `migration-sql`). `DROP TABLE` (także przebudowa tabeli w SQLite), `DROP COLUMN`, `DELETE FROM`, `TRUNCATE` i `UPDATE` tabel z danymi czerwienią check, dopóki PR nie dostanie etykiety `approved-data-migration`. Migracje SQLite i SQL Server (`backend/Migrations/SqlServer/`) mają osobne skrypty i sekcje w tym samym komentarzu, z tymi samymi regułami. Etykieta obowiązuje też dla kolejnych commitów, więc po zmianie migracji przejrzyj komentarz ponownie. `migration-guard` jest wymaganym checkiem w branch protection, razem z `backend` i `frontend`.

## Azure SQL
`Database:Provider` (zmienna `Database__Provider`): `Sqlite` (domyślnie) albo `SqlServer`; inna wartość zatrzymuje start. `SqlServer` używa `SqlServerAppDbContext` z `EnableRetryOnFailure` (6 ponowień, przerwa do 30 s, razem ok. 60 s: tyle potrzebuje uśpiona baza serverless na wybudzenie; obejmuje zapytania i `MigrateAsync` przy starcie) i connection stringiem z `ConnectionStrings:Default` (w Azure jako sekret). Kopie plikowe SQLite są wtedy pominięte. Obraz zawiera `icu-libs` i `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false`, których wymaga `Microsoft.Data.SqlClient`.

**Kopie w Azure Blob** (sekcja `BlobBackup`): `Enabled` (domyślnie `false`), `ConnectionString` (sekret), `ContainerName` (`backups`), `DailyRetentionDays` (30). Eksport (`DatabaseExporter`) czyta tabele prosto z bazy, nie przez model EF, więc działa też na schemacie sprzed migracji. Format: gzip z JSON `{ formatVersion, createdAtUtc, provider, tables: { <Tabela>: [wiersze] } }`, razem z `__EFMigrationsHistory`. `BlobBackupWorker` przy starcie i co godzinę sprawdza listę plików; bazy dotyka tylko, gdy brakuje kopii na dziś. Przy uśpionym kontenerze dzień bez ruchu nie ma kopii. Zalecane: włączyć soft delete dla blobów na koncie magazynu.

**Odtwarzanie:** pierwsza linia to przywracanie do punktu w czasie w Azure SQL. Pliki `json.gz` odtwarza `scripts/restore-backup`: argumentem jest ścieżka pliku, a connection string SQL Server pochodzi ze zmiennej `UNIPRO_RESTORE_SQLSERVER`.

```powershell
dotnet run --project scripts/restore-backup -- <plik.json.gz>
```

- **Zabezpieczenia:** narzędzie odmawia, gdy nazwa bazy (`DB_NAME()`) nie kończy się na `-staging`; odtwarzanie awaryjne innej bazy wymaga flagi `--allow-non-staging`. **Usuwa wszystkie tabele `dbo` w bazie docelowej** razem z danymi. Odmawia też przed dotknięciem bazy, gdy plik nie jest kopią w formacie `DatabaseExporter` albo zawiera migracje nieznane kodowi (np. z nowszej wersji lub z SQLite).
- **Przebieg:** usunięcie kluczy obcych i tabel `dbo` (bez `DROP DATABASE`, wystarcza `db_owner`), migracja do ostatniej migracji z kopii, w jednej transakcji wstawienie wszystkich wierszy z oryginalnymi `Id` i weryfikacja kluczy obcych, a na końcu nowsze migracje z bieżącego kodu. Tabele i kolumny w kopii muszą zgadzać się ze schematem jej migracji.
- **Logi:** tylko nazwa pliku, `createdAtUtc`, migracje i liczby wierszy, a przy błędzie etap, tabela i numer błędu SQL. Nigdy connection string, nazwy serwera i bazy ani wartości z danych.
- **Połączenie:** 6 prób z przerwami do 30 s (wybudzanie bazy serverless).

**Przeniesienie danych (wykonane 2026-12-08).** Skrypt zostaje na wypadek zasilenia nowej, pustej bazy. Nie uruchamiaj go w ramach developmentu przeciwko produkcji. Procedura: zatrzymaj aplikację źródłową, zrób kopię jej katalogu `data`, wpuść swój adres IP w zaporze Azure SQL i z katalogu repozytorium uruchom:

```powershell
$env:UNIPRO_SQLSERVER = Read-Host "Connection string Azure SQL"
```

```powershell
docker run --rm -v "${PWD}:/repo:ro" -v "${PWD}\data:/data:ro" -e UNIPRO_SQLSERVER mcr.microsoft.com/dotnet/sdk:10.0 sh -c "mkdir /w && tar -C /repo --exclude=./data --exclude=.git --exclude=node_modules --exclude=bin --exclude=obj -cf - . | tar -C /w -xf - && dotnet run --project /w/scripts/migrate-sqlite-to-sqlserver -- /data/unipro.db"
```

Skrypt czyta kopię pliku (oryginału nie zmienia), odmawia przy innej wersji migracji źródła, za długich tekstach lub kodach różniących się tylko wielkością liter, nakłada migracje SQL Server, w jednej transakcji kopiuje wszystkie tabele z oryginalnymi `Id` i wypisuje liczby rekordów. Odmawia, gdy w celu są jakiekolwiek dane biznesowe (także usunięte) albo ktoś zmienił słowniki; w pustej bazie zastępuje wiersze seeda stanem z `unipro.db`. Kod wyjścia 0 oznacza sukces.

**Znane ograniczenia:** ponowienie zapisu po zerwanym, ale zatwierdzonym połączeniu może w rzadkim przypadku zdublować rekord; pierwsze sprawdzenie `/api/health` po uśpieniu bazy serverless może zwrócić `database: false`.

## Produkcja w Azure (RNF-5)
- **Aplikacja:** Azure Container Apps, plan Consumption, 0–1 replik (scale-to-zero; w godzinach pracy reguła KEDA cron, niżej), 0,25 vCPU / 0,5 GiB RAM. Domyślny adres HTTPS usługi, bez własnej domeny; użytkownicy mają go przypiętego jako aplikację lub skrót.
- **Baza:** Azure SQL Database (Basic), `Database__Provider=SqlServer`.
- **Kopie:** Azure Blob Storage, dzienne i przed migracją (`BlobBackup`, sekcja „Azure SQL”).
- **Dostęp:** Microsoft Entra ID przez Easy Auth (jeden tenant, tylko dwa przypisane konta) i `Auth__RequireEasyAuthHeader=true`.
- **Wdrożenie:** wyłącznie ręcznym releasem po niezmiennym digeście obrazu (sekcja „Wdrożenia (CD)”). Merge do `main` nie zmienia produkcji. Do pierwszego releasu produkcja działa na ostatnim obrazie z tagiem `latest`, którego żaden workflow już nie nadpisuje.
- **GHCR:** bez hasła Azure pobierze obraz tylko przy widoczności pakietu `Public` (nieodwracalnej); pakiet prywatny wymaga w Container Apps tokenu `read:packages`.
- **Uśpienie (scale-to-zero):** frontend nie odpytuje API cyklicznie, więc bezczynna otwarta karta nie wybudza kontenera. Kropka statusu pokazuje stan z ostatniego sprawdzenia (start lub powrót na kartę). Pierwsze żądanie po uśpieniu trwa dłużej (start, kopia i migracje).
- **Easy Auth:** `Auth:RequireEasyAuthHeader` (zmienna `Auth__RequireEasyAuthHeader`, domyślnie `false`). Gdy `true`, `/api/*` poza `/api/health` bez niepustego nagłówka `X-MS-CLIENT-PRINCIPAL` dostaje `401`. Backend nie weryfikuje treści nagłówka, więc włączaj tylko razem z uwierzytelnianiem Container Apps; bez bramki nagłówek można podrobić.
- **Dane:** SQLite w Container Apps nie nadaje się na produkcję: bez wolumenu baza znika po uśpieniu, restarcie i nowej rewizji, a na Azure Files (SMB) grozi uszkodzeniem.
- `HEALTHCHECK` z `Dockerfile` nie działa w Container Apps; sondy na `/api/health` ustawia się w usłudze.

## Wdrożenia (CD)
Akcje GitHub we wszystkich workflowach są w wersjach działających na Node.js 24 (`checkout@v7`, `setup-dotnet@v6`, `setup-node@v7`, `upload-artifact@v7`, `azure/login@v3`).

| | Staging | Produkcja |
|---|---|---|
| Workflow | `deploy-staging.yml` | `deploy-release.yml` |
| Start | push na `main`, ręcznie `workflow_dispatch` | tylko ręcznie (`workflow_dispatch`) z `main`, parametr `version` |
| GitHub environment | `staging` | `production` |
| Tagi obrazu | `edge`, `sha-<7 znaków>` | `v<wersja>` |
| Sufiks rewizji | `edge-<7 znaków>` | `v<wersja z myślnikami>`, np. `v1-0-0` |
| Skalowanie | 0–1 replik | reguła KEDA cron: 1 replika pn–pt 7:00–15:00 (`Europe/Warsaw`), poza tym 0–1 |

- **Release:** Actions → „Deploy Release” → gałąź `main`, `version` w formacie `MAJOR.MINOR.PATCH` bez `v`. Przed buildem workflow odrzuca inną gałąź, zły format oraz istniejącą gałąź `release/v<wersja>` lub tag `v<wersja>`. Dopiero po udanym wdrożeniu tworzy gałąź `release/v<wersja>`, tag `v<wersja>` i GitHub Release z tagiem obrazu i digestem.
- **Zablokowane wydania:** Rulesety na GitHubie blokują zmianę i usunięcie gałęzi `release/*` i tagów `v*`. Na gałęziach release nikt nie pracuje. Hotfix to zwykły PR do `main` i release z kolejnym numerem patch, np. `1.0.1`.
- **Digest:** wdrożenie zawsze wskazuje `ghcr.io/seroth96/uni-pro@sha256:...`, więc restart i zimny start nie podmieniają wersji. Tag `latest` nie jest publikowany. Żaden workflow nie czeka na CI z `main`; zmiany trafiają tam przez PR z wymaganymi checkami.
- **Wersja i środowisko:** `Dockerfile` przyjmuje build-args `APP_VERSION` (domyślnie `dev`) i `GIT_SHA` (domyślnie `local`) i zapisuje je w obrazie jako `App__Version` i `App__CommitSha`. Staging buduje z `edge`, release z `v<wersja>`, oba z 7 znakami SHA. Środowiska nie ma w obrazie: `deploy-container-app.sh` dostaje je jako trzeci argument (`Staging` albo `Production`) i przy każdym wdrożeniu ustawia zmienną `App__Environment` przez `--set-env-vars`, więc pozostałe zmienne aplikacji zostają.
- **Weryfikacja:** `.github/scripts/deploy-container-app.sh` czeka do 10 minut, aż aplikacja ma `provisioningState = Succeeded`, rewizja `Provisioned` i jest `latestReadyRevisionName`. Nie odpytuje aplikacji po HTTP (blokuje to Easy Auth). Przy 0 replikach kopia i migracja mogą ruszyć dopiero przy pierwszym żądaniu, więc zielone wdrożenie nie dowodzi udanej migracji: po releasie otwórz aplikację i sprawdź logi.
- **Ponowienie:** gdy rewizja o danym sufiksie już istnieje, kolejna dostaje dopisek `-r<numer runu>-<próba>`. Ponowiony release przed utworzeniem tagu buduje obraz od nowa (nowy digest pod tym samym tagiem `v<wersja>`).
- **Release przerwany po wdrożeniu:** jeśli gałąź i tag nie powstały, uruchom ponownie nieudany job albo utwórz je ręcznie na wdrożonym commicie. Jeśli powstały, a brakuje GitHub Release, dokończ sam Release (ponowne uruchomienie odrzuci istniejącą wersję). Digest jest w logu kroku budowania obrazu.

```powershell
git push --atomic origin <sha>:refs/heads/release/v<wersja> <sha>:refs/tags/v<wersja>
```

```powershell
gh release create v<wersja> --verify-tag --generate-notes --notes "Obraz: ghcr.io/seroth96/uni-pro:v<wersja>, digest: <digest>"
```

- **Cofnięcie wersji:** ręcznie w Azure `az containerapp update --image <poprzedni obraz@sha256>`. Baza się nie cofa: stary kod działa na nowszym schemacie tylko przy migracjach dodających (nowe tabele i kolumny), więc zmiany niszczące dziel na dwa wydania. Dane przywraca się przez przywracanie do punktu w czasie w Azure SQL lub z kopii w Blob, bez kasowania rekordów.
- **Konfiguracja poza repozytorium:** sekrety repo `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`, `AZURE_RESOURCE_GROUP`; w environmentach `staging` i `production` osobny `AZURE_CONTAINER_APP_NAME`. W Azure dwa federated credentials (subject `repo:<właściciel>/<repo>:environment:staging` i `...:environment:production`) oraz reguła skalowania cron. Zalecane: w obu environmentach dopuścić wdrożenia tylko z `main`.

### Zasilanie Stagingu kopią produkcyjną

`deploy-staging.yml` odtwarza bazę Staging tylko wtedy, gdy zachodzi co najmniej jeden warunek. Krok decyzyjny ustala `restore_reason`:

| `restore_reason` | Kiedy |
|---|---|
| `manual` | ręczne uruchomienie z zaznaczonym `restore_backup` (domyślnie odznaczony) |
| `migrations` | push na `main`, który od poprzedniego stanu `main` zmienia coś w `backend/Migrations/SqlServer/` |
| `label: need-restore` | push na `main` z PR-a z etykietą `need-restore` |
| `skipped` | pozostałe przypadki: tylko obraz i nowa rewizja, baza i poprzednia rewizja zostają nietknięte |

Przy odtwarzaniu workflow robi po kolei: build i push obrazu, build narzędzia, logowanie OIDC, kontrolę `BlobBackup` (ta działa przy każdym wdrożeniu), pobranie najnowszego (według daty w nazwie) `unipro-daily-*.json.gz` z kontenera `backups`, dezaktywację aktywnej rewizji Stagingu, `scripts/restore-backup`, usunięcie pliku z runnera i wdrożenie nowej rewizji. Powód i nazwa kopii trafiają do podsumowania runu.

- **Brak danych do decyzji** (błąd API GitHuba albo brak poprzedniego commita) przerywa workflow przed zmianami w Azure.
- **Kolejka:** gdy kilka pushy czeka na swoją kolej, GitHub zostawia tylko najnowszy. Zmiana migracji lub etykieta z pominiętego pusha nie wywoła odtwarzania; trzeba uruchomić workflow ręcznie z `restore_backup`.

- **Błąd odtwarzania** zatrzymuje wdrożenie, a Staging zostaje bez aktywnej rewizji (i ewentualnie z niepełną bazą) do ponownego uruchomienia workflow. Ponowienie działa także wtedy, gdy żadna rewizja nie jest aktywna.
- **Świeżość:** przy uśpionym kontenerze produkcja nie robi kopii w dniu bez ruchu, więc najnowsza może mieć kilka dni.
- **Dostęp do danych:** Staging ma prawdziwe dane, w tym pracowników i obecności (status `SickLeave` to informacja o zdrowiu). Aplikacja korzysta z tej samej rejestracji Entra ID co produkcja (te same dwa konta). Dane widzą też osoby z dostępem do bazy Stagingu w Azure, a osoby mogące zmieniać `main` mogą do nich sięgnąć przez workflow.
- **Wymagania w Azure:** tożsamość OIDC workflow ma na kontenerze `backups` tylko rolę `Storage Blob Data Reader`; na serwerze SQL włączone „Allow Azure services” (runner nie dostaje uprawnień do zapory); baza Staging ma nazwę zakończoną na `-staging` (produkcyjna nie), a użytkownik z connection stringa rolę `db_owner`; aplikacja Staging ma `BlobBackup__Enabled=false`, żeby nie nadpisywać ani nie usuwać kopii produkcyjnych.
- **Sekrety environmentu `staging`:** `AZURE_BACKUP_STORAGE_ACCOUNT` (nazwa konta magazynu) i `AZURE_STAGING_SQL_CONNECTION_STRING`.
- **Zalecana praktyka:** osobna tożsamość OIDC dla Stagingu jako `AZURE_CLIENT_ID` w environmencie `staging` (sekret environmentu nadpisuje sekret repo), żeby dostęp do kopii nie trafiał do tożsamości wdrażającej produkcję.
- **Subject federated credential:** musi być identyczny z tym, który podaje log kroku „Zaloguj do Azure”; GitHub może dołączać do niego identyfikatory (`repo:<właściciel>@<id>/<repo>@<id>:environment:staging`).

## Proces pracy agentów
**Start:** lokalnie `/uni-pro-feature <opis>` (bez Issue, z bramką akceptacji przed edycją plików) albo Issue z etykietą `analyze` (komentarz z analizą), a potem `approved` (implementacja i PR). Etykiety działają tylko, gdy dodaje je osoba z prawem zapisu.

**Pipeline PR do `main`** (`ci.yml`): `reset-tested` zdejmuje etykietę `tested`; `backend` i `frontend` → `opus-review` → `qa-agent` → `qa-verify`; obok `sqlserver`, `docker` i `secret-guard`.

Agent QA działa w `qa-agent` z tokenem tylko do odczytu i `--permission-mode bypassPermissions` w jednorazowym runnerze (pliki pomocnicze w `/tmp/qa/`; job ma usługę SQL Server 2022 i `UNIPRO_TEST_SQLSERVER`, więc agent może uruchomić także testy SQL Server), a raport publikuje, bramkuje i dodaje `tested` osobny job `qa-verify`. `opus-review` i QA nie uruchamiają się dla PR z forków. Review i QA publikują po jednym komentarzu (`<!-- opus-code-review -->`, `<!-- qa-report -->`) z werdyktem PASS/FAIL dla konkretnego commita, a kolejny krok joba czyta go i przy braku PASS kończy job błędem. PASS z QA dodaje `tested`. QA bierze kryteria z sekcji `## Kryteria akceptacji` w opisie PR i z powiązanego Issue. Widoki archiwalne (starsze niż 2 miesiące) QA sprawdza na tymczasowej instancji z wolumenem: najpierw z `Orders__EditableMonthsBack=100` dodaje dane w starym miesiącu, potem uruchamia ją ponownie z domyślną wartością. W CI na Linuksie wystarczą Chromium i Firefox (brak Edge nie jest błędem, Edge sprawdza się lokalnie na Windows). Statusy pozostałych checków CI są poza zakresem QA.

**Ochrona przed wyciekiem** (repozytorium jest publiczne):
- `secret-guard` skanuje linie dodane w PR względem `main`: adresy usług Azure z konkretną nazwą, fragmenty connection stringów i kluczy z wartością oraz adresy e-mail spoza `example.com` i `users.noreply.github.com`. Placeholder w nawiasach ostrych przechodzi. W logu jest tylko plik i linia, bez wartości.
- `opus-review` traktuje każdy wyciek (także nazwy zasobów, GUID-y z Entra ID i dane z produkcji) jako `[BLOCKER]`.
- Skan nie cofa publikacji: wypchnięty sekret trzeba zmienić. `secret-guard` jest wymaganym checkiem na `main`.

**Poprawki (Wariant A):** CI niczego nie poprawia i nie pushuje; poprawka to kolejny commit agenta sesji, która otworzyła PR, na tej samej gałęzi, i uruchamia pipeline od nowa. Sesja po otwarciu PR czeka na koniec przebiegu i czyta komentarze review i QA, także przy zielonym wyniku.

**Uwagi `[NIT]`:** nie czerwienią pipeline'u, ale każdy PR ma jedną rundę poprawek. Sesja próbuje poprawić uwagi z pierwszego przebiegu, w którym się pojawiły, i dopisuje w opisie PR sekcję `## Uwagi NIT` (poprawione albo pominięte z powodem). Ta sekcja jest znacznikiem wykorzystanej rundy: późniejsze `[NIT]` nie są poprawiane, więc nie ma pętli. Komentarz `opus-review` pokazuje, czy runda czekała w chwili startu przebiegu (sama edycja opisu PR nie uruchamia pipeline'u, więc po pominięciu wszystkich uwag komentarz zostaje nieaktualny do następnego pusha), a reviewer nie powtarza uwag opisanych jako pominięte. QA oznacza `[NIT]` uwagi, które nie łamią kryteriów. Świadomie bez joba pushującego na gałąź (uprawnienia, osobny token i koszt w publicznym repozytorium). Ograniczenie: PR bez otwartej sesji (np. po `approved`) nie dostanie rundy sam; trzeba poprosić sesję o poprawienie uwag.

**Ograniczenia:** review i QA działają tylko dla PR właściciela i współpracowników, więc PR otwarty przez `claude[bot]` (etykieta `approved`, `@claude`) je pomija. Wymagane checki w branch protection: `backend`, `frontend`, `migration-guard`, `sqlserver`, `secret-guard`, `qa-verify`. GitHub uznaje pominięty job za zaliczony, więc czerwony `opus-review` (który pomija `qa-agent` i `qa-verify`) sam nie blokuje merge: sprawdź go przed scaleniem.

## Widoki frontendu
Frontend używa proxy `frontend/proxy.conf.json` do `http://localhost:5241` (w Dockerze jest serwowany przez backend). Interfejs jest w całości po polsku, daty w formacie `dd.MM.yyyy` (locale `pl-PL`).

| Trasa | Widok |
|---|---|
| `/` | przekierowanie na `/produkcja` |
| `/produkcja` | Zbiorcza tabela produkcji (`pages/production-table`, legenda stale widoczna w `pages/production-legend`) |
| `/cnc` | Tabela detali CNC (`pages/cnc-table`, legenda stale widoczna w `pages/cnc-legend`) |
| `/slowniki` | Panel słowników (`pages/dictionaries-admin`), pięć zakładek: **Przypisania** (typ → wszystkie części, także spoza CNC, jako checkboxy, licznik „Wybrano X z Y”, „Zapisz przypisania”; dotyczy nowych zamówień, istniejące się nie zmieniają), **Części CNC** (kod, nazwa, kolejność, bez kolumny i pola „CNC”), **Typy wentylatorów**, **Materiały** (dodawanie, edycja w wierszu, usuwanie z potwierdzeniem; błędy 400/409 z serwera pokazywane po polsku) oraz **Etapy produkcji** (tylko odczyt). Po każdym udanym zapisie `DictionariesService.reload()` odświeża współdzielony cache słowników (`current`), więc pozostałe widoki widzą zmiany po wejściu na nie |
| `/obecnosc` | Lista obecności (`pages/attendance`), **układ pionowy**: wiersze to dni miesiąca (numer + skrót dnia), a każdy pracownik ma trzy kolumny `Od`, `Do`, `Podpis` (bez kolumny `Status`), więc tabela rośnie w prawo wraz z liczbą pracowników (sticky kolumna dni i nagłówki). Obecność pokazuje godziny w `Od` i `Do`; nieabsencje (`U`, `L4`, `N`, `NU`) to wyraźna, obramowana i kolorowa etykieta scalona nad `Od`+`Do` (`colspan="2"`); brak wpisu to puste komórki. Kliknięcie w `Od`, `Do` lub scaloną komórkę otwiera popover. Weekendy i **polskie święta ustawowe** (`shared/polish-holidays.ts`: stałe oraz Wielkanoc, Poniedziałek Wielkanocny, Zielone Świątki, Boże Ciało liczone dla dowolnego roku, w tym Wigilia 24.12) są szare (`#e2e5ea` na ekranie, `#d8dce2` na wydruku, z `print-color-adjust: exact`), a na ekranie kolumna dnia ma tooltip `title` z nazwą święta. Wiersz `Razem` pod dniami (`Dni`, `Godz.` np. `169,5 h`, `Urlop`, `L4`). Wybór miesiąca (`‹ ›` i listy miesiąca oraz roku `shared/month-select.ts`, domyślnie bieżący; zastąpiły `input type="month"`, którego Firefox nie obsługuje; ten sam komponent jest w filtrach tabel Produkcja i CNC, gdzie blokuje miesiące późniejsze niż bieżący). Popover: `Od`/`Do` to pary list rozwijanych (godzina 00–23, minuty co 5), które zamykają się same po wyborze i działają tak samo w Chrome i Firefoksie; domyślnie 07:00–15:00; po zmianie godzin przycisk `Obecny (8 h)` zmienia się w `Zatwierdź (9 h)` (wraca, gdy godziny wrócą do zapisanych); tylko do odczytu `Czas pracy` (np. `8 h`, `8,5 h`; brak ręcznego pola „Godziny”), uwagi, statusy i `Wyczyść`; zły zakres jest blokowany po polsku. `+ Pracownik` otwiera panel pracowników: kolumna `Kolejność` ze strzałkami `↑`/`↓` przesuwa pracownika (zapis przez `PUT /api/employees/order`, kolejność widać od razu w kolumnach listy i na wydruku), nowy pracownik trafia na koniec. **Druk** (A4 pionowo, `@page` z `margin: 0` wstrzykiwany do `<head>` tylko, gdy strona jest otwarta, a dawny margines 7 mm to wypełnienie kontenera `main`, patrz „Druk bez nagłówków przeglądarki”; tytuł na każdym arkuszu): arkusz po **4 pracowników** (kolumny dnia 12 mm i `Od`/`Do` 12 mm, `Podpis` 20 mm, razem 188 mm, wiersze 7 mm, nazwisko w nagłówku 10,5 pt pogrubione, 31 dni i `Razem` na jednej stronie). Przełącznik **„Drukuj dla pracowników”**: dni obecności drukują się jako puste pola `Od`/`Do`/`Podpis`, widoczne zostają wpisy `L4`/`U`/`N`/`NU`, a wiersz `Razem` jest ukryty; bez przełącznika (wersja biurowa) wszystko jest wydrukowane razem z `Razem`. W miesiącach starszych niż 2 miesiące widać żółty pasek „Widok archiwalny (tylko do odczytu) — edycja jest zablokowana dla miesięcy starszych niż 2 miesiące.”, komórki są wyłączone i popover się nie otwiera. Sprawdzone w Edge (emulacja `print` i wydruk do PDF: A4 pionowo, 5 pracowników daje 2 strony). **Firefox:** CSS jest standardowy (bez rozwiązań tylko dla Chromium), wydruk sprawdzony w trybie headless; popover i pozostała obsługa na ekranie nie były testowane ręcznie. Przycisk `Wynagrodzenia` (obok `+ Pracownik`) otwiera duże okno (`attendance-payroll`) dla wybranego miesiąca: `Pracownik`, `Godziny pracy`, `Stawka/h`, `Premia/h`, `Podstawa`, `Premia`, `L4 (80%)`, `Suma`, wiersz `Razem do wypłaty`, kwoty w `pl-PL`; pod tabelą obecności nie ma już kwot. `Edytuj` przy pracowniku otwiera nad nim okienko stawek (`attendance-rates`, data domyślnie 1. dzień oglądanego miesiąca), a po powrocie kwoty są przeliczone; `Escape` zamyka najpierw okienko stawek. Istniejący wpis można tam poprawić (`Edytuj` przy wpisie, `Zapisz zmiany`) lub usunąć; premia w formularzu domyślnie 2,00. Panel „Pracownicy” nie ma stawek. `Edytuj` i `Usuń` są ukryte dla wpisów z zablokowanych miesięcy. Datę `Od dnia` wybiera się z list dzień/miesiąc/rok (`shared/date-select.ts`), bez `input type="date"`. Oba okna są ukryte w druku. W weekend i święto okienko dnia ma tylko `Obecny` (godziny pracy), `Wyczyść` dla istniejącego wpisu i informację, dlaczego |

**Druk bez nagłówków przeglądarki (wszystkie widoki):** globalny `@page` ma `margin: 0` oraz `content: none` dla `@top-left`, `@top-right`, `@bottom-left` i `@bottom-right`, więc przeglądarka nie ma miejsca na tytuł karty, adres, numer strony i datę (Edge i Firefox). Dawny margines 7 mm jest wypełnieniem kontenera `main` (`app.css`, `@media print`) z `box-decoration-break: clone`, więc powtarza się na każdej wydrukowanej stronie. Test w Edge: eksport PDF z włączonym nagłówkiem i stopką nie pokazuje żadnych napisów w rogach. Firefox nie rysuje nagłówka ani stopki w eksporcie bez okna (Marionette), więc tam opiera się to na `margin: 0` (Firefox w tym przypadku nie ma gdzie ich umieścić); układ stron sprawdzony w obu przeglądarkach.

**Layout (`app.ts`):** górny pasek `#1B2A8F` z logo UNI-PRO (`frontend/public/logo.png`, serwowane jako `/logo.png`), zakładki `Produkcja`, `Detale CNC`, `Słowniki`, `Obecność` (czcionka 600, aktywna 700) i kropka statusu API (`/api/health`, sprawdzana przy starcie i po powrocie na kartę: zielona, żółta gdy baza niedostępna, czerwona gdy API nie odpowiada, tooltip z opisem).

**Środowisko i wersja** (`AppInfoService`, jedno `GET /api/app-info` na załadowanie strony; przy błędzie nie ma banera, stopki ani prefiksu):
- **Staging:** nad paskiem bursztynowy baner „STAGING – środowisko testowe” z ciemnym tekstem, a pasek nawigacji ma bursztynową dolną krawędź.
- **Stopka** (wszystkie środowiska): jedna wyciszona linia, na produkcji `<wersja> · <commit>`, na Stagingu i lokalnie `STAGING|LOCAL · <wersja> · <commit>`.
- **Tytuł karty** (`shared/environment-title-strategy.ts`): prefiks `[STAGING] ` lub `[LOCAL] ` na każdej trasie, na produkcji bez prefiksu.
- **Wysokość i druk:** `app-root` to kolumna flex na wysokość okna (baner, pasek, `main`, stopka). Przewija się `main`, a nie okno; strony z `.page` wypełniają `main` (minimum `24rem`), więc tabele przewijają się w środku, a legenda zostaje na dole. W `@media print` układ wraca do zwykłego przepływu blokowego, a baner i stopka są ukryte.

**Karta przeglądarki:** tytuł domyślny „UNI-PRO – system produkcji”, tytuły tras w formie „Produkcja – UNI-PRO” (`app.routes.ts`), `lang="pl"`, `theme-color` `#1B2A8F`. Ikony w `frontend/public/`: `favicon.ico`, `favicon.png`, `apple-touch-icon.png` (napis „UNI” nad „PRO” w dwóch wierszach, granat `#313280` na żółtym `#FFED00`, kolory z logo; do zastąpienia, jeśli powstanie oficjalna ikona kwadratowa). Adresy ikon w `index.html` mają `?v=2`, bo przeglądarki trzymają favicony w cache bardzo długo: po zmianie ikon podbij numer wersji.

**Zbiorcza tabela produkcji:**
- Filtry: miesiąc (domyślnie bieżący), typ wentylatora, wyszukiwarka (debounce 300 ms), „Ukryj gotowe (GOT)”; przyciski „+ Nowe zamówienie” i „Drukuj”. Lista miesiąca jest pobierana raz (zmiana miesiąca ładuje ją ponownie), a filtry tylko ukrywają wiersze na ekranie (klasa `filtered-out`: `display: none`), dzięki czemu **wydruk zawsze zawiera pełną tabelę wybranego miesiąca** bez względu na filtry (w `/cnc` także wszystkie 28 kolumn części), a po zamknięciu okna drukowania filtry na ekranie zostają. Jedyną opcją druku pozostaje „Drukuj rozwinięte sztuki”. **Miesiące starsze niż 2 miesiące są tylko do odczytu** (żółty pasek „Widok archiwalny (tylko do odczytu) — …”, brak `+ Nowe zamówienie`, `Edytuj`, `Usuń` i przycisków wysyłki, wyłączone komórki statusów i sztuk).
- Obie tabele (`/produkcja` i `/cnc`) są per miesiąc i przenoszą nieskończone zamówienia z wcześniejszych miesięcy (`includeCarryOver=true`): zamówienie zostaje w tabelach kolejnych miesięcy, dopóki nie zostanie **zapłacone** (`PaidAt`; zamówienie „Wysłane” też je ma): zapłacone lub wysłane w miesiącu M jest widoczne w M, a w następnym przestaje się pojawiać. Samo `GOT = Done` i „Do wysyłki” nie kończą przenoszenia. Numer LP zamówienia jest pamiętany osobno dla każdego miesiąca (tabela `OrderNumberHistory`: `OrderId`, `Month`, `Number`, unikalna para): przeliczenie LP przy przeniesieniu zapisuje tam dotychczasowy numer, a `GET /api/orders?month=` zwraca numer obowiązujący w żądanym miesiącu i sortuje po nim, więc tabela wcześniejszego miesiąca zachowuje swoje numery. Przeniesione zamówienia mają znaczek `↪ <miesiąc>` (tooltip: miesiąc produkcji; na wydruku go nie ma).
- **`LP` to zapisany numer zamówienia** (`orderNumber`): zmienia się tylko przy przeniesieniu na kolejny miesiąc (rollover, patrz sekcja API), a nowe zamówienia dostają `max + 1` niezależnie od terminu. Dodawanie, edycja, przywracanie i rollover idą w jednej transakcji z blokadą numeracji (`NumberingLock`: `BEGIN IMMEDIATE` w SQLite, `sp_getapplock` w SQL Server), więc równoczesne żądania nie dostają tego samego numeru. LP podany jawnie w API (import) nie jest sprawdzany pod kątem powtórzeń. Tabela jest sortowana po LP i jest taka sama w `/produkcja` i `/cnc`. Tabela przyszłego miesiąca jest niedostępna: pole miesiąca ma `max` równe bieżącemu miesiącowi, a API zwraca 400.
- Szerokości na ekranie: `LP` 2,5 rem, `Firma` 6 rem (czcionka większa, pogrubiona), kolumny statusów wąskie (komórka 1,7 rem), kolumna `Sil` (`.col-motor`) dwa razy szersza (5,5 rem), żeby `motorNote` mieścił się obok ikony, `Akcje` stałe 11 rem; wiersze wyższe (wypełnienie komórek 0,55 rem w pionie), nagłówki kolumn 1,05 rem, a tekst komórek (model, firma, `Termin`, `motorNote`) 1 rem, przy czym model, firma i `Termin` są pogrubione (600), a `motorNote` 700; wspólne reguły obu tabel są w `styles.css` pod klasą `data-table`. Nadmiar szerokości zajmuje kolumna `Typ / Model / Usługa`: jej szerokość to zmienna CSS `--model-w: clamp(19rem, calc(100vw - 55rem), 60rem)`, używana też w przesunięciach `left` kolejnych kolumn `sticky`. Nazwa modelu i firmy, która się nie mieści, zawija się do kolejnego wiersza zamiast być ucinana. Na wydruku kolumny statusów mają 9 mm, `Sil` 18 mm, `Termin` 12 mm, a model zajmuje resztę szerokości.
- Kolumny: `LP`, `Typ / Model / Usługa`, `Firma`, `#`, `Termin` (dzień i miesiąc `dd.MM`, pełna data w tooltipie), etapy ze słownika `productionStages` (tooltip z pełną nazwą), akcje (zależne od stanu zamówienia, patrz niżej). Przy etapie `Sil` widoczna `motorNote`. Przy modelu mały znaczek materiału (`304`, `316`, tooltip z pełną nazwą), dla stali czarnej bez znaczka.
- Kliknięcie komórki etapu zmienia status cyklicznie (`Todo` → `InProgress` → `Done` → `NotApplicable`), zapisuje przez `PATCH`, a przy błędzie cofa zmianę i pokazuje komunikat.
- Wyróżnienie wiersza: `isUrgent` albo termin minął i etap `GOT` nie jest `Done`. Czerwony `Termin` jest osobną regułą (`isLate` w `shared/order-alert.ts`, klasa `late`, także w `/cnc`): termin minął i zamówienie nie jest „Zapłacone” ani „Wysłane”, niezależnie od `GOT`, części CNC i pilności. Nagłówek i kolumny `LP`, `Typ / Model / Usługa`, `Firma`, `#` i `Termin` są `sticky` (tak samo w `/cnc`; separator 2 px po `Termin`).
- **Legenda stale widoczna na dole** (`pages/production-legend`, bez przycisku i bez okna): cztery ikony statusów (`Todo`, `InProgress` = „W trakcie”, `Done`, `NotApplicable`) oraz wszystkie etapy ze słownika `productionStages` (skrót i pełna nazwa). Układ strony wypełnia okno: tabela przewija się wewnątrz, legenda zostaje na dole; w druku jest ukryta.
- Modal zamówienia (`pages/order-form-modal`): dodawanie i edycja zamówienia (w tym wybór materiału, domyślnie stal czarna). **LP nie jest polem formularza:** w tabeli to zapisany numer zamówienia (formularz pokazuje nadany numer tylko do odczytu albo „nadawane automatycznie”). **Miesiąc produkcji też nie jest polem:** to miesiąc wybrany nad tabelą (przy edycji miesiąc zamówienia), pokazany w nagłówku formularza. **Termin to dzień i miesiąc** (pole liczbowe + lista miesięcy, domyślnie miesiąc tabeli); rok jest dopisywany z miesiąca produkcji, a miesiąc wcześniejszy niż miesiąc produkcji oznacza następny rok (np. tabela grudzień 2026, termin 15 stycznia daje 2027-01-15; formularz podpowiada rok). Nieistniejący dzień (np. 31 listopada) jest odrzucany, a przy edycji bez zmiany dnia i miesiąca zachowywana jest oryginalna data. Walidacja po stronie klienta i komunikaty `400` z backendu pokazywane przy polach; usunięcie wymaga potwierdzenia i jest soft delete. Usunięty typ lub materiał edytowanego zamówienia widać jako nieaktywną opcję „… (usunięty)”.
- Druk (`@media print`): ukryte menu, filtry, akcje i legenda, **A4 pionowo** (inaczej niż `/cnc`, więc wydruk od razu się wyróżnia, a model nie ma nienaturalnie szerokiej kolumny; `shared/print-page.ts` wstrzykuje `@page { size: A4 portrait; margin: 0 }` do `<head>`, gdy strona jest otwarta, tak samo jak `/obecnosc`; margines 7 mm to wypełnienie `main`), `table-layout: fixed`, tekst tabeli 8 pt, nagłówki kolumn 9 pt pogrubione, nazwa modelu 9 pt pogrubiona, firma, `Termin` i `motorNote` 8,5 pt pogrubione, wiersze minimum 8 mm (wykorzystują wysokość kartki); kolumny `Sil` 20 mm, `Termin` 13 mm, firma 20 mm, model ok. 69 mm (długie nazwy zawijają się do dwóch linii); **wydruk jest zawsze dopełniony pustymi, nieuzupełnionymi wierszami do 30** (`shared/print-rows.ts`, wiersze `tr.print-filler` ukryte na ekranie, widoczne tylko w druku, z tymi samymi kolumnami i wysokością co wiersze danych; nie dodają się, gdy zamówień jest co najmniej 30); 31 zamówień (także z długimi nazwami) mieści się na jednej stronie (po rozwinięciu sztuk tabela przechodzi na drugą stronę z powtórzonym nagłówkiem), pełna tabela mimo aktywnych filtrów, tytuł „Zbiorcza tabela produkcji – <miesiąc>”. Sprawdzone wydrukiem do PDF w Edge.

**Akcje w wierszu `/produkcja`, podświetlenie i wysyłka:**
- Wiersz z `GOT = Done` jest podświetlony na zielono. Kolumna akcji zależy od stanu: zamówienie w produkcji ma `Edytuj` i `Usuń`; po `GOT = Done` oba te przyciski zastępuje kolejny krok **„Do wysyłki”**, potem **„Zapłacone”**, potem **„Wysłane”** (tylko jeden przycisk naraz, w tej kolejności), a obok jest `Cofnij` (cofa ostatni krok). Stan wysyłki jest pokazany znaczkiem przy modelu („Do wysyłki”, „Zapłacone”, „Wysłane”); wysłane zamówienie ma wyciszony tekst. Gdy zamówienie jest w trakcie wysyłki, komórki statusów (także w `/cnc` i w sztukach) są zablokowane.
- **`Usuń` jest ukryty**, gdy cokolwiek jest już gotowe (zielony check w etapach, częściach CNC lub sztukach), gdy zamówienie jest w trakcie wysyłki albo przeszło z poprzedniego miesiąca (`canDelete` z API, a w interfejsie także znaczek `↪`). Usunięcie nadal wymaga potwierdzenia w oknie; komunikat 409 z serwera jest pokazywany w banerze.
- **Usunięte zamówienia:** przycisk „Usunięte” w pasku akcji `/produkcja` otwiera okno z listą usuniętych zamówień (LP, model, firma, miesiąc, data usunięcia) i przyciskiem „Przywróć” (`pages/removed-orders`); po przywróceniu tabela się odświeża i pojawia się komunikat. Zaraz po usunięciu zamówienia nad tabelą widać komunikat z opcją „Cofnij usunięcie” (do zamknięcia komunikatu lub kolejnego usunięcia).
- Pod względem danych: `shared/order-shipping.ts` (kolejność kroków i reguły przycisków).

**Tabela detali CNC (`/cnc`):**
- **Zielony wiersz** (`isCncDone` w `shared/order-units.ts`, klasa `ready`): każda część o statusie innym niż `NotApplicable` jest `Done` (przy `quantity > 1` sprawdzana jest każda sztuka `1..quantity`), także gdy takich części nie ma. Liczą się części z zamówienia (także spoza CNC według `IsCnc`, bo mają kolumny w tabeli), nie przypisania domyślne; `GOT` nie ma znaczenia. Zielony wiersz nie ma różowego tła ani podpowiedzi alertu. Podwiersze sztuk nie są barwione. `/produkcja` barwi na zielono według `GOT = Done`.
- **Tła wierszy tylko na ekranie:** reguła `.data-table tr.ready td` jest w `@media screen`, a w druku obu tabel nie ma reguł barwiących wiersze (`styles.css`), więc wydruk ma białe komórki wierszy. Nagłówek obu tabel (`.data-table thead th`, w `/cnc` także wiersz stref) ma w druku tło `#d9d9d9` z `print-color-adjust: exact`, więc drukuje się też bez grafik tła. Ikona statusu dziedziczy klasę `.Done` / `.InProgress` ze `status-cell.css`, więc jej tło jest w druku wyłączone (`.cell app-status-icon`).
- Kolumny części są w 3 strefach (`Wspólne`, `WP / inne`, `WPM`), liczonych w `shared/cnc-columns.ts` (`cncZoneResolver`) z przypisań domyślnych do typów `WP` i `WPM`; w strefie obowiązuje `displayOrder`. Nagłówek ma dwa przyklejone wiersze (strefy i kody), strefy dzielą separatory. Nadnagłówek na ekranie obejmuje kolumny widoczne po filtrze, w druku wszystkie. Szerokości kolumn w druku ustawia `<colgroup>` (przy `table-layout: fixed` pierwszy wiersz ma scalone komórki). Bez zmian w backendzie i bazie.
- Filtry identyczne jak w `/produkcja` (wspólny `shared/order-filter-bar` i `shared/order-filter-state`); przycisk „Drukuj”.
- Kolumny bazowe (sticky): `LP`, `Model / Usługa` (ze znaczkiem materiału `304`/`316`), `Firma`, a dalej `#` i `Termin` (`dd.MM`). Nie ma kolumny `Typ`, bo wynika z nazwy modelu.
- Pośredni status części nazywa się „Przygotowane do wycięcia” (w bazie nadal `InProgress`); etapy produkcji zostają przy „W trakcie” (`kind` w `StatusCell`, `shared/status.ts`).
- **Każda część ma własną kolumnę**, bez grupowania i bez slashy w nagłówkach (`shared/cnc-columns.ts`). Dla `Wszystkie` to wszystkie 28 części wg `displayOrder`. Po wybraniu typu z przypisanymi częściami w słowniku (`FanTypeParts`) widać tylko jego części, a typ bez przypisań pokazuje wszystkie. Dotyczy to też `WT`: gdy dostanie przypisania w słowniku (nowa migracja z seedem), tabela pokaże tylko jego części, bez zmian w kodzie widoku. Części niedotyczące typu zamówienia mają status „Nie dotyczy”.
- Tooltipy: nagłówek i komórka pokazują kod i pełną nazwę części (`S – Spirala`, bez dopisku „(CNC)”), komórka dodatkowo status.
- Kliknięcie komórki zmienia status cyklicznie i zapisuje przez `PATCH /api/orders/{id}/cutting-parts/{cuttingPartId}`, przy błędzie cofa zmianę i pokazuje komunikat. Wiersze pilne i po terminie są wyróżnione (`shared/order-alert.ts`).
- **Legenda stale widoczna na dole** (`pages/cnc-legend`, bez przycisku i bez okna): cztery ikony statusów oraz wszystkie części ze słownika (skrót, pełna nazwa, w podpowiedzi typy domyślne). Układ strony wypełnia okno: tabela przewija się wewnątrz, a legenda zostaje na dole.
- Druk (`/cnc` i `/produkcja`): bez znaczka spadku `↪`, bez znaczka typu wentylatora (wynika z nazwy modelu), ze znaczkiem stanu wysyłki („Do wysyłki”, „Zapłacone”, „Wysłane” w ramce), węższa kolumna `Firma` z większą czcionką, dłuższe nazwy modeli zawijają się do drugiego wiersza.
- Druk: A4 poziomo, wszystkie 28 kolumn części drukuje się zawsze, także przy filtrze typu na ekranie, i mieści się na jednej stronie (`table-layout: fixed`, 6 pt, tekst 8 pt, nagłówki podstawowych kolumn 9 pt, nagłówki części 7 pt pogrubione, nazwa modelu 9 pt pogrubiona, firma i `Termin` 8,5 pt pogrubione, wiersze minimum 5,6 mm, kolumna `LP` 5 mm, kolumny części po 6,5 mm, `Termin` 12 mm, model zajmuje resztę szerokości, margines 7 mm jako wypełnienie `main`), legenda nie jest drukowana, wydruk jest dopełniany pustymi wierszami do 30 (tak samo jak w tabeli produkcji), 31 zamówień mieści się na jednej stronie, tytuł „Zbiorcza tabela produkcji wentylatorów – detale CNC – <miesiąc>”. Wygląd wydruku sprawdzony w Edge z emulacją mediów `print`.

**Sztuki zamówienia w `/produkcja` i `/cnc` (zamówienia z `quantity > 1`):**
- W kolumnie `#` jest przycisk `▸`/`▾` (tylko dla `quantity > 1`; kolumna `#` ma 4,25 rem, `Termin` przesunięty odpowiednio w obu tabelach). Rozwinięcie pokazuje `quantity` podwierszy „Sztuka N z M” (wcięte, jasne tło, te same przyklejone kolumny) z klikalnymi `app-status-cell` dla każdego etapu (`/produkcja`) lub części (`/cnc`). Przycisk „Rozwiń wszystkie sztuki”/„Zwiń wszystkie sztuki” w pasku akcji działa dla wszystkich widocznych zamówień wielosztukowych. Stan rozwinięcia trzyma `shared/unit-expansion.ts` (po przeładowaniu strony wszystko jest zwinięte).
- Klik w wierszu głównym działa jak dotąd i ustawia status wszystkich sztuk. Klik w sztukę wysyła `PATCH /api/orders/{id}/units/{unitNumber}/stages|cutting-parts/...`; wiersz główny i licznik przelicza się od razu po stronie klienta tą samą regułą co backend (`shared/order-units.ts`), a po odpowiedzi serwera przyjmowany jest jego `main`. Błąd cofa zmianę zamówienia do stanu sprzed kliknięcia i pokazuje baner (np. „…dla sztuki 3”).
- Przy komórce wiersza głównego pojawia się licznik `5/12` (`doneCount/quantity`), gdy wykonano część, ale nie wszystkie sztuki (tooltip „Gotowe 5 z 12 sztuk”).
- Druk: podwiersze sztuk są zawsze w DOM dla zamówień z `Quantity > 1`; na ekranie zwinięte mają klasę `collapsed` (`display: none`, reguła globalna w `styles.css`). Przycisk rozwijania nie jest drukowany. Pole „Drukuj rozwinięte sztuki” (domyślnie odznaczone, obok „Drukuj”) włącza klasę `print-units` na stronie, a wtedy w druku są sztuki wszystkich zamówień wielosztukowych, niezależnie od rozwinięcia na ekranie; bez zaznaczenia drukują się tylko wiersze główne. Sprawdzone w Edge z emulacją `print` i wydrukiem do PDF (bez opcji 1 strona, z opcją 2 strony dla danych demonstracyjnych).

- Usunięcie zamówienia w `/produkcja` używa wspólnego `shared/confirm-dialog`.

**Ikony statusów:** `shared/status-icon` rysuje SVG, każdy status ma inny kształt i kolor: `Todo` pusty szary okrąg, `InProgress` bursztynowy półwypełniony okrąg, `Done` zielony okrąg ze znacznikiem wyboru, `NotApplicable` spokojna jasnoszara kreska. Kształty różnią się, więc statusy są czytelne także na wydruku czarno-białym. Te same ikony są w tabelach, w legendzie i w druku.

**Wspólne elementy:** `shared/status-cell` (przycisk z ikoną statusu, opcjonalny tooltip z opisem części), `shared/status-icon`, `shared/status.ts` (cykl i polskie etykiety), `shared/order-alert.ts` (wyróżnianie wierszy), `shared/order-filter-bar` i `shared/order-filter-state` (filtry miesiąc, typ, szukaj, ukryj gotowe, zarchiwizowane), `shared/cnc-columns.ts` (kolumny i dobór części CNC), przyciski i baner błędu (`.error-banner`) w globalnym `styles.css`, serwisy `DictionariesService` (cache `GET /api/dictionaries`), `OrdersService`, `HealthService`, modele w `models/api.models.ts`.

## Uruchamianie lokalnie
- Skille Claude Code: `/uni-pro-start` uruchamia lokalny sandbox w Dockerze, weryfikuje go i podaje link; `/uni-pro-stop` zatrzymuje kontener i serwery dev (testowa baza w `./data` zostaje, można ją usunąć).
- Docker: `docker compose up --build`, potem `http://localhost:8080`; zatrzymanie `docker compose down`. Testowa baza w `./data`; usunięcie katalogu daje czystą bazę.
- Backend (dev): `dotnet run --project backend --urls http://localhost:5241`
- Frontend (dev): `cd frontend; npm start`
- Uwaga: na Windows ze Smart App Control backend lokalnie nie wystartuje (blokada bibliotek, także z `UseAppHost=false`); wtedy użyj Dockera.
- Build i testy: `dotnet build`, `dotnet test`, `cd frontend; npm run build; npx ng test --watch=false`
- Testy backendu bez blokady Smart App Control: w kontenerze `mcr.microsoft.com/dotnet/sdk:10.0` na kopii repo (bez `bin/` i `obj/`), np. `dotnet test` po skopiowaniu źródeł do katalogu wewnątrz kontenera.

## Import zamówień z pliku
Idempotentny import zamówień z pliku JSON (pola `productionMonth` i `orders`). Skrypt `scripts/import/import-orders.mjs` (Node 22, bez zależności) działa przez API uruchomionej aplikacji; adres i plik trzeba podać jawnie. Pliki z prawdziwymi zamówieniami trzymaj poza repozytorium, bo jest publiczne.

```powershell
node scripts/import/import-orders.mjs http://localhost:8080 <plik-zamowien.json>
```

- Mapuje kody typu, materiału, etapów i części na aktualne `id` ze słowników (`GET /api/dictionaries`). Części rozdzielone na boki (np. `Pb`, `PBS`) dostają ten sam status na `Pb1`/`Pb2`, `PBS1`/`PBS2`.
- Idempotencja: zamówienie o tym samym modelu, firmie i terminie, które już istnieje w danym miesiącu (`GET /api/orders?month=...`), jest pomijane (z uwzględnieniem powtórzeń), więc ponowne uruchomienie niczego nie duplikuje, także po przeniesieniu LP na kolejny miesiąc. Import do miesiąca z przeszłości nie uruchamia rolloveru; `orderNumber` z pliku staje się LP, a przeniesienie zmienia go dopiero przy pierwszym dostępie do kolejnego miesiąca. Zamówienie, którego import przerwał błąd, zostaje utworzone częściowo i przy ponownym uruchomieniu jest pomijane.
- Kolejność: `POST /api/orders` (z zachowaniem `LP`), potem `PATCH` etapów i części (tylko gdy status różni się od początkowego; przy `quantity > 1` ustawia też wszystkie sztuki).
- Uwagi „Wysłane” i „Zapłacone” z pliku nie trafiają do pola uwag, tylko ustawiają stan wysyłki zamówienia (`Do wysyłki` → `Zapłacone` → `Wysłane`). Daty tych kroków to moment importu: jeśli import odbywa się w innym miesiącu niż dane, takie zamówienia trafią do tabeli bieżącego miesiąca jako zapłacone w nim; wtedy daty trzeba poprawić w bazie.
- Na końcu skrypt wypisuje podsumowanie (dodane, pominięte, błędy); przy błędach kończy się kodem 1.

## Status modułów
| Moduł | Status |
|---|---|
| Szkielet monorepo, `/api/health`, CI | gotowe |
| Specyfikacja wymagań (`docs/REQUIREMENTS.md`) | gotowe |
| Docker (obraz multi-stage, compose, smoke test w CI) | gotowe |
| Słowniki + seed + API odczytu (RF-1, RNF-1) | gotowe |
| Zamówienia: model, CRUD, generowanie etapów i części (RF-2, RF-3; API) | gotowe |
| Zbiorcza tabela produkcji, lista i formularz zamówień w UI, layout z nawigacją (RF-3, RF-4, RNF-2) | gotowe |
| Tabela detali CNC z legendą i drukiem (RF-5, RNF-2) | gotowe |
| Panel słowników w UI i edycja słowników przez API (RF-6) | gotowe |
| Dopracowanie `/produkcja`: legenda, sticky `#` i `Termin`, wydruk A4 (RF-4, RF-5, RNF-2) | gotowe |
| Sztuki zamówienia `Quantity > 1`: backend i API (RF-2, RF-3) | gotowe |
| Sztuki zamówienia `Quantity > 1`: UI podwierszy i druk (RF-2, RF-4, RF-5) | gotowe |
| Pb i PBS jako dwa boki (`Pb1`/`Pb2`, `PBS1`/`PBS2`), przypisania wszystkich części w `/slowniki` (RF-1, RF-5, RF-6) | gotowe |
| Lista obecności: pracownicy, wpisy dnia, widok miesięczny z podsumowaniem i wydrukiem (RF-7, RNF-2) | gotowe |
| Lista obecności pionowa: grupa kolumn na pracownika, godziny `Od`/`Do`, podpis, druk do ręcznego wypełnienia (RF-7, RNF-2) | gotowe |
| Lista obecności – poprawki: godziny wyłącznie z `Od`/`Do` (domyślnie 07:00–15:00, liczone na serwerze), 3 kolumny, scalone nieobecności, druk A4 pionowo po 4 pracowników, „Drukuj dla pracowników”, polskie święta (RF-7, RNF-2) | gotowe |
| Druk zawsze pełnej tabeli miesiąca mimo filtrów, szersza kolumna `Sil`, większe nagłówki i nazwy modeli w `/produkcja` i `/cnc` (RF-4, RF-5, RNF-2) | gotowe |
| Usunięcie oznaczenia CNC ze słownika, legendy i tooltipów (RF-5, RF-6) | gotowe |
| Miesiąc przy statusie wysyłki (`PATCH /shipping`) i blokada edycji tabel starszych niż 2 miesiące w API i interfejsie (RF-4, RF-5, RF-7) | gotowe |
| Lista obecności: wybór czasu z list (zamykają się po wyborze), przycisk `Zatwierdź` po zmianie godzin, kolejność pracowników (RF-7) | gotowe |
| Lista obecności: `Urlop`, `L4` i nieobecności nie są wpisywane ani liczone w weekendy i święta; `PUT` zwraca tam `400` dla statusu innego niż `Present`, a starsze takie wpisy zostają w bazie, ale są ukryte (RF-7) | gotowe |
| Materiał zamówienia (stal czarna, 304, 316) i typ `WT` wentylator transportowy (RF-1, RF-3) | gotowe |
| Poprawki tabel: LP zapisany i przeliczany przy przeniesieniu na nowy miesiąc, brak tabeli przyszłego miesiąca, szerokości kolumn, druk sztuk wszystkich zamówień (RF-3, RF-4, RF-5, RNF-2) | gotowe |
| Kopie zapasowe SQLite (dzienne i przed migracją) oraz kontrola SQL migracji w PR (RNF-4) | gotowe |
| Azure SQL jako drugi provider, kopie w Azure Blob, skrypt przeniesienia danych (RNF-6) | gotowe |
| Produkcja w Azure: Container Apps, Azure SQL, Blob, Entra ID; dane przeniesione (RNF-5, RNF-6) | gotowe |
| CD z GitHub Actions: Staging po merge do `main`, ręczny release na produkcję po digeście (RNF-5) | gotowe |
| Odtwarzanie kopii `json.gz` i warunkowe zasilanie Stagingu kopią produkcyjną (RNF-5, RNF-6) | gotowe (workflow niesprawdzony na Azure) |
| README projektu i zespół agentów: `system-analyst`, `qa-verifier` (`.claude/agents/`) | gotowe |
| Jeden pipeline PR (`CI → opus-review → qa-verify`, etykieta `tested`), skill `/uni-pro-feature` i flow Issue z etykietami `analyze` / `approved` | gotowe |
| Przygotowanie pod Azure Container Apps: health bez cyklicznego odpytywania, opcjonalny wymóg nagłówka Easy Auth, publikacja obrazu na GHCR (RNF-5) | gotowe |
| Stylowanie marki, sticky, druk (RNF-2) | planowane, realizowane wraz z widokami |

## Pomysły na później (poza obecnym planem)
- Lista części CNC dla wentylatorów transportowych `WT`: do ustawienia przez użytkownika w `/slowniki` → Przypisania (domyślnie brak, wszystkie części startują jako `NotApplicable`).
- Filtr zamówień po materiale.

## Plan podziału prac (małe, niezależne PR-y, wg `docs/REQUIREMENTS.md`)
1. (gotowe) Słowniki + seed + API odczytu.
2. (gotowe) Zamówienia: encja i CRUD, enum `ProductionTaskStatus`, automatyczne generowanie etapów i części CNC z `FanTypePart`, testy (RF-2, RF-3). UI listy zamówień (formularz, filtry) jest częścią kolejnych kroków z widokami.
3. (gotowe) Zbiorcza tabela produkcji: widok, cykliczne przełączanie statusu przez PATCH, tooltipy, wyróżnienie pilnych, modal zamówienia, druk (RF-3, RF-4, RNF-2).
4. (gotowe) Tabela detali CNC: widok generowany ze słowników, filtr WP/WPM/Wszystkie (z uwzględnieniem typu `WT`), legenda (RF-5, RNF-2).
5. (gotowe) Panel słowników w UI i edycja słowników przez API (RF-6).
6. (gotowe) Dopracowanie `/produkcja`: stała legenda na dole (4 ikony statusów + etapy ze słownika `productionStages`, ukryta w druku), `sticky` kolumny `#` i `Termin` w obu tabelach (`/produkcja` i `/cnc`), wydruk A4 poziomo spójny z `/cnc`, min. 31 wierszy na stronie (RF-4, RF-5, RNF-2).
7. (gotowe) Sztuki zamówienia (`Quantity > 1`): backend, migracja i API, status per sztuka dla etapów i części CNC, przeliczanie wiersza głównego (`Done`/`NotApplicable`/`Todo` gdy wszystkie sztuki takie same, inaczej `InProgress`) (RF-2, RF-3). UI to krok 8.
8. (gotowe) Sztuki zamówienia (`Quantity > 1`): UI rozwijanych podwierszy w `/produkcja` i `/cnc` (przycisk tylko dla `Quantity > 1`, klik w wierszu głównym ustawia wszystkie sztuki) oraz opcjonalny druk rozwiniętych sztuk, domyślnie tylko wiersze główne (RF-2, RF-4, RF-5).
9. (gotowe) Lista obecności: pracownicy (soft delete), wpisy dnia (`AttendanceEntries`), widok miesięczny `/obecnosc` ze statusami, podsumowaniem i wydrukiem A4 (RF-7, RNF-2). Liczenie: `Dni obecne` = dni ze statusem `Present`, `Godziny` = suma `hours` dni `Present` (serwer liczy je z `Od`/`Do`, domyślnie 07:00–15:00 = 8 h), urlop, L4 i nieobecności liczą dni bez godzin.
10. (gotowe) Stawki i wynagrodzenie (RF-7): historia stawek z edycją w oknie „Wynagrodzenia” pod przyciskiem na liście obecności, ukryte w druku. **Dane wrażliwe:** aplikacja nie ma ról, więc stawki i wypłaty widzi każdy z dostępem do niej; trafiają też do kopii w Blob i na Staging z kopią produkcyjną (zaakceptowane, role lub anonimizacja to osobne zadanie).
