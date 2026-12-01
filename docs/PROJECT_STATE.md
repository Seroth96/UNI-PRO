# UNI-PRO: stan projektu

Źródło prawdy o stanie projektu. Każdy PR musi aktualizować ten plik.

## Struktura folderów
```
.github/workflows/claude.yml   akcja @claude (issue, komentarze, PR)
.github/workflows/ci.yml       build i testy backendu i frontendu, smoke test obrazu Dockera
.github/CODEOWNERS             właściciel: @Seroth96
.claude/skills/uni-pro-start/  skill: uruchom aplikację w Dockerze i podaj link
.claude/skills/uni-pro-stop/   skill: zatrzymaj Dockera i serwery dev
backend/                       .NET Web API (EF Core + SQLite)
backend.Tests/                 testy xunit (WebApplicationFactory)
frontend/                      Angular (standalone, Signals)
docs/PROJECT_STATE.md          ten plik
docs/REQUIREMENTS.md           specyfikacja wymagań (RF i RNF)
CLAUDE.md                      zasady pracy
UniPro.slnx                    rozwiązanie .NET
Directory.Build.props          UseAppHost=false (bez generowania lokalnych .exe)
Dockerfile                     multi-stage: Angular, publish .NET, aspnet 10 (alpine)
docker-compose.yml             serwis unipro, port 8080, wolumen ./data
.dockerignore                  wykluczenia kontekstu budowania
```

## Endpointy API
| Metoda | Ścieżka | Opis |
|---|---|---|
| GET | `/api/health` | `{ status: "ok", database: bool }`, sprawdza dostępność bazy przez otwarcie połączenia |
| GET | `/api/dictionaries` | komplet słowników w jednym żądaniu: `fanTypes`, `cuttingParts`, `fanTypeParts`, `productionStages`, `materials`, posortowane po `DisplayOrder` |
| GET | `/api/dictionaries/fan-types` | typy wentylatorów / zleceń (`WP`, `WPM`, `WT`, `USLUGA`) |
| GET | `/api/dictionaries/materials` | materiały (`CZ` stal czarna, domyślny, `304`, `316`) |
| GET | `/api/dictionaries/cutting-parts` | części CNC; opcjonalnie `?fanTypeCode=WP` zwraca części przypisane do typu (kod bez rozróżniania wielkości liter; `WT`, `USLUGA` i nieznany kod zwracają `[]`) |
| GET | `/api/dictionaries/production-stages` | etapy główne produkcji |
| POST / PUT / DELETE | `/api/dictionaries/fan-types[/{id}]` | `{ code, name, displayOrder }`; kod zapisywany wielkimi literami i unikalny również względem usuniętych (409); DELETE to soft delete (`RemovedAt`), zawsze dozwolony, przypisania części zostają w bazie |
| POST / PUT / DELETE | `/api/dictionaries/cutting-parts[/{id}]` | `{ code, name, isCnc, displayOrder, columnGroup }`; kod unikalny również względem usuniętych (409); nowa część dostaje wiersze `NotApplicable` w istniejących zamówieniach; DELETE to soft delete, zawsze dozwolony (wiersze zamówień zostają) |
| POST / PUT / DELETE | `/api/dictionaries/materials[/{id}]` | `{ code, name, displayOrder, isDefault }`; kod unikalny również względem usuniętych (409); ustawienie `isDefault` zdejmuje flagę z poprzedniego domyślnego, zdjęcie flagi z jedynego domyślnego daje 400; DELETE to soft delete, materiał domyślny nie może być usunięty (409), używany może |
| PUT | `/api/dictionaries/fan-types/{fanTypeId}/parts` | body `{ "cuttingPartIds": [1, 2] }` zastępuje domyślne przypisania części dla typu; nie zmienia istniejących zamówień; nieznany `id` daje 400, brak typu 404 |
| GET | `/api/orders` | lista zamówień z `stages` i `cuttingParts`, sortowana po `deadline`, `productionMonth`, `orderNumber`, `id`; każde zamówienie dostaje `listNumber`, czyli numer porządkowy w pełnej liście danego miesiąca (z `includeCarryOver` razem z przeniesionymi, bez filtrów typu, firmy, szukania i `hideDone`), więc numer nie zmienia się po zawężeniu widoku (w odpowiedziach pojedynczego zamówienia jest `null`); filtry query: `month` (`RRRR-MM`), `company` (zawiera, bez rozróżniania wielkości liter), `fanTypeCode`, `search` (`modelOrService`, `company`, `motorNote`, `notes`), `hideDone` (ukrywa zamówienia z `GOT = Done`), `includeCarryOver` (domyślnie `false`; z `month` dodaje zamówienia z wcześniejszych miesięcy, których `GOT` nie jest `Done` albo zostało oznaczone jako gotowe dopiero od początku wybranego miesiąca; interfejs zawsze wysyła `true`) |
| GET | `/api/orders/{id}` | szczegóły zamówienia ze `stages` i `cuttingParts`, 404 gdy brak |
| POST | `/api/orders` | tworzy zamówienie i generuje etapy oraz części CNC, zwraca 201 z `Location`; 400 przy błędach walidacji |
| PUT | `/api/orders/{id}` | aktualizuje pola zamówienia ; przy zmianie `fanTypeId` części `Todo`/`NotApplicable` są dopasowywane do domyślnych przypisań nowego typu, a `InProgress`/`Done` zostają |
| GET | `/api/orders/removed` | lista usuniętych zamówień (`id`, `orderNumber`, `modelOrService`, `fanTypeCode`, `company`, `quantity`, `deadline`, `productionMonth`, `removedAt`), od ostatnio usuniętych |
| POST | `/api/orders/{id}/restore` | przywraca usunięte zamówienie (zachowuje `LP`, statusy, sztuki i stan wysyłki), zwraca zamówienie; 404 dla nieusuniętego lub nieznanego |
| PATCH | `/api/orders/{id}/shipping` | body `{ "status": "ReadyToShip" }`; kolejność wysyłki: `None` → `ReadyToShip` („Do wysyłki”, wymaga `GOT = Done`) → `Paid` („Zapłacone”) → `Shipped` („Wysłane”); dozwolony jest tylko krok do przodu lub o jeden krok wstecz (inaczej 409). Każdy krok zapamiętuje moment (UTC). Zwraca zamówienie |
| DELETE | `/api/orders/{id}` | 409, gdy zamówienie ma jakikolwiek etap, część CNC (także w sztukach) w statusie `Done`, jest w trakcie wysyłki albo pochodzi z poprzedniego miesiąca (`canDelete` w odpowiedzi mówi z góry, czy usunięcie jest możliwe). Poza tym soft delete: ustawia `RemovedAt`, etapy i części zostają w bazie; zamówienie znika z listy, `GET`, `PUT`, `PATCH` zwracają 404; 204 |
| PATCH | `/api/orders/{id}/stages/{stageId}` | body `{ "status": "InProgress" }`, `stageId` to `id` etapu ze słownika (`productionStages`), zwraca zaktualizowany etap (z `doneCount`); w zamówieniu wielosztukowym ustawia ten status na wszystkich sztukach |
| PATCH | `/api/orders/{id}/cutting-parts/{cuttingPartId}` | body `{ "status": "Done" }`, `cuttingPartId` to `id` części ze słownika, zwraca zaktualizowaną część (z `doneCount`); w zamówieniu wielosztukowym ustawia ten status na wszystkich sztukach |
| PATCH | `/api/orders/{id}/units/{unitNumber}/stages/{stageId}` | status jednej sztuki (`unitNumber` 1..`Quantity`); przelicza wiersz główny (`Done` gdy wszystkie sztuki `Done`, `NotApplicable` gdy wszystkie `NotApplicable`, `Todo` gdy wszystkie `Todo`, inaczej `InProgress`; dla `GOT` ustawia/czyści `CompletedAt`). Zwraca `{ unitNumber, stageId, status, main }`, gdzie `main` to przeliczony etap z `doneCount`. 404 dla `Quantity == 1`, nieznanej sztuki lub etapu |
| PATCH | `/api/orders/{id}/units/{unitNumber}/cutting-parts/{cuttingPartId}` | jak wyżej dla części CNC; zwraca `{ unitNumber, cuttingPartId, status, main }` |
| GET | `/api/employees` | lista pracowników (bez usuniętych), sortowana po `displayOrder`, nazwisku, imieniu; `?includeInactive=false` pomija nieaktywnych (domyślnie wszyscy) |
| POST / PUT / DELETE | `/api/employees[/{id}]` | `{ firstName, lastName, displayOrder, isActive }` (`isActive` domyślnie `true`; imię i nazwisko wymagane, do 64 znaków); DELETE to soft delete (`RemovedAt`), wpisy obecności zostają w bazie; nieznany lub usunięty `id` daje 404 |
| GET | `/api/attendance?month=RRRR-MM` | `{ month, employees: [{ id, firstName, lastName, isActive, entries: [{ date, status, hours, notes }], summary: { presentDays, totalHours, vacationDays, sickLeaveDays, absentDays } }] }`; aktywni pracownicy oraz nieaktywni, którzy mają wpisy w tym miesiącu (usunięci nigdy); błędny `month` daje 400 |
| PUT | `/api/attendance/{employeeId}/{date}` | `{ status, hours, notes }`, `date` w formacie `RRRR-MM-DD`; tworzy lub aktualizuje wpis dnia; `status`: `Present`, `Vacation`, `SickLeave`, `Absent`, `Excused`; `hours` 0–24 (opcjonalne), `notes` do 500 znaków; 400 przy błędnych danych, 404 dla nieznanego pracownika |
| DELETE | `/api/attendance/{employeeId}/{date}` | czyści wpis dnia (puste pole), 204 także gdy wpisu nie było |

Endpointy zwracają DTO (`backend/Dictionaries/DictionaryDtos.cs`, `backend/Orders/OrderDtos.cs`), nie encje EF. JSON w camelCase, enumy jako stringi (`Todo`, `InProgress`, `Done`, `NotApplicable`).

Zamówienie (`OrderRequest`): `orderNumber` (opcjonalny; gdy brak lub `<= 0`, wyliczany jako `max + 1` w danym `productionMonth`), `modelOrService`, `fanTypeId`, `materialId` (opcjonalny; przy tworzeniu bez wartości zamówienie dostaje materiał domyślny, czyli stal czarną, a w `PUT` brak wartości zostawia dotychczasowy materiał; nieistniejący `id` daje 400), `company`, `quantity` (`>= 1`), `deadline` (`RRRR-MM-DD`), `isUrgent`, `motorNote`, `notes`, `productionMonth` (`RRRR-MM`). **Zamówienie w trakcie wysyłki (`Do wysyłki`, `Zapłacone`, `Wysłane`) jest zablokowane:** `PUT` i `PATCH` statusów etapów, części i sztuk zwracają 409 („Cofnij status wysyłki, aby je zmienić”). Interfejs nie wysyła `orderNumber` (LP jest zawsze nadawany automatycznie). Błędy walidacji zwracają 400 (`ValidationProblem`, klucze w camelCase, komunikaty po polsku). Błędny `month` w filtrze też daje 400, nieznany `fanTypeCode` daje pustą listę.

Pozostałe ścieżki `/api/...` zwracają 404. Wszystko inne trafia do `index.html` (Angular SPA, pliki z `wwwroot`).

Lokalnie w trybie dev backend nasłuchuje na `http://localhost:5241`, w Dockerze na `http://localhost:8080`.

## Modele bazy
Baza SQLite: `Data Source=unipro.db` (`ConnectionStrings:Default`), w Dockerze `Data Source=/app/data/unipro.db`. Katalog pliku bazy jest tworzony przy starcie, jeśli nie istnieje.

Przy starcie aplikacja wykonuje `Database.Migrate()`. Seed słowników jest częścią migracji `InitialDictionaries` (dane w `backend/Data/DictionarySeedData.cs`, podpięte przez `HasData`), więc wykonuje się dokładnie raz na bazę i nie nadpisuje późniejszych zmian w danych. Zmiana seeda w przyszłości = zmiana w `DictionarySeedData.cs` i nowa migracja (EF wygeneruje w niej insert/update/delete różnicy).

| Tabela | Pola | Seed |
|---|---|---|
| `FanTypes` | `Id`, `Code` (unikalny), `Name`, `DisplayOrder` | 4: `WP` (wentylator promieniowy), `WPM` (promieniowy modułowy do zabudowy), `WT` (transportowy), `USLUGA`; kolejność w UI: WP, WPM, WT, USLUGA |
| `Materials` | `Id`, `Code` (unikalny), `Name`, `DisplayOrder`, `IsDefault` | 3: `CZ` stal czarna (domyślny), `304` stal nierdzewna, `316` stal kwasoodporna |
| `CuttingParts` | `Id`, `Code` (unikalny), `Name`, `IsCnc`, `DisplayOrder`, `ColumnGroup` (nullable) | 28 części `Ł` do `WS` (Pb i PBS rozdzielone na boki `Pb1`/`Pb2`, `PBS1`/`PBS2` migracją `SplitPodestSides`; `HasData` w `DictionarySeedData` nadal ma 26 części, bo zmiana seedu wymusiłaby zmianę modelu, a dane dochodzą migracją); `ColumnGroup` dla par `S-TW2`, `BN-PNK`, `BW-PBK`, `Ti-Pan`, `Pn-PNS`, `KW-PW` oraz `Pb` (Pb1+Pb2) i `PBS` (PBS1+PBS2) |
| `FanTypeParts` | klucz złożony (`FanTypeId`, `CuttingPartId`), `IsDefault` | 38: `WP` 19 (12 wspólnych + 7 własnych), `WPM` 19, `WT` i `USLUGA` brak (części dla `WT` do uzupełnienia nową migracją) |
| `ProductionStages` | `Id`, `Code` (unikalny), `Name`, `DisplayOrder` | 8: `W`, `Pst`, `Sp`, `Mal/Śr`, `Wy`, `Sil`, `M`, `GOT` |
| `Orders` | `Id`, `OrderNumber`, `ModelOrService`, `FanTypeId` (FK, restrict), `MaterialId` (FK, restrict), `Company`, `Quantity`, `Deadline` (`DateOnly`), `IsUrgent`, `MotorNote`, `Notes`, `ProductionMonth` (`RRRR-MM`), `CreatedAt`, `ReadyToShipAt`, `PaidAt`, `ShippedAt` (UTC, nullable; stan wysyłki wynika z ostatniej ustawionej daty), `RemovedAt`; indeks (`ProductionMonth`, `OrderNumber`) | brak |
| `OrderStages` | `Id`, `OrderId` (cascade), `ProductionStageId`, `Status` (string), `CompletedAt` (UTC, nullable: moment kliknięcia „gotowe”, ustawiany przy przejściu w `Done`, czyszczony przy wyjściu); unikalny indeks (`OrderId`, `ProductionStageId`) | brak |
| `OrderCuttingParts` | `Id`, `OrderId` (cascade), `CuttingPartId`, `Status` (string); unikalny indeks (`OrderId`, `CuttingPartId`) | brak |
| `OrderUnitStages` | `Id`, `OrderId` (cascade), `UnitNumber`, `ProductionStageId`, `Status` (string), `RemovedAt`; unikalny indeks (`OrderId`, `UnitNumber`, `ProductionStageId`) | brak |
| `OrderUnitCuttingParts` | `Id`, `OrderId` (cascade), `UnitNumber`, `CuttingPartId`, `Status` (string), `RemovedAt`; unikalny indeks (`OrderId`, `UnitNumber`, `CuttingPartId`) | brak |
| `Employees` | `Id`, `FirstName`, `LastName` (do 64 znaków), `IsActive` (domyślnie `true`), `DisplayOrder`, `RemovedAt` (soft delete) | brak |
| `AttendanceEntries` | `Id`, `EmployeeId` (FK, restrict), `Date` (`DateOnly`), `Status` (string: `Present`, `Vacation`, `SickLeave`, `Absent`, `Excused`), `Hours` (`decimal?`, 0–24), `Notes` (do 500 znaków); unikalny indeks (`EmployeeId`, `Date`) | brak |

**Sztuki zamówienia.** Zamówienia z `Quantity == 1` nie mają wierszy w tabelach `OrderUnit*`. Dla `Quantity > 1` każda sztuka `1..Quantity` ma własny status każdego etapu i każdej części CNC (także usuniętych i `NotApplicable`, żeby przywrócenie części było spójne), a wiersze `OrderStages`/`OrderCuttingParts` są wierszem głównym, przeliczanym ze sztuk. Reguły (`backend/Orders/OrderUnits.cs`):
- Tworzenie zamówienia: sztuki startują ze statusami wiersza głównego (`Todo`, a części wg domyślnych przypisań typu).
- `PATCH` wiersza głównego nadpisuje wszystkie sztuki; `PATCH` sztuki przelicza wiersz główny (reguła w opisie endpointu).
- `PUT` ze zmianą `Quantity`: `1 → N` kopiuje statusy wiersza głównego do wszystkich sztuk; `M → N` (`M > 1`) dopisuje sztuki `M+1..N` ze statusami startowymi (etapy `Todo`, części wg słownika) i przelicza wiersz główny (zakończony wiersz wraca do `InProgress`, a `GOT` traci `CompletedAt`); `M → N` mniejsze (`N > 1`) usuwa sztuki `> N` i przelicza wiersz główny; `M → 1` usuwa sztuki, a wiersz główny zostaje bez zmian.
- Zmiana typu wentylatora dopasowuje części `Todo`/`NotApplicable` również w sztukach, a potem przelicza wiersz główny. Nowa część słownika dostaje `NotApplicable` we wszystkich sztukach istniejących zamówień wielosztukowych.
- „Usuwanie” sztuk jest miękkie (`RemovedAt`, zgodnie z zasadą soft delete); ponowne zwiększenie `Quantity` przywraca wiersze ze statusami startowymi, a nie z przeszłości.
- `OrderDto.units`: lista sztuk (`unitNumber`, `stages` jako `stageId` + `status`, `cuttingParts` jako `cuttingPartId` + `status`); `[]` dla `Quantity == 1`. `stages[].doneCount` i `cuttingParts[].doneCount` to liczba sztuk `Done` (`null` dla `Quantity == 1`), np. do wyświetlania `5/12`.
- `Quantity` ma górny limit 500 (400 `quantity`), żeby literówka nie tworzyła setek tysięcy wierszy.

`Status` to enum `ProductionTaskStatus` (`Todo`, `InProgress`, `Done`, `NotApplicable`), zapisywany w bazie jako tekst. Przy tworzeniu zamówienia powstają wiersze `OrderStages` dla wszystkich etapów (`Todo`) i `OrderCuttingParts` dla wszystkich części: `Todo`, gdy para (typ, część) ma `IsDefault = true` w `FanTypeParts`, w przeciwnym razie `NotApplicable`.

**Soft delete (zasada: aplikacja nigdy nie kasuje danych fizycznie).** `FanTypes`, `CuttingParts`, `Materials`, `Orders` i `Employees` mają nullable `RemovedAt` (UTC; interfejs `ISoftDeletable`, rozszerzenie `Active()` w `backend/Data/SoftDelete.cs`). `DELETE` tylko ustawia `RemovedAt`; przywrócenie = wyzerowanie kolumny. Dla zamówień jest to endpoint i widok „Usunięte” (patrz niżej); słowniki przywraca się na razie w bazie. Reguły:
- Słowniki (`GET /api/dictionaries...`), `PUT .../parts` i listy wyboru w UI pokazują wyłącznie aktywne pozycje; usunięty element nie może być wybrany ani przypisany do nowych zamówień (400 `fanTypeId`/`materialId`, 404 przy edycji lub ponownym usunięciu).
- Zamówienie, które używa już usuniętego typu lub materiału, nadal je wyświetla: `OrderDto` ma `fanTypeRemoved`, `materialRemoved` i `isRemoved` przy częściach CNC. Zamówienie może zachować usuniętą wartość przy zapisie (`PUT`), ale nie można do niej wrócić po zmianie. Usunięte części w statusie `NotApplicable` są ukrywane, pozostałe tworzą w tabeli CNC osobną, wyszarzoną kolumnę.
- Kod usuniętego elementu pozostaje zajęty (409 z podpowiedzią „zajęty przez usunięty element”), a `OrderNumber` usuniętego zamówienia nie jest ponownie używany.
- Przypisania części do typów (`FanTypeParts`) nigdy nie są kasowane: odznaczenie ustawia `IsDefault = false`, a przypisania do usuniętych części i typów zostają w bazie. Materiał domyślny nie może zostać usunięty.

Migracje: `backend/Migrations/` (`InitialDictionaries`, `AddOrders`, `AddMaterialsAndTransportFans`, `AddOrderStageCompletedAt`, `AddSoftDelete`, `AddOrderUnits`, `RemoveOrderArchive`, `AddOrderShipping`, `SplitPodestSides`, `AddAttendance`). `AddOrderShipping` dodaje daty wysyłki i oznacza istniejące zamówienia z `GOT = Done` jako wysłane (z datą ukończenia `GOT`, a bez niej z datą `2000-01-01`), żeby nie zaczęły się przenosić na kolejne miesiące. `RemoveOrderArchive` usuwa kolumnę `Orders.IsArchived`: archiwizacja nie jest potrzebna, bo tabele pokazują zamówienia danego miesiąca, a nieukończone przechodzą na kolejny miesiąc (w interfejsie nie ma już pola „Zarchiwizowane” ani filtra „Pokaż zarchiwizowane”). `AddSoftDelete` dodaje `RemovedAt` do czterech tabel. `AddOrderUnits` tworzy tabele `OrderUnitStages` i `OrderUnitCuttingParts` i dla istniejących zamówień z `Quantity > 1` tworzy sztuki, kopiując statusy z wierszy głównych (test migracji na bazie sprzed zmiany). `AddMaterialsAndTransportFans` zmienia nazwy typów `WP` i `WPM`, dodaje typ `WT` i słownik materiałów oraz kolumnę `Orders.MaterialId` (istniejące zamówienia dostają stal czarną, co sprawdza test migracji). `AddOrderStageCompletedAt` dodaje nullable `OrderStages.CompletedAt` bez przepisywania istniejących danych. Nową migrację generuj w kontenerze SDK (lokalnie Smart App Control blokuje `dotnet ef`): `dotnet ef migrations add <Nazwa> --project backend --output-dir Migrations` z `dotnet-ef` w wersji 10.0.15. `DesignTimeDbContextFactory` pozwala narzędziu działać bez startu aplikacji.

## Widoki frontendu
Frontend używa proxy `frontend/proxy.conf.json` do `http://localhost:5241` (w Dockerze jest serwowany przez backend). Interfejs jest w całości po polsku, daty w formacie `dd.MM.yyyy` (locale `pl-PL`).

| Trasa | Widok |
|---|---|
| `/` | przekierowanie na `/produkcja` |
| `/produkcja` | Zbiorcza tabela produkcji (`pages/production-table`, legenda stale widoczna w `pages/production-legend`) |
| `/cnc` | Tabela detali CNC (`pages/cnc-table`, legenda stale widoczna w `pages/cnc-legend`) |
| `/slowniki` | Panel słowników (`pages/dictionaries-admin`), pięć zakładek: **Przypisania** (typ → wszystkie części, także spoza CNC, jako checkboxy, licznik „Wybrano X z Y”, „Zapisz przypisania”; dotyczy nowych zamówień, istniejące się nie zmieniają), **Części CNC**, **Typy wentylatorów**, **Materiały** (dodawanie, edycja w wierszu, usuwanie z potwierdzeniem; błędy 400/409 z serwera pokazywane po polsku) oraz **Etapy produkcji** (tylko odczyt). Po każdym udanym zapisie `DictionariesService.reload()` odświeża współdzielony cache słowników (`current`), więc pozostałe widoki widzą zmiany po wejściu na nie |
| `/obecnosc` | Lista obecności (`pages/attendance`): wybór miesiąca (`‹ ›` i pole miesiąca, domyślnie bieżący), tabela z sticky kolumną `Pracownik`, kolumnami dni `1..31` (skrót dnia tygodnia, weekendy na szarym tle) i podsumowaniem (`Dni obecne`, `Godziny`, `Urlop`, `L4`); klik w komórkę otwiera popover (`Obecny (Nh)` z polem godzin, `Urlop`, `L4`, `Nieobecny`, `Usprawiedliwiony`, uwagi, `Wyczyść`); oznaczenia w komórkach: liczba godzin (zielone tło), `U`, `L4`, `N`, `NU`, legenda pod tabelą; `+ Pracownik` otwiera panel pracowników (dodaj, edytuj, dezaktywuj, usuń z potwierdzeniem); `Drukuj` (A4 poziomo, marginesy 7 mm, tytuł „Lista obecności – miesiąc”, bez nawigacji i przycisków) |

**Layout (`app.ts`):** górny pasek `#1B2A8F` z logo UNI-PRO (`frontend/public/logo.png`, serwowane jako `/logo.png`), zakładki `Produkcja`, `Detale CNC`, `Słowniki`, `Obecność` i kropka statusu API (`/api/health`, odświeżana co 30 s: zielona, żółta gdy baza niedostępna, czerwona gdy API nie odpowiada, tooltip z opisem).

**Karta przeglądarki:** tytuł domyślny „UNI-PRO – system produkcji”, tytuły tras w formie „Produkcja – UNI-PRO” (`app.routes.ts`), `lang="pl"`, `theme-color` `#1B2A8F`. Ikony w `frontend/public/`: `favicon.ico`, `favicon.png`, `apple-touch-icon.png` (napis „UNI” nad „PRO” w dwóch wierszach, granat `#313280` na żółtym `#FFED00`, kolory z logo; do zastąpienia, jeśli powstanie oficjalna ikona kwadratowa). Adresy ikon w `index.html` mają `?v=2`, bo przeglądarki trzymają favicony w cache bardzo długo: po zmianie ikon podbij numer wersji.

**Zbiorcza tabela produkcji:**
- Filtry: miesiąc (domyślnie bieżący), typ wentylatora, wyszukiwarka (debounce 300 ms), „Ukryj gotowe (GOT)”, „Pokaż zarchiwizowane”; przyciski „+ Nowe zamówienie” i „Drukuj”.
- Obie tabele (`/produkcja` i `/cnc`) są per miesiąc i przenoszą nieskończone zamówienia z wcześniejszych miesięcy (`includeCarryOver=true`): zamówienie zostaje w tabelach kolejnych miesięcy, dopóki nie zostanie **wysłane** (`ShippedAt`): wysłane w miesiącu M jest widoczne w M, a w następnym przestaje się pojawiać. Samo `GOT = Done` nie kończy przenoszenia. Przeniesione zamówienia mają znaczek `↪ <miesiąc>` (tooltip: miesiąc produkcji; na wydruku go nie ma).
- **`LP` to numer poglądowy** (`listNumber` z API): kolejność zamówień wg terminu w danym miesiącu (razem z przeniesionymi), przeliczana przy każdym wczytaniu, więc po przeniesieniu zamówienia na następny miesiąc dostaje tam nowy numer według terminu. Nie zależy od zapisanego `OrderNumber` (zostaje w bazie tylko jako rozstrzygnięcie remisów i zachowanie numeracji importu) i jest taki sam w `/produkcja` i `/cnc`. Tabela jest sortowana po terminie.
- Szerokości: `LP` 2,5 rem, `Firma` 6 rem (czcionka większa, pogrubiona), kolumny statusów wąskie (komórka 1,7 rem). Nazwa modelu i firmy, która się nie mieści, zawija się do kolejnego wiersza (także w środku długiego ciągu znaków) zamiast być ucinana.
- Kolumny: `LP`, `Typ / Model / Usługa`, `Firma`, `#`, `Termin` (dzień i miesiąc `dd.MM`, pełna data w tooltipie), etapy ze słownika `productionStages` (tooltip z pełną nazwą), akcje (zależne od stanu zamówienia, patrz niżej). Przy etapie `Sil` widoczna `motorNote`. Przy modelu mały znaczek materiału (`304`, `316`, tooltip z pełną nazwą), dla stali czarnej bez znaczka.
- Kliknięcie komórki etapu zmienia status cyklicznie (`Todo` → `InProgress` → `Done` → `NotApplicable`), zapisuje przez `PATCH`, a przy błędzie cofa zmianę i pokazuje komunikat.
- Wyróżnienie wiersza: `isUrgent` albo termin minął i etap `GOT` nie jest `Done`. Nagłówek i kolumny `LP`, `Typ / Model / Usługa`, `Firma`, `#` i `Termin` są `sticky` (tak samo w `/cnc`; separator 2 px po `Termin`).
- **Legenda stale widoczna na dole** (`pages/production-legend`, bez przycisku i bez okna): cztery ikony statusów (`Todo`, `InProgress` = „W trakcie”, `Done`, `NotApplicable`) oraz wszystkie etapy ze słownika `productionStages` (skrót i pełna nazwa). Układ strony wypełnia okno: tabela przewija się wewnątrz, legenda zostaje na dole; w druku jest ukryta.
- Modal zamówienia (`pages/order-form-modal`): dodawanie i edycja zamówienia (w tym wybór materiału, domyślnie stal czarna). **LP nie jest polem formularza:** w tabeli to numer poglądowy wyliczany z terminów (formularz tylko o tym informuje). **Miesiąc produkcji też nie jest polem:** to miesiąc wybrany nad tabelą (przy edycji miesiąc zamówienia), pokazany w nagłówku formularza. **Termin to dzień i miesiąc** (pole liczbowe + lista miesięcy, domyślnie miesiąc tabeli); rok jest dopisywany z miesiąca produkcji, a miesiąc wcześniejszy niż miesiąc produkcji oznacza następny rok (np. tabela grudzień 2026, termin 15 stycznia daje 2027-01-15; formularz podpowiada rok). Nieistniejący dzień (np. 31 listopada) jest odrzucany, a przy edycji bez zmiany dnia i miesiąca zachowywana jest oryginalna data. Walidacja po stronie klienta i komunikaty `400` z backendu pokazywane przy polach; usunięcie wymaga potwierdzenia i jest soft delete. Usunięty typ lub materiał edytowanego zamówienia widać jako nieaktywną opcję „… (usunięty)”.
- Druk (`@media print`): ukryte menu, filtry, akcje i legenda, A4 poziomo z marginesami 7 mm (`@page`), `table-layout: fixed`, 6,5 pt, model i firma w jednej linii; 34 zamówienia mieszczą się na jednej stronie (wymagane min. 31), tytuł „Zbiorcza tabela produkcji – <miesiąc>”. Sprawdzone wydrukiem do PDF w Edge.

**Akcje w wierszu `/produkcja`, podświetlenie i wysyłka:**
- Wiersz z `GOT = Done` jest podświetlony na zielono. Kolumna akcji zależy od stanu: zamówienie w produkcji ma `Edytuj` i `Usuń`; po `GOT = Done` oba te przyciski zastępuje kolejny krok **„Do wysyłki”**, potem **„Zapłacone”**, potem **„Wysłane”** (tylko jeden przycisk naraz, w tej kolejności), a obok jest `Cofnij` (cofa ostatni krok). Stan wysyłki jest pokazany znaczkiem przy modelu („Do wysyłki”, „Zapłacone”, „Wysłane”); wysłane zamówienie ma wyciszony tekst. Gdy zamówienie jest w trakcie wysyłki, komórki statusów (także w `/cnc` i w sztukach) są zablokowane.
- **`Usuń` jest ukryty**, gdy cokolwiek jest już gotowe (zielony check w etapach, częściach CNC lub sztukach), gdy zamówienie jest w trakcie wysyłki albo przeszło z poprzedniego miesiąca (`canDelete` z API, a w interfejsie także znaczek `↪`). Usunięcie nadal wymaga potwierdzenia w oknie; komunikat 409 z serwera jest pokazywany w banerze.
- **Usunięte zamówienia:** przycisk „Usunięte” w pasku akcji `/produkcja` otwiera okno z listą usuniętych zamówień (LP, model, firma, miesiąc, data usunięcia) i przyciskiem „Przywróć” (`pages/removed-orders`); po przywróceniu tabela się odświeża i pojawia się komunikat. Zaraz po usunięciu zamówienia nad tabelą widać komunikat z opcją „Cofnij usunięcie” (do zamknięcia komunikatu lub kolejnego usunięcia).
- Pod względem danych: `shared/order-shipping.ts` (kolejność kroków i reguły przycisków).

**Tabela detali CNC (`/cnc`):**
- Filtry identyczne jak w `/produkcja` (wspólny `shared/order-filter-bar` i `shared/order-filter-state`); przycisk „Drukuj”.
- Kolumny bazowe (sticky): `LP`, `Model / Usługa` (ze znaczkiem materiału `304`/`316`), `Firma`, a dalej `#` i `Termin` (`dd.MM`). Nie ma kolumny `Typ`, bo wynika z nazwy modelu.
- Pośredni status części nazywa się „Przygotowane do wycięcia” (w bazie nadal `InProgress`); etapy produkcji zostają przy „W trakcie” (`kind` w `StatusCell`, `shared/status.ts`).
- **Każda część ma własną kolumnę**, bez grupowania i bez slashy w nagłówkach (`shared/cnc-columns.ts`). Dla `Wszystkie` to wszystkie 28 części wg `displayOrder`. Po wybraniu typu z przypisanymi częściami w słowniku (`FanTypeParts`) widać tylko jego części, a typ bez przypisań pokazuje wszystkie. Dotyczy to też `WT`: gdy dostanie przypisania w słowniku (nowa migracja z seedem), tabela pokaże tylko jego części, bez zmian w kodzie widoku. Części niedotyczące typu zamówienia mają status „Nie dotyczy”.
- Tooltipy: nagłówek i komórka pokazują pełną nazwę części (`S – Spirala (CNC)`), komórka dodatkowo status.
- Kliknięcie komórki zmienia status cyklicznie i zapisuje przez `PATCH /api/orders/{id}/cutting-parts/{cuttingPartId}`, przy błędzie cofa zmianę i pokazuje komunikat. Wiersze pilne i po terminie są wyróżnione (`shared/order-alert.ts`).
- **Legenda stale widoczna na dole** (`pages/cnc-legend`, bez przycisku i bez okna): cztery ikony statusów oraz wszystkie części ze słownika (skrót, pełna nazwa, znacznik CNC, w podpowiedzi typy domyślne). Układ strony wypełnia okno: tabela przewija się wewnątrz, a legenda zostaje na dole.
- Druk (`/cnc` i `/produkcja`): bez znaczka spadku `↪`, bez znaczka typu wentylatora (wynika z nazwy modelu), ze znaczkiem stanu wysyłki („Do wysyłki”, „Zapłacone”, „Wysłane” w ramce), węższa kolumna `Firma` z większą czcionką, dłuższe nazwy modeli zawijają się do drugiego wiersza.
- Druk: A4 poziomo, wszystkie 28 kolumn części mieści się na jednej stronie (`table-layout: fixed`, 6 pt, kolumna `LP` 4 mm, marginesy 7 mm), legenda nie jest drukowana, 31 zamówień mieści się na jednej stronie (tak samo w tabeli produkcji), tytuł „Zbiorcza tabela produkcji wentylatorów – detale CNC – <miesiąc>”. Wygląd wydruku sprawdzony w Edge z emulacją mediów `print`.

**Sztuki zamówienia w `/produkcja` i `/cnc` (zamówienia z `quantity > 1`):**
- W kolumnie `#` jest przycisk `▸`/`▾` (tylko dla `quantity > 1`; kolumna `#` ma 4,25 rem, `Termin` przesunięty odpowiednio w obu tabelach). Rozwinięcie pokazuje `quantity` podwierszy „Sztuka N z M” (wcięte, jasne tło, te same przyklejone kolumny) z klikalnymi `app-status-cell` dla każdego etapu (`/produkcja`) lub części (`/cnc`). Przycisk „Rozwiń wszystkie sztuki”/„Zwiń wszystkie sztuki” w pasku akcji działa dla wszystkich widocznych zamówień wielosztukowych. Stan rozwinięcia trzyma `shared/unit-expansion.ts` (po przeładowaniu strony wszystko jest zwinięte).
- Klik w wierszu głównym działa jak dotąd i ustawia status wszystkich sztuk. Klik w sztukę wysyła `PATCH /api/orders/{id}/units/{unitNumber}/stages|cutting-parts/...`; wiersz główny i licznik przelicza się od razu po stronie klienta tą samą regułą co backend (`shared/order-units.ts`), a po odpowiedzi serwera przyjmowany jest jego `main`. Błąd cofa zmianę zamówienia do stanu sprzed kliknięcia i pokazuje baner (np. „…dla sztuki 3”).
- Przy komórce wiersza głównego pojawia się licznik `5/12` (`doneCount/quantity`), gdy wykonano część, ale nie wszystkie sztuki (tooltip „Gotowe 5 z 12 sztuk”).
- Druk: domyślnie podwiersze są ukryte (druk jak dotąd, tylko wiersze główne), przycisk rozwijania nie jest drukowany. Pole „Drukuj rozwinięte sztuki” (domyślnie odznaczone, obok „Drukuj”) włącza w druku podwiersze aktualnie rozwiniętych zamówień (klasa `print-units` na stronie). Sprawdzone w Edge z emulacją `print` w obu widokach.
- Usunięcie zamówienia w `/produkcja` używa wspólnego `shared/confirm-dialog`.

**Ikony statusów:** `shared/status-icon` rysuje SVG, każdy status ma inny kształt i kolor: `Todo` pusty szary okrąg, `InProgress` bursztynowy półwypełniony okrąg, `Done` zielony okrąg ze znacznikiem wyboru, `NotApplicable` spokojna jasnoszara kreska. Kształty różnią się, więc statusy są czytelne także na wydruku czarno-białym. Te same ikony są w tabelach, w legendzie i w druku.

**Wspólne elementy:** `shared/status-cell` (przycisk z ikoną statusu, opcjonalny tooltip z opisem części), `shared/status-icon`, `shared/status.ts` (cykl i polskie etykiety), `shared/order-alert.ts` (wyróżnianie wierszy), `shared/order-filter-bar` i `shared/order-filter-state` (filtry miesiąc, typ, szukaj, ukryj gotowe, zarchiwizowane), `shared/cnc-columns.ts` (kolumny i dobór części CNC), przyciski i baner błędu (`.error-banner`) w globalnym `styles.css`, serwisy `DictionariesService` (cache `GET /api/dictionaries`), `OrdersService`, `HealthService`, modele w `models/api.models.ts`.

## Uruchamianie lokalnie
- Skille Claude Code: `/uni-pro-start` uruchamia aplikację w Dockerze, weryfikuje ją i podaje link; `/uni-pro-stop` zatrzymuje kontener i serwery dev (dane w `./data` zostają).
- Docker: `docker compose up --build`, potem `http://localhost:8080`; zatrzymanie `docker compose down`. Baza w `./data`.
- Backend (dev): `dotnet run --project backend --urls http://localhost:5241`
- Frontend (dev): `cd frontend; npm start`
- Uwaga: na Windows ze Smart App Control backend lokalnie nie wystartuje (blokada bibliotek, także z `UseAppHost=false`); wtedy użyj Dockera.
- Build i testy: `dotnet build`, `dotnet test`, `cd frontend; npm run build; npx ng test --watch=false`
- Testy backendu bez blokady Smart App Control: w kontenerze `mcr.microsoft.com/dotnet/sdk:10.0` na kopii repo (bez `bin/` i `obj/`), np. `dotnet test` po skopiowaniu źródeł do katalogu wewnątrz kontenera.

## Import danych startowych (listopad 2026)
Jednorazowy, idempotentny import zamówień z pliku `scripts/import/2026-11.json` (29 zamówień, `productionMonth` `2026-11`). Skrypt `scripts/import/import-orders.mjs` (Node 22, bez zależności) działa przez API uruchomionej aplikacji:

```powershell
node scripts/import/import-orders.mjs                                  # http://localhost:8080 i scripts/import/2026-11.json
node scripts/import/import-orders.mjs http://localhost:8080 sciezka.json   # własny adres i plik
```

- Mapuje kody typu, materiału, etapów i części na aktualne `id` ze słowników (`GET /api/dictionaries`). Części rozdzielone na boki (np. `Pb`, `PBS`) dostają ten sam status na `Pb1`/`Pb2`, `PBS1`/`PBS2`.
- Idempotencja: zamówienie, którego `orderNumber` już istnieje w danym miesiącu (`GET /api/orders?month=...`), jest pomijane, więc ponowne uruchomienie niczego nie duplikuje. Zamówienie, którego import przerwał błąd, zostaje utworzone częściowo i przy ponownym uruchomieniu jest pomijane (skrypt wypisuje jego `LP`).
- Kolejność: `POST /api/orders` (z zachowaniem `LP`), potem `PATCH` etapów i części (tylko gdy status różni się od początkowego; przy `quantity > 1` ustawia też wszystkie sztuki).
- Uwagi „Wysłane” i „Zapłacone” z pliku nie trafiają do pola uwag, tylko ustawiają stan wysyłki zamówienia (`Do wysyłki` → `Zapłacone` → `Wysłane`). Daty tych kroków to moment importu, więc takie zamówienia widać jeszcze w tabeli bieżącego miesiąca.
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
| Materiał zamówienia (stal czarna, 304, 316) i typ `WT` wentylator transportowy (RF-1, RF-3) | gotowe |
| Stylowanie marki, sticky, druk (RNF-2) | planowane, realizowane wraz z widokami |

## Pomysły na później (poza obecnym planem)
- Usunięcie zapisanego `OrderNumber` z bazy (dziś pełni tylko rolę pomocniczą, po zmianie LP na numer poglądowy wg terminów).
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
9. (gotowe) Lista obecności: pracownicy (soft delete), wpisy dnia (`AttendanceEntries`), widok miesięczny `/obecnosc` ze statusami, podsumowaniem i wydrukiem A4 (RF-7, RNF-2). Liczenie: `Dni obecne` = dni ze statusem `Present`, `Godziny` = suma `hours` dni `Present` (puste godziny liczą się jako 0, interfejs podpowiada 8), urlop, L4 i nieobecności liczą dni bez godzin.
