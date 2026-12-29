# Wyniki pomiarów z rozdziału 5

Pliki tworzy program `Dara/tools/Dara.Measurements`, a `plans/analysis/effect.csv` skrypt `effect.mjs` z tego samego folderu.
Kolumny rozdziela przecinek, część dziesiętną kropka, a czasy podano w milisekundach. Każda próba i każda wiadomość ma swój
wiersz, więc liczby z tabel można policzyć od nowa.

## `hub`: opóźnienie rozgłaszania

Wspólne kolumny: `series` (A: liczba odbiorców, B: tempo wysyłania), `n` (odbiorcy), `rate` (wiadomości na sekundę), `run`
(numer biegu), `message_no` (numer wiadomości w biegu).

| Plik | Wiersz | Najważniejsze kolumny |
| --- | --- | --- |
| `hub-messages.csv` | wiadomość | `latency_ms`: od planowanej chwili wysłania do sygnału u ostatniego odbiorcy; `http_ms`: do odpowiedzi serwera; `sender_lag_ms`: spóźnienie nadawcy; `received`: liczba odbiorców, którzy dostali sygnał |
| `hub-outbox.csv` | wiadomość | `outbox_ms`: czas w skrzynce nadawczej |
| `hub-queue.csv` | odczyt kolejki | `at_ms`: chwila odczytu względem początku liczonych wiadomości, ujemna podczas rozgrzewki; `length`: długość kolejki sygnałów |
| `hub-runs.csv` | bieg | liczba wiadomości, błędów, utraconych i nieznanych sygnałów oraz rozłączeń |
| `analysis/runs.csv` | bieg | mediany i percentyle, z których powstała tabela opóźnień |
| `analysis/boxplot.csv` | liczba odbiorców | kwartyle i wartości odstające |
| `analysis/summary.md` | | gotowe tabele, wersja kodu i opis komputera |

## `plans`: ocena planów

`run_id` łączy próbę we wszystkich plikach, a `prompt_id` to numer polecenia z załącznika „Zestaw poleceń” (A1-E4).

| Plik | Wiersz | Najważniejsze kolumny |
| --- | --- | --- |
| `plans.csv` | próba | `steps_json`: kroki planu; `class`: wynik porównania z kluczem |
| `plan-times.csv` | próba | `planning_ms`: czas planowania; `input_tokens`, `output_tokens`: zużycie tokenów |
| `executions.csv` | plan wykonany do końca | `answer`: odpowiedź agenta; `execution_ms`: czas od zatwierdzenia do końca |
| `provider-errors.csv` | błąd usługi dostawcy | takie wywołania nie są próbami i zostały powtórzone |
| `analysis/classes.csv` | model, kategoria i klasa | `count` z `attempts` prób |
| `analysis/effect.csv` | próba | `expected_effect`: czy plan ma oczekiwany skutek |
| `analysis/summary.md` | | gotowe tabele, wersja kodu i ustawienia serii |

Klasy: `correct` (zgodny z kluczem), `step_count` (inna liczba kroków, w tych wynikach zawsze krok zbędny), `wrong_argument`,
`wrong_device`, `wrong_function`, `no_plan`, `timeout`.

Drugą miarę i przedziały liczy od nowa polecenie:

```powershell
node thesis/data/plans/analysis/effect.mjs
```

Losowanie poleceń ma stałe ziarno równe 1, więc wynik jest za każdym razem taki sam.

## Scenariusze

`scenarios/checks.csv` zawiera jeden wiersz na sprawdzenie scenariusza z podrozdziału 5.2: wersję kodu, model, numer
scenariusza i powtórzenia, sprawdzaną rzecz, wynik (`passed`, `failed`, `no plan`) i to, co zwrócił system. Plik zapisuje skrypt z
folderu `thesis/scenarios`.
