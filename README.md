# UNI-PRO

UNI-PRO to projekt rozwijany w repozytorium `Seroth96/UNI-PRO`. Repozytorium jest na wczesnym etapie, a jego automatyzacja opiera się na GitHub Actions i asystencie Claude, który reaguje na zgłoszenia i komentarze.

## Struktura repo

```text
.
├── .github/
│   └── workflows/
│       └── claude.yml   # workflow uruchamiający Claude po wzmiance @claude
└── README.md            # opis projektu (ten plik)
```

## Jak wspolpracowac

1. Zgłoś pomysł lub błąd, zakładając nowy issue.
2. Aby poprosić o zmianę przez asystenta, dodaj w issue lub w pull requeście komentarz zaczynający się od `@claude` i opisz, co trzeba zrobić.
3. Zmiany trafiają do repozytorium przez pull requesty. Nie commituj bezpośrednio do `main`.
4. Opisz w pull requeście, co się zmieniło i dlaczego, oraz powiąż go z issue (np. `Closes #1`).
5. Poczekaj na review przed scaleniem.
