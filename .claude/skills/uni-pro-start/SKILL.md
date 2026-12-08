---
name: uni-pro-start
description: Uruchamia lokalny sandbox UNI-PRO w Dockerze (docker compose), czeka aż wstanie, weryfikuje /api/health i stronę główną, i podaje klikalny link. Produkcja działa w Azure i ten skill jej nie dotyczy. Użyj, gdy użytkownik prosi o uruchomienie, start lub podgląd aplikacji UNI-PRO lokalnie.
---

# Uruchomienie UNI-PRO

Katalog repozytorium: `C:\CLAUDE\UNI-PRO`. Komendy w PowerShell. Komunikacja po polsku. To środowisko testowe: dane są jednorazowe i nie trafiają na produkcję (powiedz to, jeśli użytkownik chce pracować na prawdziwych danych).

1. Odśwież PATH, bo Docker mógł zostać zainstalowany po starcie sesji:
   `$env:Path = [Environment]::GetEnvironmentVariable('Path','Machine') + ';' + [Environment]::GetEnvironmentVariable('Path','User')`
2. Sprawdź, czy demon Dockera działa: `docker info --format '{{.ServerVersion}}'`.
   Jeśli nie odpowiada, powiedz użytkownikowi, żeby uruchomił Docker Desktop, i zatrzymaj się. Nie uruchamiaj Docker Desktop samodzielnie.
3. Przejdź do `C:\CLAUDE\UNI-PRO` i uruchom: `docker compose up --build -d`. Budowanie może potrwać kilka minut, użyj timeoutu do 600000 ms.
   Jeśli build się nie powiedzie, pokaż końcówkę logu i nie zgaduj poprawek bez pytania.
4. Poczekaj do kilkunastu sekund, aż kontener będzie `healthy`: `docker inspect --format '{{.State.Health.Status}}' uni-pro-unipro-1`.
5. Zweryfikuj:
   - `Invoke-WebRequest http://localhost:8080/api/health -UseBasicParsing` (oczekiwane 200 i `"status":"ok"`),
   - `Invoke-WebRequest http://localhost:8080/ -UseBasicParsing` (oczekiwane 200 i `<app-root`).
6. Jeśli `database` w odpowiedzi `/api/health` to `false`, powiedz o tym wprost. Zwykle znaczy to, że plik bazy w `./data` jeszcze nie powstał, a nie awarię aplikacji.
7. Na końcu podaj link, który użytkownik może kliknąć: [http://localhost:8080](http://localhost:8080), oraz [http://localhost:8080/api/health](http://localhost:8080/api/health). Dodaj jedną linię, że zatrzymanie robi `/uni-pro-stop`.

Domyślnie testowa baza w `data/` przetrwa restart. Usuń ją, gdy potrzebna jest czysta baza.
