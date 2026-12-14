---
name: uni-pro-feature
description: Prowadzi nową potrzebę w UNI-PRO od analizy przez akceptację użytkownika do PR z kryteriami akceptacji, bez zakładania Issue. Użyj, gdy użytkownik wpisze /uni-pro-feature z opisem potrzeby.
argument-hint: <opis potrzeby>
---

# Nowa funkcja w UNI-PRO

Potrzeba: $ARGUMENTS

Komunikacja po polsku. Jeśli opis jest pusty, poproś o niego i zakończ.

## 1. Analiza
Uruchom subagenta `system-analyst` (model Opus) z opisem potrzeby. Poproś o:
- krótką specyfikację,
- analizę wpływu na bazę danych (czy potrzebna migracja i co stanie się z danymi produkcyjnymi),
- testowalne kryteria akceptacji AC-1, AC-2...,
- maksymalnie 3 konkretne pytania z proponowanymi odpowiedziami, jeśli coś jest niejasne.

## 2. Bramka użytkownika
Pokaż wynik i **zatrzymaj się**. Poproś wprost o odpowiedzi na pytania i akceptację planu. Przed akceptacją nie edytuj żadnego pliku w repozytorium, nie twórz gałęzi i nie commituj. Po uwagach popraw plan i poproś o akceptację ponownie.

## 3. Realizacja (po akceptacji)
1. `git fetch origin`, potem gałąź `claude/<krótka-nazwa>` z `origin/main`. Jeśli w katalogu są niezacommitowane zmiany albo ktoś inny na nim pracuje, użyj osobnego `git worktree`.
2. Zaktualizuj `docs/REQUIREMENTS.md` i `docs/PROJECT_STATE.md`.
3. Zaimplementuj zmianę zgodnie z `CLAUDE.md`.
4. Build i testy. Lokalnie backend blokuje Smart App Control, więc uruchom go w kontenerze SDK (komenda w `.claude/agents/qa-verifier.md`). Lokalne kontenery i `data` to sandbox, który wolno resetować; nigdy nie łącz się z produkcją w Azure.
5. Commit, push i PR do `main`.

## 4. Po pipeline'ie
Poczekaj na koniec przebiegu, przeczytaj komentarze review i QA i wykonaj rundę poprawek według `CLAUDE.md`, sekcja „Zespół agentów”: `[BLOCKER]` i czerwone joby obowiązkowo, `[NIT]` dokładnie w jednej rundzie z sekcją `## Uwagi NIT` w opisie PR. Na koniec powiedz użytkownikowi, co poprawiono, co pominięto i dlaczego.

## Opis PR
```markdown
## Co zmieniono
...

## Kryteria akceptacji
- AC-1: ...
- AC-2: ...

## Jak przetestować ręcznie
...

## Build i testy
...
```

Sekcja `## Kryteria akceptacji` jest obowiązkowa: z niej czyta job `qa-verify`. Podaj też realizowane wymagania (RF, RNF). Kryteria akceptacji dotyczą wyłącznie zmian w kodzie, zachowania aplikacji lub dokumentacji. Nigdy nie dodawaj kryterium o wyniku checków CI (np. „pozostałe checki są zielone”): pilnuje ich branch protection, a `qa-verify` ich nie widzi.
