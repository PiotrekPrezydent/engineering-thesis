# engineering-thesis

## Uruchomienie lokalne

Wymagania: .NET SDK 10, Docker (Docker Desktop z kontenerami Linux) i Windows PowerShell 5.1 lub nowszy. Wszystkie skrypty są w `Dara/scripts` i działają z dowolnego folderu.
Gdy Windows blokuje niepodpisane skrypty (domyślna polityka `Restricted`), uruchamiaj je przez
`powershell -ExecutionPolicy Bypass -File Dara/scripts/<skrypt>.ps1 <argumenty>`; polityka systemu się nie zmienia.

1. Backend: `Dara/scripts/run-api.ps1`. Skrypt sam przygotowuje plik `Dara/src/Api/Dara.Api/.env` (sekrety, hasło `sa` SQL Servera i `ConnectionStrings__Dara` są losowane, istniejące wartości zostają), uruchamia SQL Server 2022 z `Dara/docker-compose.yml`, potem `Dara/tools/Dara.MigrationService` (migracje pięciu baz `Dara_<Moduł>` i, gdy baza kont jest pusta, seed) i na końcu API pod `http://localhost:5273`. `-Reset` zaczyna od pustych baz.
2. Panel konta: `http://localhost:5273/` (stary adres `/panel/` przekierowuje tutaj). Konta `bob` (administrator serwera), `room-101`, `alice`, `carol` i `dave` są z seeda, hasło jest w `.env`, klucz `Seed__UserPassword`. Seed nie tworzy urządzeń, grup ani wtyczek.
3. Plan bez klucza modelu: dostawca `dev` (tylko w środowisku Development) planuje bez klucza. Grupę tworzysz w panelu. Wiadomość grupy ma postać `/prompt <nazwa narzędzia> <json>`, np. `/prompt BobLaptop_Files_ListFiles {"pattern":"*"}`; błąd każdego innego polecenia wypisuje nazwy narzędzi. Prawdziwy klucz modelu wklej w ustawieniach agenta grupy w panelu.
4. Klienci konsolowi, każdy w osobnym terminalu: pierwszy start rejestruje klienta, `Dara/scripts/run-client.ps1 -New -Name Bob-Laptop`; kolejne starty `Dara/scripts/run-client.ps1 -Client Bob-Laptop`.

Dane są w SQL Serverze w Dockerze (wolumen `dara_sqlserver-data`) i zostają po restarcie API; API bez aktualnych migracji nie startuje i podpowiada uruchomienie `Dara.MigrationService`. Kontener zatrzymuje `docker compose --project-directory Dara --env-file Dara/src/Api/Dara.Api/.env stop`.

DevTools, wszystko z jednego miejsca: `dotnet run --project Dara/tools/Dara.DevTools` (po zbudowaniu solucji). Menu przyjmuje numer albo nazwę komendy:
`start-server` (sprawdza `.env`, Docker i port, uruchamia SQL Server i `Dara.MigrationService`, potem API pod `dotnet watch` w nowym oknie), `start-client-cli` (klient konta z listy serwera albo nowy, w nowym oknie, z instancją `dt-<nazwa>`, którą DevTools usuwa po zamknięciu klienta),
`processes` (stan, restart, stop), `reload-clients` (przebudowa klienta i restart klientów, też po restarcie serwera), `plugins` (wywołanie jednej funkcji wtyczki z `Dara/artifacts/plugins`, argumenty z menu).
`q` zamyka wszystko, co DevTools uruchomił.

Opcjonalnie profil `https` (`https://localhost:7105`) działa po jednorazowym `dotnet dev-certs https --trust`.
