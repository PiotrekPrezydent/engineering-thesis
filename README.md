# engineering-thesis

## Uruchomienie lokalne

Wymagania: .NET SDK 10 i Windows PowerShell 5.1 lub nowszy. Wszystkie skrypty są w `Dara/scripts` i działają z dowolnego folderu.
Gdy Windows blokuje niepodpisane skrypty (domyślna polityka `Restricted`), uruchamiaj je przez
`powershell -ExecutionPolicy Bypass -File Dara/scripts/<skrypt>.ps1 <argumenty>`; polityka systemu się nie zmienia.

1. Backend: `Dara/scripts/run-api.ps1`. Skrypt sam przygotowuje plik `Dara/src/Api/Dara.Api/.env` (sekrety są losowane, istniejące wartości zostają) i uruchamia API pod `http://localhost:5273` z seedem z folderu `Dara/seeds/default` (flaga API `--seed <folder>`). `-Seed <folder>` wskazuje inny folder seedów, `-NoSeed` startuje API bez danych.
2. Panel konta: `http://localhost:5273/` (stary adres `/panel/` przekierowuje tutaj). Konta `bob` i `room-101` są z seeda, hasło jest w `.env`, klucz `Seed__UserPassword`.
3. Plan bez klucza modelu: dostawca `dev` (tylko w środowisku Development) planuje bez klucza. Wiadomość grupy ma postać `/prompt <nazwa narzędzia> <json>`, np. `/prompt BobLaptop_Files_ListFiles {"pattern":"*"}`; błąd każdego innego polecenia wypisuje nazwy narzędzi. Prawdziwy klucz modelu wklej w ustawieniach agenta grupy w panelu.
4. Klienci konsolowi, każdy w osobnym terminalu: `Dara/scripts/run-client.ps1 -Client Bob-Phone` i `Dara/scripts/run-client.ps1 -Client Bob-Laptop`. Nowego klienta rejestruje `Dara/scripts/run-client.ps1 -New -Name <nazwa>`.

Dane są tylko w pamięci: po restarcie backendu z seedem wszystko (konta, klienci, grupy) powstaje od nowa, więc klientów uruchom ponownie skryptem.

DevTools, wszystko z jednego miejsca: `dotnet run --project Dara/tools/Dara.DevTools` (po zbudowaniu solucji). Menu przyjmuje numer albo nazwę komendy:
`start-server` (sprawdza `.env` i port, uruchamia API pod `dotnet watch` w nowym oknie), `start-client-cli` (klient konta z listy serwera albo nowy, w nowym oknie, z instancją `dt-<nazwa>`, którą DevTools usuwa po zamknięciu klienta),
`processes` (stan, restart, stop), `reload-clients` (przebudowa klienta i restart klientów, też po restarcie serwera), `plugins` (wywołanie jednej funkcji wtyczki z `Dara/artifacts/plugins`, argumenty z menu).
`q` zamyka wszystko, co DevTools uruchomił.

Opcjonalnie profil `https` (`https://localhost:7105`) działa po jednorazowym `dotnet dev-certs https --trust`.
