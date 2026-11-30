# UNI-PRO: zasady pracy

## Strategia: trunk-based development
- Jedyna długo żyjąca gałąź to `main`. Nie twórz gałęzi `develop`, `release` itp.
- Pracuj na krótko żyjących gałęziach (`claude/...`), małe zmiany, jeden cel na PR.
- Po zakończeniu pracy **od razu otwórz pull request do `main`** (`gh pr create --base main`), bez czekania na prośbę.
- Tytuł PR: krótki i opisowy. W opisie podaj, co zmieniono i `Closes #<numer issue>`.
- Nie pushuj bezpośrednio do `main` i nie merguj własnych PR-ów.
- Nie dodawaj martwego kodu ani flag na zapas; niedokończone funkcje chowaj za flagą, a nie na długiej gałęzi.

## Język
- Komunikacja z użytkownikiem po polsku.
