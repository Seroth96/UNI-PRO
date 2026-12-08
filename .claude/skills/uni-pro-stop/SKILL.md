---
name: uni-pro-stop
description: Zatrzymuje lokalny sandbox UNI-PRO: kontener Dockera (docker compose down) oraz ewentualne serwery deweloperskie (dotnet run, npm start). Testowa baza w ./data zostaje. Nie dotyczy produkcji w Azure. Użyj, gdy użytkownik prosi o zamknięcie, zatrzymanie lub wyłączenie lokalnej aplikacji UNI-PRO.
---

# Zamknięcie UNI-PRO

Katalog repozytorium: `C:\CLAUDE\UNI-PRO`. Komendy w PowerShell. Komunikacja po polsku.

1. Odśwież PATH:
   `$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')`
2. Zatrzymaj i usuń kontener (bez usuwania danych): w `C:\CLAUDE\UNI-PRO` uruchom `docker compose down`.
   Bez prośby o reset zostaw `data/` (testowa baza SQLite); przy resecie można ją usunąć.
   Jeśli demon Dockera nie odpowiada, odnotuj to i przejdź dalej.
3. Zatrzymaj serwery deweloperskie, jeśli działają. Sprawdź, co nasłuchuje na portach dev:
   `Get-NetTCPConnection -State Listen -LocalPort 5241,4200 -ErrorAction SilentlyContinue | Select-Object LocalPort,OwningProcess`
   Dla każdego znalezionego procesu sprawdź nazwę (`Get-Process -Id <id>`). Zatrzymaj (`Stop-Process -Id <id>`) tylko procesy `dotnet` i `node`.
   Jeśli proces ma inną nazwę, nie zabijaj go, tylko wypisz go użytkownikowi.
4. Zweryfikuj, że nic nie zostało:
   - `docker compose ps -a` jest puste,
   - porty 8080, 5241 i 4200 nie mają procesów nasłuchujących (`Get-NetTCPConnection -State Listen -LocalPort 8080,5241,4200 -ErrorAction SilentlyContinue`).
5. Zgłoś krótko, co zostało zatrzymane, a czego nie było. Napisz, czy testowa baza w `data/` została, i że ponowne uruchomienie robi `/uni-pro-start`.

Nie zamykaj Docker Desktop ani innych aplikacji użytkownika, chyba że o to poprosi.
