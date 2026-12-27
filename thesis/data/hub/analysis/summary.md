# Seria 29819e2c

Początek 2026-12-27 16:33 UTC, wersja kodu `ceb536a129aca5fdaa2ac185bd08f8bda58833f0` (Release), SQL Server LocalDB, Express Edition (64-bit) 17.0.4025.3, ziarno kolejności 825928169, uruchomień programu 1.

Komputer: AMD64 Family 25 Model 116 Stepping 1, AuthenticAMD, procesorów logicznych 12, pamięć 15,2 GB, Microsoft Windows 10.0.26300, .NET 10.0.16.

## Opóźnienie rozgłaszania

| N | Tempo [1/s] | Biegi | Mediana [ms] (min-max z biegów) | p95 [ms] | Maksimum [ms] | Utracone sygnały | Najdłuższa kolejka |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 2 | 1 | 5 | 17,4 (16,7-17,6) | 19,2 | 36,2 | 0 | 0 |
| 10 | 1 | 5 | 17,3 (16,4-17,9) | 19,3 | 34,9 | 0 | 0 |
| 25 | 1 | 5 | 17,7 (16,9-18,0) | 20,4 | 40,6 | 0 | 0 |
| 50 | 1 | 5 | 17,7 (17,3-17,8) | 20,4 | 41,2 | 0 | 1 |
| 100 | 1 | 5 | 18,7 (18,3-18,7) | 24,4 | 84,7 | 0 | 1 |
| 25 | 5 | 5 | 8,7 (7,9-9,1) | 10,6 | 34,1 | 0 | 0 |
| 25 | 10 | 5 | 8,8 (7,8-9,3) | 11,2 | 34,1 | 0 | 1 |
| 25 | 20 | 5 | 8,3 (7,8-8,4) | 10,8 | 286,4 | 0 | 1 |
| 25 | 50 | 5 | 7,1 (7,1-7,2) | 9,4 | 40,9 | 0 | 1 |

Opóźnienie wiadomości: od planowanej chwili wysłania do sygnału u ostatniego odbiorcy. Mediana i p95 to mediany z wartości biegów, maksimum i kolejka to największe wartości ze wszystkich biegów, straty to suma.

## Etapy i kontrola pomiaru

| N | Tempo [1/s] | Odbiorca, mediana [ms] | Odpowiedź HTTP, mediana [ms] | Skrzynka nadawcza, mediana [ms] | Spóźnienie nadawcy, maks. [ms] | Nieprzyjęte wiadomości | Nieznane sygnały | Rozłączenia |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2 | 1 | 17,4 | 15,1 | 12,8 | 2,7 | 0 | 0 | 0 |
| 10 | 1 | 17,3 | 14,6 | 12,8 | 1,4 | 0 | 0 | 0 |
| 25 | 1 | 17,7 | 14,6 | 12,7 | 2,5 | 0 | 0 | 0 |
| 50 | 1 | 17,6 | 14,2 | 12,6 | 2,1 | 0 | 0 | 0 |
| 100 | 1 | 18,6 | 14,2 | 12,9 | 14,1 | 0 | 0 | 0 |
| 25 | 5 | 8,7 | 6,0 | 3,9 | 0,1 | 0 | 0 | 0 |
| 25 | 10 | 8,8 | 6,0 | 3,9 | 0,1 | 0 | 0 | 0 |
| 25 | 20 | 8,3 | 5,6 | 3,6 | 31,8 | 0 | 0 | 0 |
| 25 | 50 | 7,1 | 4,4 | 3,4 | 2,7 | 0 | 0 | 0 |

## Stabilność w czasie biegu

| N | Tempo [1/s] | Pierwsza ćwiartka, mediana [ms] | Ostatnia ćwiartka, mediana [ms] | Zmiana [%] (skrajne biegi) | Biegi stabilne |
| --- | --- | --- | --- | --- | --- |
| 2 | 1 | 17,9 | 17,3 | -2,8 (od -4,3 do -1,9) | 5 z 5 |
| 10 | 1 | 17,7 | 17,1 | -2,1 (od -7,9 do 0,2) | 5 z 5 |
| 25 | 1 | 17,6 | 17,7 | 0,6 (od -4,9 do 5,8) | 5 z 5 |
| 50 | 1 | 17,2 | 18,1 | 5,0 (od -2,4 do 8,4) | 5 z 5 |
| 100 | 1 | 18,4 | 18,4 | -0,8 (od -4,9 do 2,4) | 5 z 5 |
| 25 | 5 | 8,8 | 8,7 | 1,7 (od -3,7 do 6,5) | 5 z 5 |
| 25 | 10 | 8,7 | 8,8 | 1,1 (od -2,3 do 6,4) | 5 z 5 |
| 25 | 20 | 8,4 | 8,3 | -0,1 (od -7,5 do 1,8) | 5 z 5 |
| 25 | 50 | 7,1 | 7,1 | 0,0 (od -3,2 do 1,5) | 5 z 5 |

Ćwiartki to kolejne wiadomości pomiaru, bez rozgrzewki. Bieg jest stabilny, gdy mediany pierwszej i ostatniej ćwiartki różnią się najwyżej o 20%. Spadek we wszystkich biegach oznacza za krótką rozgrzewkę, wzrost rosnącą zaległość, a zmiana w pojedynczym biegu zwykle inną pracę komputera w tym czasie.
