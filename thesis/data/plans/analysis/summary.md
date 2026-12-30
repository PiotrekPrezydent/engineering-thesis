# Seria 33d3c8da

Początek 2026-12-27 20:20 UTC, wersja kodu `16c721b0906dc01bb32aee1d5d872860a9c2557b` (Release), SQL Server LocalDB, Express Edition (64-bit) 17.0.4025.3, ziarno kolejności 897066359, uruchomień programu 2.

Komputer: AMD64 Family 25 Model 116 Stepping 1, AuthenticAMD, procesorów logicznych 12, pamięć 15,2 GB, Microsoft Windows 10.0.26300, .NET 10.0.16.

## Poprawność planów: google:gemini-3.1-flash-lite

| Kategoria | Próby | Poprawne | Odsetek i przedział 95% | pass^1 | pass^3 | pass^5 | Polecenia zawsze poprawne | Przekroczony czas | Błędy dostawcy |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| A jedno wywołanie | 40 | 30 | 75,0% (59,8-85,8) | 0,75 | 0,75 | 0,75 | 3 z 4 | 0 | 0 |
| B niezależne | 40 | 40 | 100,0% (91,2-100,0) | 1,00 | 1,00 | 1,00 | 4 z 4 | 0 | 0 |
| C zależne | 40 | 29 | 72,5% (57,2-83,9) | 0,73 | 0,68 | 0,63 | 2 z 4 | 0 | 2 |
| D wybór urządzenia | 40 | 20 | 50,0% (35,2-64,8) | 0,50 | 0,50 | 0,50 | 2 z 4 | 0 | 0 |
| E brak funkcji | 40 | 29 | 72,5% (57,2-83,9) | 0,73 | 0,68 | 0,63 | 2 z 4 | 0 | 0 |
| Razem | 200 | 148 | 74,0% (67,5-79,6) | 0,74 | 0,72 | 0,70 | 13 z 20 | 0 | 2 |

## Poprawność planów: google:gemini-3.5-flash-lite

| Kategoria | Próby | Poprawne | Odsetek i przedział 95% | pass^1 | pass^3 | pass^5 | Polecenia zawsze poprawne | Przekroczony czas | Błędy dostawcy |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| A jedno wywołanie | 40 | 29 | 72,5% (57,2-83,9) | 0,73 | 0,68 | 0,63 | 2 z 4 | 0 | 1 |
| B niezależne | 40 | 28 | 70,0% (54,6-81,9) | 0,70 | 0,60 | 0,50 | 1 z 4 | 0 | 1 |
| C zależne | 40 | 10 | 25,0% (14,2-40,2) | 0,25 | 0,25 | 0,25 | 1 z 4 | 0 | 2 |
| D wybór urządzenia | 40 | 18 | 45,0% (30,7-60,2) | 0,45 | 0,32 | 0,27 | 1 z 4 | 0 | 0 |
| E brak funkcji | 40 | 36 | 90,0% (76,9-96,0) | 0,90 | 0,79 | 0,76 | 3 z 4 | 0 | 0 |
| Razem | 200 | 121 | 60,5% (53,6-67,0) | 0,61 | 0,53 | 0,48 | 8 z 20 | 0 | 4 |

Przekroczony czas to brak planu w limicie serwera i liczy się jako nieudana próba. Błędy dostawcy (sieć, limit zapytań, awaria) są poza próbami, a polecenie wysłano wtedy jeszcze raz; liczba obejmuje też wykonania planów. pass^k liczą tylko polecenia z co najmniej k próbami.

Przedział Wilsona zakłada niezależne próby, a próby to powtórzenia tych samych poleceń. Dotyczy więc powtarzania tego zestawu poleceń, a nie innych poleceń; różnice między poleceniami pokazują pass^k i kolumna poleceń zawsze poprawnych.

## Klasy prób (dane wykresu są w classes.csv)

| Model | timeout | no_plan | wrong_device | wrong_function | step_count | wrong_argument | correct |
| --- | --- | --- | --- | --- | --- | --- | --- |
| google:gemini-3.1-flash-lite | 0 | 9 | 0 | 0 | 31 | 12 | 148 |
| google:gemini-3.5-flash-lite | 0 | 0 | 6 | 0 | 31 | 42 | 121 |

## Koszt planowania

| Model | Próby | Planowanie, mediana [s] | Planowanie, p95 [s] | Tokeny wejścia, średnia | Tokeny wyjścia, średnia | Przekroczony czas | Błędy dostawcy (poza statystyką) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| google:gemini-3.1-flash-lite | 200 | 1,377 | 6,925 | 13639 | 59 | 0 | 2 |
| google:gemini-3.5-flash-lite | 200 | 1,827 | 4,925 | 13551 | 64 | 0 | 4 |

Próba z przekroczonym czasem wchodzi do mediany i p95 z czasem do przerwania, więc jej prawdziwy czas byłby dłuższy. Średnie tokenów jej nie obejmują, bo serwer nie zna tokenów przerwanej odpowiedzi.

## Wykonania planów

| Polecenie | Model | Klasa planu | Stan | Planowanie [s] | Wykonanie [s] |
| --- | --- | --- | --- | --- | --- |
| B1 | google:gemini-3.1-flash-lite | correct | Completed | 1,196 | 0,077 |
| B1 | google:gemini-3.5-flash-lite | step_count | Completed | 14,608 | 0,477 |
| B2 | google:gemini-3.1-flash-lite | correct | Completed | 1,238 | 0,871 |
| B2 | google:gemini-3.5-flash-lite | correct | Completed | 2,374 | 0,881 |
| B3 | google:gemini-3.1-flash-lite | correct | Completed | 1,190 | 0,088 |
| B3 | google:gemini-3.5-flash-lite | step_count | Completed | 3,639 | 0,152 |
| B4 | google:gemini-3.1-flash-lite | correct | Completed | 1,133 | 0,084 |
| B4 | google:gemini-3.5-flash-lite | correct | Completed | 3,726 | 0,144 |
| C1 | google:gemini-3.1-flash-lite | no_plan | PlanGenerationFailed | 2,452 | - |
| C1 | google:gemini-3.5-flash-lite | correct | Completed | 10,711 | 1,012 |
| C2 | google:gemini-3.1-flash-lite | correct | Completed | 1,218 | 0,072 |
| C2 | google:gemini-3.5-flash-lite | correct | Completed | 2,069 | 0,273 |
| C3 | google:gemini-3.1-flash-lite | correct | Failed | 1,238 | 0,114 |
| C3 | google:gemini-3.5-flash-lite | wrong_argument | Completed | 2,940 | 0,522 |
| C4 | google:gemini-3.1-flash-lite | correct | Completed | 1,757 | 0,125 |
| C4 | google:gemini-3.5-flash-lite | wrong_argument | Completed | 7,297 | 0,102 |
