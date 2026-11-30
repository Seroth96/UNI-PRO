# UNI-PRO

UNI-PRO to projekt rozwijany w repozytorium `Seroth96/UNI-PRO`. Repozytorium jest na wczesnym etapie, a zmiany powstają w małych, krótkich iteracjach, także z pomocą Claude Code.

## Struktura repo

- `README.md` – opis projektu i zasady współpracy.
- `CLAUDE.md` – zasady pracy (trunk-based development, język komunikacji) obowiązujące także Claude.
- `.github/CODEOWNERS` – właściciele kodu; wymagane jest zatwierdzenie przez właściciela.
- `.github/workflows/claude.yml` – workflow GitHub Actions uruchamiający Claude po wzmiance `@claude`.

## Jak współpracować

1. Jedyną długo żyjącą gałęzią jest `main` (trunk-based development). Nie twórz gałęzi `develop`, `release` itp.
2. Pracuj na krótko żyjących gałęziach (np. `claude/...`), w małych zmianach i z jednym celem na PR.
3. Nie pushuj bezpośrednio do `main` – otwórz pull request do `main`.
4. Tytuł PR powinien być krótki i opisowy. W opisie podaj, co zmieniono, oraz `Closes #<numer issue>`.
5. PR wymaga zatwierdzenia przez właściciela (zob. `CODEOWNERS`); nie merguj własnych PR-ów.
6. Niedokończone funkcje chowaj za flagą, nie na długiej gałęzi.
7. Komunikacja w projekcie odbywa się po polsku.
