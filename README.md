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

```
potrzeba z hali / biura
  → System Analyst (Opus)           specyfikacja i kryteria akceptacji
  → Developer (Sonnet)              kod, testy, PR do main
  → CI + Migration Guard            build, testy, SQL migracji
  → Code Reviewer (Opus, read-only) komentarz [BLOCKER] / [NIT]
  → QA Verifier (Sonnet)            checklista PASS / FAIL
  → Merge (właściciel)              Squash and merge
```

BLOCKER z review i FAIL z QA wracają do Developera.

| Rola | Jak uruchomić |
|---|---|
| System Analyst | w Claude Code: „Użyj agenta system-analyst: biuro chce …”. Wynik to treść Issue (albo do 3 pytań). |
| Developer | w Claude Code: `claude --model sonnet` i „Zrealizuj Issue #N”. Na GitHubie: komentarz `@claude …` w Issue lub PR. |
| CI + Migration Guard | automatycznie na każdym PR do `main`. |
| Code Reviewer | automatycznie po udanym CI. Ręcznie: etykieta `opus-review` (poniżej). |
| QA Verifier | w Claude Code: „Użyj agenta qa-verifier dla PR #N”. |
| Merge | właściciel, przyciskiem „Squash and merge”. |

Ręczne review (aby powtórzyć, usuń etykietę i dodaj ponownie):

```powershell
gh pr edit <numer> --add-label opus-review
```

Reviewer ma jeden aktualizowany komentarz na PR, nie może pushować i nie blokuje merge. Działa tylko dla PR właściciela i współpracowników z gałęzi w tym repozytorium (nie dla forków ani PR otwartych przez boty) i tylko przy zielonym CI. Korzysta z sekretu `CLAUDE_CODE_OAUTH_TOKEN`, więc zużywa limit konta Claude.

## Współpraca

Trunk-based development: krótkie gałęzie `claude/...`, jeden cel na PR, bez bezpośrednich pushy do `main`. Szczegóły w [CLAUDE.md](CLAUDE.md).
