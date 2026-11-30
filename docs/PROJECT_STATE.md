# UNI-PRO: stan projektu

Źródło prawdy o stanie projektu. Każdy PR musi aktualizować ten plik.

## Struktura folderów
```
.github/workflows/claude.yml   akcja @claude (issue, komentarze, PR)
.github/workflows/ci.yml       build i testy backendu oraz frontendu
.github/CODEOWNERS             właściciel: @Seroth96
backend/                       .NET Web API (EF Core + SQLite)
backend.Tests/                 testy xunit (WebApplicationFactory)
frontend/                      Angular (standalone, Signals)
docs/PROJECT_STATE.md          ten plik
docs/REQUIREMENTS.md           specyfikacja wymagań (RF i RNF)
CLAUDE.md                      zasady pracy
UniPro.slnx                    rozwiązanie .NET
```

## Endpointy API
| Metoda | Ścieżka | Opis |
|---|---|---|
| GET | `/api/health` | `{ status: "ok", database: bool }`, sprawdza dostępność bazy |

Lokalnie backend nasłuchuje na `http://localhost:5241`.

## Modele bazy
Brak. `AppDbContext` jest pusty, baza SQLite: `Data Source=unipro.db` (`ConnectionStrings:Default`).

## Widoki frontendu
- Ekran startowy: sprawdza `/api/health` i pokazuje stan API. Frontend używa proxy `frontend/proxy.conf.json` do `http://localhost:5241`.

## Uruchamianie lokalnie
- Backend: `dotnet run --project backend --urls http://localhost:5241`
- Frontend: `cd frontend; npm start`
- Build i testy: `dotnet build`, `dotnet test`, `cd frontend; npm run build; npx ng test --watch=false`

## Status modułów
| Moduł | Status |
|---|---|
| Szkielet monorepo, `/api/health`, CI | gotowe |
| Specyfikacja wymagań (`docs/REQUIREMENTS.md`) | gotowe |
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
