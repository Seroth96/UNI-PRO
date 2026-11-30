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
| Szkielet monorepo, `/api/health`, CI | gotowe (PR #1 MVP) |
| Modele bazy + CRUD zamówień | planowane |
| UI listy zamówień i etapów głównych | planowane |
| Tabela detali CNC | planowane |
| Moduł listy obecności | planowane |

## Plan podziału prac (małe, niezależne PR-y)
1. Modele bazy + CRUD zamówień: encja zamówienia (LP, Typ/Model/Usługa, Wariant WP/WPM/Usługa, Firma, Ilość, Termin, Priorytet, Notatka do silnika), enum stanu (`Todo`, `InProgress`, `Done`, `NotApplicable`), etapy główne (W, Pst, Sp, Mal/Śr, Wy, Sil, M, GOT), migracja EF, endpointy CRUD, testy.
2. UI listy zamówień i etapów głównych: tabela zbiorcza, cykliczne przełączanie stanu etapu po kliknięciu.
3. Tabela detali CNC: encja detalu podpięta do zamówienia, pełna legenda skrótów dla WP/WPM, endpointy, UI.
4. Moduł listy obecności: pracownicy, widok miesięczny, statusy dnia (Obecny, Urlop, L4, Nieobecny, godziny/nadgodziny).
