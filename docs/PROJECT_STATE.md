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
| GET | `/api/health` | `{ status: "ok", database: bool }`, sprawdza dostępność bazy przez otwarcie połączenia (przy pierwszym wywołaniu tworzy pusty plik SQLite, jeśli go nie ma) |

Pozostałe ścieżki `/api/...` zwracają 404. Wszystko inne trafia do `index.html` (Angular SPA, pliki z `wwwroot`).

Lokalnie w trybie dev backend nasłuchuje na `http://localhost:5241`, w Dockerze na `http://localhost:8080`.

## Modele bazy
Brak. `AppDbContext` jest pusty, baza SQLite: `Data Source=unipro.db` (`ConnectionStrings:Default`). W Dockerze `Data Source=/app/data/unipro.db`. Katalog pliku bazy jest tworzony przy starcie, jeśli nie istnieje. Migracje EF jeszcze nie istnieją.

## Widoki frontendu
- Ekran startowy: sprawdza `/api/health` i pokazuje stan API. Frontend używa proxy `frontend/proxy.conf.json` do `http://localhost:5241`.

## Uruchamianie lokalnie
- Skille Claude Code: `/uni-pro-start` uruchamia aplikację w Dockerze, weryfikuje ją i podaje link; `/uni-pro-stop` zatrzymuje kontener i serwery dev (dane w `./data` zostają).
- Docker: `docker compose up --build`, potem `http://localhost:8080`; zatrzymanie `docker compose down`. Baza w `./data`.
- Backend (dev): `dotnet run --project backend --urls http://localhost:5241`
- Frontend (dev): `cd frontend; npm start`
- Uwaga: na Windows ze Smart App Control backend lokalnie nie wystartuje (blokada bibliotek, także z `UseAppHost=false`); wtedy użyj Dockera.
- Build i testy: `dotnet build`, `dotnet test`, `cd frontend; npm run build; npx ng test --watch=false`

## Status modułów
| Moduł | Status |
|---|---|
| Szkielet monorepo, `/api/health`, CI | gotowe |
| Specyfikacja wymagań (`docs/REQUIREMENTS.md`) | gotowe |
| Docker (obraz multi-stage, compose, smoke test w CI) | gotowe |
| Słowniki + seed + API (RF-1, RF-6 część API) | planowane |
| Zamówienia: model, CRUD, generowanie etapów i części (RF-2, RF-3) | planowane |
| Zbiorcza tabela produkcji (RF-4) | planowane |
| Tabela detali CNC (RF-5) | planowane |
| Panel słowników w UI (RF-6) | planowane |
| Lista obecności (RF-7) | planowane |
| Stylowanie marki, sticky, druk (RNF-2) | planowane, realizowane wraz z widokami |

## Plan podziału prac (małe, niezależne PR-y, wg `docs/REQUIREMENTS.md`)
1. Słowniki + seed + API: `FanType`, `CuttingPart`, `FanTypePart`, `ProductionStage`, migracje, idempotentny seed, endpointy odczytu, testy (RF-1, RNF-1).
2. Zamówienia: encja i CRUD, enum `TaskStatus`, automatyczne generowanie etapów i części CNC z `FanTypePart`, testy (RF-2, RF-3).
3. Zbiorcza tabela produkcji: widok, cykliczne przełączanie statusu przez PATCH, tooltipy, wyróżnienie pilnych (RF-4, RNF-2).
4. Tabela detali CNC: widok generowany ze słowników, filtr WP/WPM/Wszystkie, legenda (RF-5, RNF-2).
5. Panel słowników w UI (RF-6).
6. Lista obecności: pracownicy, widok miesięczny, statusy dnia, podsumowanie (RF-7).
