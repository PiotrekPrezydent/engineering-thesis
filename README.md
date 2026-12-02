# engineering-thesis

## Uruchomienie lokalne

Wymagania: .NET SDK 10 i Windows PowerShell 5.1 lub nowszy. Wszystkie skrypty są w `Dara/scripts` i działają z dowolnego folderu.
Gdy Windows blokuje niepodpisane skrypty (domyślna polityka `Restricted`), uruchamiaj je przez
`powershell -ExecutionPolicy Bypass -File Dara/scripts/<skrypt>.ps1 <argumenty>`; polityka systemu się nie zmienia.

1. Backend: `Dara/scripts/run-api.ps1`. Skrypt sam przygotowuje plik `Dara/src/Api/Dara.Api/.env` (sekrety są losowane, istniejące wartości zostają) i uruchamia API pod `http://localhost:5273`.
2. Panel konta: `http://localhost:5273/` (stary adres `/panel/` przekierowuje tutaj). Login `bob` (albo `room-101`), hasło jest w `.env`, klucz `Seed__UserPassword`.
3. Plan bez klucza modelu: dostawca `dev` (tylko w środowisku Development) planuje bez klucza. Wiadomość grupy ma postać `/prompt <nazwa narzędzia> <json>`, np. `/prompt BobLaptop_Files_ListFiles {"folder":"docs"}`; błąd każdego innego polecenia wypisuje nazwy narzędzi. Prawdziwy klucz modelu wklej w ustawieniach agenta grupy w panelu.
4. Klienci konsolowi, każdy w osobnym terminalu: `Dara/scripts/run-client.ps1 -Client Bob-Phone` i `Dara/scripts/run-client.ps1 -Client Bob-Laptop`. Nowego klienta rejestruje `Dara/scripts/run-client.ps1 -New -Name <nazwa>`.

Dane są tylko w pamięci: po restarcie backendu wszystko (konta, klienci, grupy) powstaje od nowa, więc klientów uruchom ponownie skryptem.

Opcjonalnie profil `https` (`https://localhost:7105`) działa po jednorazowym `dotnet dev-certs https --trust`.
