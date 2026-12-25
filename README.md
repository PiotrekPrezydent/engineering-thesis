# engineering-thesis

## Uruchomienie lokalne

Wymagania: .NET SDK 10, Docker (Docker Desktop z kontenerami Linux) i Windows PowerShell 5.1 lub nowszy. Polecenia
`dotnet` i `docker compose` poniżej działają z folderu `Dara`; skrypty w `Dara/scripts` działają z dowolnego folderu.
Gdy Windows blokuje niepodpisane skrypty (domyślna polityka `Restricted`), uruchamiaj je przez
`powershell -ExecutionPolicy Bypass -File Dara/scripts/<skrypt>.ps1 <argumenty>`; polityka systemu się nie zmienia.

### Przez DevTools

`Dara.DevTools` uruchamia i zatrzymuje całe środowisko: `dotnet run --project tools/Dara.DevTools -- <polecenie>`
(bez polecenia otwiera menu z tymi samymi poleceniami, `--help` wypisuje polecenia, części i zestawy). Uruchomione
części działają dalej po końcu polecenia; stan jest w `Dara/.data/devtools/state.json`, logi w
`Dara/.data/devtools/logs/`.

1. `setup`: tworzy albo uzupełnia trzy pliki `.env` (`Dara/scripts/setup-dev.ps1`, opis w sekcji „Konfiguracja”) i
   sprawdza środowisko jak `check` (pliki `.env`, SDK, Docker, porty).
2. `up backend`: SQL Server 2022 z `Dara/docker-compose.yml`, `Dara.MigrationService` z seedem `dev`, serwer plików
   `Dara.Storage.Api` (`http://localhost:5290`) i API z panelem pod `http://localhost:5273` (pod `dotnet watch`;
   `--no-watch` bez niego). `--reset` zaczyna od pustych baz, `--seed none` pomija dane seeda. Inne zestawy: `infra`
   (baza i migracje) i `all` (`backend` i klient konsolowy konta `bob`); zamiast zestawu można podać części, np.
   `up sql-server migrations`.
3. Panel konta: `http://localhost:5273/`. Seed `dev` tworzy konta `bob`, `room-101`, `alice`, `carol` i `dave` (hasło
   to klucz `Seed__Accounts__Password` w `Dara/tools/Dara.MigrationService/.env`), komputer konta `alice`, który
   uruchamia wtyczki, jej konfiguracje agenta i jej grupę `Dom` z `bob` i tym komputerem. Każda pusta baza dostaje
   też konto z `ServerAdminLogin` (domyślnie `admin`) i domyślny serwer plików, z którego wtyczki builda trafiają do
   tego konta.
4. Klient konsolowy: `client --account bob --new --name Bob-Laptop` rejestruje nowego klienta konta z seeda i
   uruchamia go w osobnym oknie (instancja `dt-<nazwa>`); bez `--new` klient o tej nazwie loguje się kodem logowania.
   `--isolated-console` albo `--no-isolated-console` wybiera, czy każda instalacja wtyczki ma własną konsolę
   (domyślnie tak na Windows). `reload-clients` przebudowuje klienta i uruchamia klientów od nowa.
5. Wtyczki: `plugins list` pokazuje wtyczki zbudowane w `Dara/artifacts/plugins`, w menu `plugins` wywołuje ich
   funkcje tak jak klient, a `plugins upload <wtyczka> --account <konto>` wgrywa ją do działającego API razem z
   dokumentacją (`<wtyczka>.documentation.json`).
6. `status [--json]` pokazuje części, `logs <część> [--follow]` ich log bez sekretów, `restart <część>` uruchamia
   jedną od nowa, `down` zatrzymuje wszystko, co narzędzie uruchomiło.

Plan bez klucza modelu: bez `Seed__Providers__Gemini__ApiKey` agent grupy `Dom` używa dostawcy `dev`, który działa
bez sieci i klucza. Wiadomość do agenta w postaci `<nazwa narzędzia> <obiekt json>` staje się jednym wywołaniem tego
narzędzia, a każda inna dostaje w odpowiedzi oczekiwaną postać. Prawdziwy klucz modelu dodajesz w panelu przy koncie
(klucze i konfiguracje agenta) albo w `Seed__Providers__Gemini__ApiKey` przed seedem.

### Bez DevTools

1. `powershell -ExecutionPolicy Bypass -File Dara/scripts/setup-dev.ps1`
2. `docker compose up -d --wait` (SQL Server; dane zostają w wolumenie `dara_sqlserver-data`, kontener zatrzymuje
   `docker compose stop`).
3. `dotnet run --project tools/Dara.MigrationService -- --seed dev`: migracje baz `Dara_<Moduł>` i seed; `--reset`
   najpierw usuwa bazy. `--reset` i `--seed` działają tylko w środowisku `Development` (ustawia je `dotnet run`) i na
   serwerze baz tego komputera; w innym wypadku program odmawia, chyba że dostanie `--force`. API nie migruje i bez aktualnych migracji nie startuje.
4. `dotnet run --project src/Api/Dara.Storage.Api`, w drugim terminalu `dotnet run --project src/Api/Dara.Api`.
5. Klient: `dotnet run --project src/Clients/Dara.Clients.Cli -- --instance bob-laptop --register-code <kod z panelu>
   --name Bob-Laptop`; kolejne starty tylko z `--instance bob-laptop` (sesja zapisana w `%LOCALAPPDATA%/Dara/<instancja>`).

Opcjonalnie profil `https` API (`https://localhost:7105`) działa po jednorazowym `dotnet dev-certs https --trust`.

### Testy

`dotnet test` z folderu `Dara` uruchamia wszystkie testy solucji (`global.json` włącza Microsoft.Testing.Platform).
Scenariusze przebiegu agenta z prawdziwymi dostawcami modeli (`tests/Modules/Groups/Dara.Modules.Groups.AgentRunTests`)
są jawne i zwykłe uruchomienie je pomija. Uruchamia je
`dotnet test --project tests/Modules/Groups/Dara.Modules.Groups.AgentRunTests --explicit only` albo `test agent-run`
w DevTools, z kluczami w slotach `AgentTests__Provider{1,2,3}__*` pliku `Dara/.env` (slot z pustym `ApiKey` jest
pomijany).

## Konfiguracja

Lokalne uruchomienie ma trzy pliki `.env` (poza gitem), każdy obok swojego szablonu `.env.example` z opisem kluczy;
zmienna procesu wygrywa z plikiem.

- `Dara/.env`: `MSSQL_SA_PASSWORD` dla `docker compose` (czyta `.env` ze swojego folderu) i sloty
  `AgentTests__Provider{1,2,3}__*` testów przebiegu agenta, wpisywane ręcznie.
- `Dara/src/.env`: oba serwery, `Dara.Api` i `Dara.Storage.Api` (kopia obok wyniku builda, ładowana przy starcie):
  `Jwt__SigningKey`, `ConnectionStrings__Dara` (serwer wszystkich modułów, każdy moduł ma na nim bazę
  `Dara_<Moduł>`), `Modules__Groups__ApiKeyProtection__Key` (szyfruje klucze modeli trzymane przy koncie),
  `Modules__Identity__ClientCodes__Key` (klucz skrótów kodów rejestracji i logowania klienta; bez niego serwer losuje klucz
  przy każdym starcie) i `Storage__ApiKeys__0` (klucz serwera plików). Czyta go też `Dara.MigrationService`.
- `Dara/tools/Dara.MigrationService/.env`: dane seeda, `ServerAdminLogin`, `ServerAdminEmail`, `ServerAdminPassword`,
  `Seed__Accounts__Password`, opcjonalnie `Seed__Providers__Gemini__ApiKey` i `Storage__DefaultServer__Url`.

`Dara/scripts/setup-dev.ps1` jako jedyny zapisuje te pliki: tworzy je z szablonów, dopisuje brakujące klucze, losuje
puste sekrety (`ConnectionStrings__Dara` składa z `MSSQL_SA_PASSWORD`), nigdy nie zmienia ustawionej wartości i nie
usuwa kluczy, tylko wypisuje te spoza szablonu. Kluczy dostawców modeli nie wypełnia. `-DryRun` pokazuje zmiany bez
zapisu; DevTools woła go przez `setup`.

- `appsettings.json` każdego programu: ustawienia startu z wartością domyślną (np. `Jwt:AccessTokenLifetime`,
  `Auth:ClientCodePermitsPerMinute`, `SignalR`, `Plugins:MaxUploadBytes`, `Messaging`,
  `Modules:Groups:PlanGenerator`, w `Dara.Storage.Api` `Urls` i `Storage`). Każde można nadpisać w `Dara/src/.env`
  kluczem `Sekcja__Klucz`, np. `Plugins__MaxUploadBytes=20971520`. Dane (konta, serwer plików, dostawcy modeli) są
  tylko w seedzie `Dara.MigrationService`.
- Porty (profile `launchSettings.json`): API `http://localhost:5273` i `https://localhost:7105`, `Dara.Storage.Api`
  `http://localhost:5290`, SQL Server `localhost,1433`. Panel serwuje API; własny profil projektu `Dara.Clients.Web`
  nie ma tras API ani sesji.
- Wyniki builda są w `Dara/artifacts/` (`Directory.Build.props`), dane lokalnego uruchomienia w folderach `.data/`
  (pliki `Dara.Storage.Api` w `.data/storage` jego folderu roboczego, stan i logi DevTools w `Dara/.data/devtools/`);
  jedno i drugie jest poza gitem.
- `Dara/samples/ToolCalling` ma osobny `.env` (klucze Gemini eksperymentu, szablon `.env.example` obok), niezwiązany
  z aplikacją.
