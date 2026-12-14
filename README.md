# UNI-PRO

Wewnętrzna aplikacja firmy produkującej wentylatory przemysłowe. Zastępuje papierowe tabele produkcji i listę obecności.

| Moduł | Adres | Co robi |
|---|---|---|
| Produkcja | `/produkcja` | zamówienia miesiąca i etapy produkcji, wysyłka, wydruk A4 pionowo |
| Detale CNC | `/cnc` | status wycinania części dla każdego zamówienia, wydruk A4 poziomo |
| Słowniki | `/slowniki` | typy wentylatorów, części, przypisania, materiały |
| Obecność | `/obecnosc` | miesięczna lista obecności pracowników z wydrukiem |

**Stos:** .NET 10 Web API, EF Core (SQLite lokalnie, Azure SQL w chmurze), Angular (standalone, Signals), Docker.

Dokumentacja: [wymagania](docs/REQUIREMENTS.md), [stan projektu](docs/PROJECT_STATE.md), [zasady pracy](CLAUDE.md).

## Produkcja

Aplikacja produkcyjna działa w Azure: Container Apps (usypiana przy braku ruchu), Azure SQL Database, kopie w Azure Blob Storage i logowanie Microsoft Entra ID tylko dla przypisanych kont. Szczegóły: [stan projektu](docs/PROJECT_STATE.md#produkcja-w-azure-rnf-5).

## Wdrożenia

```
merge do main            → Deploy Staging: obraz edge i sha-<7 znaków> → Staging
ręczny "Deploy Release"  → obraz v<X.Y.Z> → Produkcja → gałąź release/vX.Y.Z + tag vX.Y.Z + GitHub Release
```

- Baza Staging jest zasilana najnowszą dzienną kopią produkcyjną (`scripts/restore-backup`) tylko na żądanie, przy zmianie migracji SQL Server albo dla PR z etykietą `need-restore`; szczegóły i wymagane sekrety w [stanie projektu](docs/PROJECT_STATE.md#zasilanie-stagingu-kopią-produkcyjną).
- Release uruchamia się w Actions z gałęzi `main`, z parametrem `version` (np. `1.0.0`).
- Gałąź i tag powstają dopiero po udanym wdrożeniu i są zablokowane Rulesetami. Hotfix to nowy patch z `main` (np. `1.0.1`).
- Oba środowiska dostają obraz po niezmiennym digeście `@sha256:...`, przez OIDC. Tag `latest` nie jest publikowany.
- Skalowanie (KEDA): produkcja ma 1 replikę pn–pt 7:00–15:00, poza tym 0–1; Staging zawsze 0–1.
- Wartości Azure są wyłącznie w sekretach GitHub.

Cofanie wersji, ponawianie przerwanego releasu i konfiguracja: [stan projektu](docs/PROJECT_STATE.md#wdrożenia-cd).

## Uruchomienie lokalne (sandbox)

Lokalna aplikacja służy wyłącznie do developmentu i testów. Jej dane są jednorazowe i nie mają związku z produkcją.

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

- **Azure SQL:** przywracanie do punktu w czasie to pierwsza linia ratunku.
- **Kopie w Azure Blob:** codzienna i przed każdą migracją, `json.gz` ze wszystkimi tabelami. Dzienne przez 30 dni, pierwsza z każdego miesiąca i kopie przed migracją na stałe.
- **Dostęp:** logowanie Entra ID (Easy Auth), tylko przypisane konta.
- **`migration-guard`:** PR zmieniający migracje dostaje komentarz z SQL, a ryzykowne operacje blokują merge do czasu dodania etykiety `approved-data-migration`.
- Usuwanie w aplikacji jest miękkie (soft delete).

Lokalny tryb SQLite sam robi kopie plikowe w `data/backups` ([opis](docs/PROJECT_STATE.md#kopie-zapasowe-i-migracje)).

## Azure SQL i kopie w Azure Blob

Lokalnie aplikacja używa SQLite i nic nie trzeba ustawiać. Produkcja ma te zmienne (connection stringi jako sekrety):

| Zmienna | Wartość |
|---|---|
| `Database__Provider` | `SqlServer` |
| `ConnectionStrings__Default` | connection string Azure SQL |
| `BlobBackup__Enabled` | `true` |
| `BlobBackup__ConnectionString` | connection string konta magazynu |
| `BlobBackup__ContainerName` | opcjonalnie, domyślnie `backups` |
| `BlobBackup__DailyRetentionDays` | opcjonalnie, domyślnie `30` |
| `Auth__RequireEasyAuthHeader` | `true` (tylko razem z Easy Auth) |

### Przeniesienie danych z SQLite

Produkcyjne dane są już przeniesione. Skrypt `scripts/migrate-sqlite-to-sqlserver` zostaje na wypadek zasilenia nowej, pustej bazy; instrukcja w [stanie projektu](docs/PROJECT_STATE.md#azure-sql).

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
  → opus-review         komentarz [BLOCKER] / [NIT]; BLOCKER = czerwony job, NIT = jedna runda poprawek
  → qa-verify           tabela AC | PASS/FAIL | Dowód; PASS = etykieta tested
  → merge (właściciel)  Squash and merge
```

Obok działają `secret-guard` (skan dodanych linii pod kątem wycieków), `migration-guard` (SQL migracji) i `sqlserver` (testy i smoke test obrazu na SQL Server w kontenerze). QA czyta sekcję `## Kryteria akceptacji` z opisu PR, więc bez niej kończy się FAIL. Przy zmianach w kodzie uruchamia aplikację na pustej bazie i sprawdza widoki oraz druk w Chromium i Firefox. Każdy nowy push zdejmuje `tested` i powtarza całość.

**Poprawki (Wariant A):** nie ma automatycznych pętli naprawczych. Po czerwonym jobie przeczytaj komentarz w PR i poproś Claude Code o poprawkę na tej samej gałęzi. Po samej zmianie opisu PR użyj „Re-run failed jobs”.

Wymagane do merge są `backend`, `frontend`, `migration-guard`, `sqlserver` i `qa-verify`. `opus-review` i QA działają tylko dla PR właściciela i współpracowników. Pominięty `qa-verify` (także po czerwonym `opus-review`) GitHub uznaje za zaliczony, więc przed merge sprawdź oba wyniki. **PR otwarty przez bota (etykieta `approved`, `@claude`) je pomija:** aby przeszedł cały pipeline, zamknij go i otwórz nowy z tej samej gałęzi ze swojego konta. Korzystają z sekretu `CLAUDE_CODE_OAUTH_TOKEN`, więc zużywają limit konta Claude.

## Współpraca

Trunk-based development: krótkie gałęzie `claude/...`, jeden cel na PR, bez bezpośrednich pushy do `main`. Szczegóły w [CLAUDE.md](CLAUDE.md).
