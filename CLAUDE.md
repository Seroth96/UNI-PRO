# UNI-PRO: zasady pracy

Wewnętrzna aplikacja MVP dla firmy produkującej wentylatory przemysłowe (zamówienia, tabela produkcji, lista obecności).

## Wymagania
- Specyfikacja wymagań (RF i RNF) jest w `docs/REQUIREMENTS.md`. Przed każdym PR zweryfikuj zgodność zmian z tym dokumentem i w opisie PR wskaż, które wymagania (np. RF-2, RNF-1) PR realizuje.
- Jeśli zmiana wymaga odstępstwa od wymagań albo dokument jest niejednoznaczny, zgłoś to w opisie PR zamiast zgadywać.

## Środowiska
- **Produkcja działa wyłącznie w Azure** (Container Apps, Azure SQL, Blob Storage, logowanie Entra ID). Szczegóły: `docs/PROJECT_STATE.md`, sekcja „Produkcja w Azure”.
- **Staging też działa w Azure** i dostaje każdą zmianę z `main`; produkcję zmienia tylko ręczny release (`docs/PROJECT_STATE.md`, sekcja „Wdrożenia (CD)”).
- **Lokalnie (Docker, SQLite w `./data`, port 8080) to jednorazowy sandbox.** Można go swobodnie uruchamiać, zatrzymywać, przebudowywać i resetować, także usuwać lokalną bazę testową.
- Podczas developmentu i testów nigdy nie łącz się z produkcyjnym Azure SQL, Blob ani aplikacją. Jedyny wyjątek: workflow `deploy-staging.yml` odczytuje dzienną kopię produkcyjną z Blob, gdy odtwarza bazę Staging (ręcznie, przy zmianie migracji SQL Server albo dla PR z etykietą `need-restore`).
- Repozytorium jest publiczne: bez sekretów, connection stringów, adresów e-mail, produkcyjnego URL-a, identyfikatorów Entra ID, nazw zasobów Azure i danych z produkcji. Pilnują tego job `secret-guard` (wzorce w dodanych liniach) i `opus-review` (`[BLOCKER]`).

## Strategia: trunk-based development
- Jedyna długo żyjąca gałąź robocza to `main`. Nie twórz gałęzi `develop`, `release` itp.
- Wyjątek: gałęzie `release/vX.Y.Z` tworzy wyłącznie workflow `deploy-release.yml`. To zablokowane znaczniki wydań: nie twórz ich ręcznie (poza dokończeniem przerwanego releasu) i nie pracuj na nich. Hotfix idzie przez `main`.
- Pracuj na krótko żyjących gałęziach (`claude/...`), małe zmiany, jeden cel na PR.
- Po zakończeniu pracy **od razu otwórz pull request do `main`** (`gh pr create --base main`), bez czekania na prośbę.
- PR-y są mergowane przez **Squash and merge**, więc tytuł PR-a staje się docelowym komunikatem commita na `main`: musi być zwięzły i opisowy.
- Tytuł PR: krótki i opisowy. W opisie podaj, co zmieniono i `Closes #<numer issue>`.
- Nie pushuj bezpośrednio do `main` i nie merguj własnych PR-ów. `main` wymaga PR-a i zielonych checków `backend`, `frontend`, `migration-guard`, `sqlserver` i `qa-verify`; approve nie jest wymagany.
- Nie dodawaj martwego kodu ani flag na zapas; niedokończone funkcje chowaj za flagą, a nie na długiej gałęzi.

## Stack
- Backend: .NET (Web API), EF Core (SQLite lokalnie, Azure SQL na produkcji), prosta architektura bez over-engineeringu. Kod w `backend/`, testy w `backend.Tests/`.
- Każda zmiana modelu to dwie migracje: `--context AppDbContext` (SQLite) i `--context SqlServerAppDbContext` (`Migrations/SqlServer`). Ręczny SQL powtórz w obu, w SQL Server z literałami `N'...'`.
- Frontend: Angular (standalone components, Signals: `signal()`, `computed()`, `input()`), ścisły TypeScript. Kod w `frontend/`.
- Monorepo, rozwiązanie `UniPro.slnx` w katalogu głównym.

## Konwencje kodu
- Bez zbędnych komentarzy w kodzie.
- C#: krótkie inicjalizatory kolekcji (`[]`).
- TypeScript: zakaz używania `any` i `unknown`. Modele i odpowiedzi API opisuj typami.
- Etapy produkcji i detale CNC mają 4 stany jako enum, nie `bool`: `Todo`, `InProgress`, `Done`, `NotApplicable`.

## Weryfikacja przed otwarciem każdego PR
- Uruchom: `dotnet build`, `dotnet test` oraz `npm run build` (i `npx ng test --watch=false`) we `frontend/`.
- Każdy PR musi aktualizować `docs/PROJECT_STATE.md`.
- W opisie PR zawsze podawaj: co zmieniono, sekcję `## Kryteria akceptacji` (AC-1..AC-N), jak przetestować ręcznie oraz wynik komend build/test.
- **Kryteria akceptacji dotyczą wyłącznie zmian w kodzie, zachowania aplikacji lub dokumentacji.** Nigdy nie dodawaj kryterium o wyniku checków CI (np. „pozostałe checki są zielone”): pilnuje ich branch protection, a `qa-verify` ich nie widzi.
- CI (`.github/workflows/ci.yml`) powtarza build i testy backendu oraz frontendu na każdym PR do `main`; job `sqlserver` uruchamia testy na SQL Server w kontenerze, a `docker` buduje obraz i robi smoke test. Dalej w tym samym przebiegu idą `opus-review` i `qa-verify`.
- Wyjątek: na komputerze właściciela Smart App Control blokuje uruchamianie lokalnie zbudowanych bibliotek .NET (błąd `0x800711C7`), także z `UseAppHost=false`, więc `dotnet test` i uruchomienie backendu działają tam tylko w CI albo w kontenerze. W takim przypadku napisz w opisie PR, że wynik pochodzi z CI.

## Zespół agentów
- Dwie ścieżki startu: lokalnie `/uni-pro-feature <opis potrzeby>` (główna, bez Issue) albo Issue z etykietą `analyze`, a po akceptacji `approved` (`.github/workflows/issue-flow.yml`).
- Nową lub niejasną potrzebę biznesową najpierw przekaż agentowi `system-analyst` (`.claude/agents/`) i zaczekaj na akceptację użytkownika. Poprawki oczywiste i drobne rób bez niego.
- Każdy PR do `main` przechodzi: `backend` i `frontend` → `opus-review` → `qa-verify`, który przy PASS dodaje etykietę `tested`.
- Poprawki (Wariant A): CI niczego nie poprawia i nie pushuje, robi to agent sesji, która otworzyła PR. Po otwarciu PR doczekaj końca przebiegu (po starcie checków `gh pr checks <numer> --watch` w tle) i przeczytaj komentarze `<!-- opus-code-review -->` i `<!-- qa-report -->`, także gdy wszystko jest zielone. Poprawki wypychaj na tę samą gałąź; pipeline rusza od nowa.
- `[BLOCKER]` i czerwony job: popraw albo uzasadnij w PR, dlaczego uwaga jest błędna.
- `[NIT]`: nie czerwieni pipeline'u, ale każdy PR ma dokładnie jedną rundę poprawek. Przy pierwszym przebiegu z uwagami `[NIT]` spróbuj poprawić wszystkie (razem z ewentualnymi BLOCKERami) i sprawdź build oraz testy. Dopisz w opisie PR sekcję `## Uwagi NIT`: każda uwaga jako „poprawione” albo „pominięte” z jednym zdaniem uzasadnienia. Najpierw opis (`gh pr edit`), potem push, bo review czyta opis z chwili startu. Gdy wszystko pomijasz, wystarczy sama zmiana opisu; pipeline nie reaguje na edycję opisu, więc komentarz review do następnego pusha pokazuje stan sprzed rundy.
- Sekcja `## Uwagi NIT` oznacza, że runda jest wykorzystana: `[NIT]` z kolejnych przebiegów nie poprawiaj. Nie dodawaj tej sekcji przy otwieraniu PR.
- Agent `qa-verifier` można dodatkowo uruchomić lokalnie.

## Uruchamianie
- Skille projektu (`.claude/skills/`): `/uni-pro-start` uruchamia aplikację w Dockerze i podaje link, `/uni-pro-stop` zamyka kontener i serwery dev. Gdy użytkownik prosi o uruchomienie lub zamknięcie aplikacji, użyj ich.
- Dev: `dotnet run --project backend --urls http://localhost:5241` oraz `cd frontend; npm start` (proxy `/api`).
- Docker (sandbox): `docker compose up --build`, aplikacja pod `http://localhost:8080`, zatrzymanie `docker compose down`. Testowa baza SQLite w `./data` (katalog w `.gitignore`).

## Język
- Komunikacja z użytkownikiem po polsku.
