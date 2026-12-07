# UNI-PRO: zasady pracy

Wewnętrzna aplikacja MVP dla firmy produkującej wentylatory przemysłowe (zamówienia, tabela produkcji, lista obecności).

## Wymagania
- Specyfikacja wymagań (RF i RNF) jest w `docs/REQUIREMENTS.md`. Przed każdym PR zweryfikuj zgodność zmian z tym dokumentem i w opisie PR wskaż, które wymagania (np. RF-2, RNF-1) PR realizuje.
- Jeśli zmiana wymaga odstępstwa od wymagań albo dokument jest niejednoznaczny, zgłoś to w opisie PR zamiast zgadywać.

## Strategia: trunk-based development
- Jedyna długo żyjąca gałąź to `main`. Nie twórz gałęzi `develop`, `release` itp.
- Pracuj na krótko żyjących gałęziach (`claude/...`), małe zmiany, jeden cel na PR.
- Po zakończeniu pracy **od razu otwórz pull request do `main`** (`gh pr create --base main`), bez czekania na prośbę.
- PR-y są mergowane przez **Squash and merge**, więc tytuł PR-a staje się docelowym komunikatem commita na `main`: musi być zwięzły i opisowy.
- Tytuł PR: krótki i opisowy. W opisie podaj, co zmieniono i `Closes #<numer issue>`.
- Nie pushuj bezpośrednio do `main` i nie merguj własnych PR-ów. `main` wymaga PR-a i zielonych checków `backend`, `frontend` i `migration-guard`; approve nie jest wymagany.
- Nie dodawaj martwego kodu ani flag na zapas; niedokończone funkcje chowaj za flagą, a nie na długiej gałęzi.

## Stack
- Backend: .NET (Web API), EF Core + SQLite, prosta architektura bez over-engineeringu. Kod w `backend/`, testy w `backend.Tests/`.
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
- CI (`.github/workflows/ci.yml`) powtarza build i testy backendu oraz frontendu na każdym PR do `main`, a job `docker` buduje obraz i robi smoke test kontenera. Dalej w tym samym przebiegu idą `opus-review` i `qa-verify`.
- Wyjątek: na komputerze właściciela Smart App Control blokuje uruchamianie lokalnie zbudowanych bibliotek .NET (błąd `0x800711C7`), także z `UseAppHost=false`, więc `dotnet test` i uruchomienie backendu działają tam tylko w CI albo w kontenerze. W takim przypadku napisz w opisie PR, że wynik pochodzi z CI.

## Zespół agentów
- Dwie ścieżki startu: lokalnie `/uni-pro-feature <opis potrzeby>` (główna, bez Issue) albo Issue z etykietą `analyze`, a po akceptacji `approved` (`.github/workflows/issue-flow.yml`).
- Nową lub niejasną potrzebę biznesową najpierw przekaż agentowi `system-analyst` (`.claude/agents/`) i zaczekaj na akceptację użytkownika. Poprawki oczywiste i drobne rób bez niego.
- Każdy PR do `main` przechodzi: `backend` i `frontend` → `opus-review` → `qa-verify`, który przy PASS dodaje etykietę `tested`.
- Poprawki (Wariant A): nic nie naprawia się samo. Po czerwonym jobie przeczytaj komentarz `<!-- opus-code-review -->` albo `<!-- qa-report -->`, popraw na tej samej gałęzi i wypchnij; pipeline rusza od nowa. `[BLOCKER]` popraw albo uzasadnij w PR, dlaczego jest błędny; `[NIT]` jest opcjonalny.
- Agent `qa-verifier` można dodatkowo uruchomić lokalnie.

## Uruchamianie
- Skille projektu (`.claude/skills/`): `/uni-pro-start` uruchamia aplikację w Dockerze i podaje link, `/uni-pro-stop` zamyka kontener i serwery dev. Gdy użytkownik prosi o uruchomienie lub zamknięcie aplikacji, użyj ich.
- Dev: `dotnet run --project backend --urls http://localhost:5241` oraz `cd frontend; npm start` (proxy `/api`).
- Docker: `docker compose up --build`, aplikacja pod `http://localhost:8080`, zatrzymanie `docker compose down`. Baza SQLite w `./data` (katalog w `.gitignore`).

## Język
- Komunikacja z użytkownikiem po polsku.
