# Seria 32ce0c2a

Początek 2026-12-27 16:31 UTC, wersja kodu `ceb536a129aca5fdaa2ac185bd08f8bda58833f0` (Release), SQL Server LocalDB, Express Edition (64-bit) 17.0.4025.3, ziarno kolejności 509206646, uruchomień programu 1.

Komputer: AMD64 Family 25 Model 116 Stepping 1, AuthenticAMD, procesorów logicznych 12, pamięć 15,2 GB, Microsoft Windows 10.0.26300, .NET 10.0.16.

## Poprawność planów: dev:dev

| Kategoria | Próby | Poprawne | Odsetek i przedział 95% | pass^1 | pass^3 | pass^5 | Polecenia zawsze poprawne | Przekroczony czas | Błędy dostawcy |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| A jedno wywołanie | 20 | 20 | 100,0% (83,9-100,0) | 1,00 | 1,00 | 1,00 | 4 z 4 | 0 | 0 |
| D wybór urządzenia | 10 | 10 | 100,0% (72,2-100,0) | 1,00 | 1,00 | 1,00 | 2 z 2 | 0 | 0 |
| Razem | 30 | 30 | 100,0% (88,6-100,0) | 1,00 | 1,00 | 1,00 | 6 z 6 | 0 | 0 |

Przekroczony czas to brak planu w limicie serwera i liczy się jako nieudana próba. Błędy dostawcy (sieć, limit zapytań, awaria) są poza próbami. pass^k liczą tylko polecenia z co najmniej k próbami.

Przedział Wilsona zakłada niezależne próby, a próby to powtórzenia tych samych poleceń. Dotyczy więc powtarzania tego zestawu poleceń, a nie innych poleceń; różnice między poleceniami pokazują pass^k i kolumna poleceń zawsze poprawnych.

## Klasy prób (dane wykresu są w classes.csv)

| Model | provider_error | timeout | no_plan | wrong_device | wrong_function | step_count | wrong_argument | correct |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| dev:dev | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 30 |

## Koszt planowania

| Model | Próby | Planowanie, mediana [s] | Planowanie, p95 [s] | Tokeny wejścia, średnia | Tokeny wyjścia, średnia | Przekroczony czas | Błędy dostawcy (poza statystyką) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| dev:dev | 30 | 0,051 | 0,068 | nie dotyczy | nie dotyczy | 0 | 0 |

Próba z przekroczonym czasem wchodzi do mediany i p95 z czasem do przerwania, więc jej prawdziwy czas byłby dłuższy. Średnie tokenów jej nie obejmują, bo serwer nie zna tokenów przerwanej odpowiedzi.
