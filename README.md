# UNI-PRO

Wewnętrzna aplikacja firmy produkującej wentylatory przemysłowe. Zastępuje papierowe tabele produkcji i listę obecności.

| Moduł | Adres | Co robi |
|---|---|---|
| Produkcja | `/produkcja` | zamówienia miesiąca i etapy produkcji, wysyłka, wydruk A4 pionowo |
| Detale CNC | `/cnc` | status wycinania części dla każdego zamówienia, wydruk A4 poziomo |
| Słowniki | `/slowniki` | typy wentylatorów, części, przypisania, materiały |
| Obecność | `/obecnosc` | miesięczna lista obecności pracowników z wydrukiem |

**Stos:** .NET 10 Web API, EF Core + SQLite, Angular (standalone, Signals), Docker.

Dokumentacja: [wymagania](docs/REQUIREMENTS.md), [stan projektu](docs/PROJECT_STATE.md), [zasady pracy](CLAUDE.md).

## Uruchomienie

Docker (aplikacja pod http://localhost:8080, baza w `./data`):

```powershell
docker compose up --build -d
```

```powershell
docker compose down
```

W Claude Code to samo robią `/uni-pro-start` i `/uni-pro-stop`.

Tryb deweloperski (backend na porcie 5241, w drugim terminalu frontend z proxy `/api`):

```powershell
dotnet run --project backend --urls http://localhost:5241
```

```powershell
cd frontend; npm install; npm start
```

Jeśli Windows Smart App Control blokuje lokalny backend (błąd `0x800711C7`), użyj Dockera.

## Ochrona danych produkcyjnych

- **Kopia dzienna** bazy przez `VACUUM INTO`, bez zatrzymywania aplikacji, w `data/backups`. Przez 30 dni, pierwsza z każdego miesiąca na stałe.
- **Snapshot przed migracją:** bez udanej kopii aplikacja nie migruje bazy. Snapshoty nie są usuwane automatycznie.
- **`migration-guard`:** PR zmieniający migracje dostaje komentarz z SQL, a ryzykowne operacje blokują merge do czasu dodania etykiety `approved-data-migration`.
- Usuwanie w aplikacji jest miękkie (soft delete).

Kopie leżą na tym samym dysku co baza, więc nie chronią przed jego awarią. Przywracanie opisuje [stan projektu](docs/PROJECT_STATE.md#kopie-zapasowe-i-migracje).

## Zespół agentów

### Start pracy

**Lokalnie w Claude Code (główna ścieżka, bez Issue):**

```
/uni-pro-feature biuro chce …
```

Analityk (Opus) zwraca specyfikację, wpływ na bazę, kryteria akceptacji i do 3 pytań. Po twojej akceptacji powstaje gałąź, kod, testy i PR.

**Przez GitHub Issue (opcjonalnie):** samo założenie Issue niczego nie uruchamia. Etykiety dodaje właściciel lub współpracownik:

| Etykieta | Co się dzieje |
|---|---|
| `analyze` | Opus komentuje Issue specyfikacją, kryteriami i pytaniami. Niczego nie zmienia w kodzie. |
| `approved` | Sonnet implementuje Issue i otwiera PR z `Closes #N`. |

### Pipeline każdego PR do `main`

```
backend + frontend      build i testy
  → opus-review         komentarz [BLOCKER] / [NIT]; każdy BLOCKER = czerwony job
  → qa-verify           tabela AC | PASS/FAIL | Dowód; PASS = etykieta tested
  → merge (właściciel)  Squash and merge
```

Obok działa `migration-guard` (SQL migracji). QA czyta sekcję `## Kryteria akceptacji` z opisu PR, więc bez niej kończy się FAIL. Przy zmianach w kodzie uruchamia aplikację na pustej bazie i sprawdza widoki oraz druk w Chromium i Firefox. Każdy nowy push zdejmuje `tested` i powtarza całość.

**Poprawki (Wariant A):** nie ma automatycznych pętli naprawczych. Po czerwonym jobie przeczytaj komentarz w PR i poproś Claude Code o poprawkę na tej samej gałęzi. Po samej zmianie opisu PR użyj „Re-run failed jobs”.

Wymagane do merge są `backend`, `frontend` i `migration-guard`; wynik review i QA oceniasz przed merge. Oba joby działają tylko dla PR właściciela i współpracowników. **PR otwarty przez bota (etykieta `approved`, `@claude`) je pomija:** aby przeszedł cały pipeline, zamknij go i otwórz nowy z tej samej gałęzi ze swojego konta. Korzystają z sekretu `CLAUDE_CODE_OAUTH_TOKEN`, więc zużywają limit konta Claude.

## Współpraca

Trunk-based development: krótkie gałęzie `claude/...`, jeden cel na PR, bez bezpośrednich pushy do `main`. Szczegóły w [CLAUDE.md](CLAUDE.md).
