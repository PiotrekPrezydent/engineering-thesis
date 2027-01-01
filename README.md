# Dara

Dara to rozproszony asystent AI: jednym poleceniem w języku naturalnym steruje wieloma urządzeniami. Urządzenia
łączy się w grupy, a to, co potrafią, dokładają wtyczki, czyli zwykłe biblioteki `.dll` na platformie .NET. Dodanie
nowej wtyczki nie wymaga zmiany ani ponownego uruchomienia serwera.

To repozytorium pracy inżynierskiej „Projekt i implementacja rozproszonego asystenta AI z modularną architekturą
wtyczek” (Uniwersytet Rzeszowski). Kod jest w folderze [`Dara`](Dara), tekst pracy w pliku
[`thesis/praca.pdf`](thesis/praca.pdf) (wersja robocza).

- [Jak działa polecenie](#jak-działa-polecenie)
- [Architektura](#architektura)
- [Projekty](#projekty)
- [Ograniczenia](#ograniczenia)
- [Uruchomienie lokalne](#uruchomienie-lokalne)
- [Konfiguracja](#konfiguracja)
- [Licencja](#licencja)

## Jak działa polecenie

Przykład: w grupie jest komputer w kuchni z wtyczkami `Weather`, `Lights` i `Announcer`. Ktoś z grupy pisze do agenta:
„Sprawdź pogodę w Rzeszowie, pokaż ją na ekranie w kuchni i zapal tam światło”.

1. Serwer wysyła do modelu językowego polecenie razem z opisami funkcji urządzeń tej grupy.
2. Model odpowiada wywołaniami funkcji. Serwer składa z nich cały plan i sprawdza, czy funkcje istnieją, a argumenty do
   nich pasują:

   | Krok | Urządzenie | Funkcja | Argumenty |
   |---|---|---|---|
   | 1 | komputer w kuchni | `Weather.GetCurrentWeather` | miejscowość: Rzeszów |
   | 2 | komputer w kuchni | `Announcer.ShowMessage` | tekst: wynik kroku 1 |
   | 3 | komputer w kuchni | `Lights.Switch` | pokój: kuchnia, włączone |

3. Autor polecenia widzi plan w panelu i zatwierdza go albo odrzuca. Przed zatwierdzeniem żadna funkcja nie działa.
4. Serwer zleca kroki po kolei, a urządzenie wykonuje je u siebie. Wynik kroku może być argumentem następnego, ale nie
   wraca do modelu, więc treść odczytana z urządzenia nie dołoży do planu nowych wywołań.
5. Panel na bieżąco pokazuje stan kroków, a na końcu odpowiedź z wynikami.

Plan z tego przykładu w panelu, przed decyzją autora (wywołania i liczbę tokenów podał program testowy, a nie prawdziwy model):

![Panel grupy Dom: plan trzech kroków czeka na zatwierdzenie, pod nim przyciski Approve, Reject i Cancel](thesis/figures/panel-plan.png)

## Architektura

```mermaid
flowchart TB
    web["Panel w przeglądarce<br/>Blazor WebAssembly"]
    subgraph device["Urządzenie użytkownika"]
        cli["Klient konsolowy<br/>biblioteka Dara.Clients.Sdk"]
        plugins["Wtyczki<br/>pliki .dll"]
        cli -->|wywołuje| plugins
    end
    subgraph server["Serwer centralny"]
        api["Dara.Api<br/>HTTP i hub SignalR"]
        identity["Identity"]
        authorization["Authorization"]
        groups["Groups"]
        pluginsModule["Plugins"]
        api --> identity & authorization & groups & pluginsModule
    end
    storage["Serwer plików<br/>Dara.Storage.Api"]
    llm["Model językowy<br/>usługa dostawcy"]
    sql[("SQL Server<br/>osobna baza każdego modułu")]
    web <-->|HTTP, SignalR| api
    cli <-->|HTTP, SignalR| api
    groups -->|HTTP| llm
    pluginsModule -->|HTTP| storage
    identity & authorization & groups & pluginsModule --> sql
```

- Serwer to modularny monolit na .NET 10: cztery moduły w jednym procesie, każdy z własną bazą. Moduły porozumiewają się
  zdarzeniami i małymi projektami `Integration`, nie sięgają do cudzych baz.
- Moduł ma warstwy `Domain` (reguły), `Application` (przypadki użycia), `Infrastructure` (baza, usługi zewnętrzne) i
  `Integration` (to, co widzą inne moduły). `Infrastructure` odwołuje się do `Application`, a `Application` do `Domain`,
  nigdy odwrotnie.
- Serwer czyta z wtyczki tylko opis jej funkcji. Kod wtyczki działa wyłącznie na urządzeniu: w systemie Windows domyślnie
  w osobnym procesie, w innych systemach w procesie klienta.
- SignalR przenosi sygnały o zmianach, a dane klient pobiera przez HTTP, więc zgubiony sygnał nie gubi danych.

## Decyzje

- **Modularny monolit.** Całość utrzymuje jedna osoba, a serwer obsługuje domowe grupy, więc osobne procesy dodałyby
  sieć i wdrożenia bez zysku. Moduły mają własne bazy i projekty `Integration`, dlatego każdy da się później wydzielić.
- **Serwer plików to osobny program**, bo użytkownik może trzymać wtyczki na własnym urządzeniu i zarejestrować tam
  drugi serwer.
- **Zapytania czytają encje wprost przez EF Core** (`IReadModel`), bez widoków i osobnego modelu odczytu: ekrany pokazują
  to, co zapisały polecenia. Zapytanie wybiera tylko potrzebne kolumny i zwraca własny typ. Stąd publiczne gettery encji.
- **Zasady sprawdza domena i podaje pierwszą złamaną.** Walidatorów poleceń nie ma, żeby jedna zasada nie żyła w dwóch
  miejscach.
- **Jedno polecenie może zmienić dwa agregaty swojego modułu**, gdy stan pośredni byłby błędem (wiadomość i przebieg,
  hasło i sesje): mają wspólną bazę i jeden zapis. Moduły zmieniają się nawzajem tylko zdarzeniami.
- **Moduły powtarzają typy parametrów funkcji** (`Types` w `Plugins` i `Groups`), bo wspólny typ związałby ich modele.
  Każda wtyczka to osobna biblioteka, więc powtarza też małe klasy pomocnicze.
- **Wiadomość czekająca na ponowienie nie wstrzymuje następnych.** Odbiorca, dla którego kolejność ma znaczenie, porównuje
  numer zmiany i pomija starszą.
- **Plik wydania trafia na serwer plików przed zapisem w bazie**, żeby wydanie nie istniało bez pliku. Niepotrzebny plik
  usuwa polecenie z kolejki.
- **Lista zasobów z uprawnieniem czyta wszystkie relacje danego typu.** Liczba zapytań jest stała, a skala to domowy serwer.
- **Bazy zmieniają migracje EF Core** uruchamiane osobnym programem. API nie migruje przy starcie, a poprawki danych są
  zwykłym SQL w tej samej migracji.
- **Opisu OpenAPI nie ma**, bo wszyscy klienci są w tym repozytorium i używają `Dara.Contracts`.
- **Testy modułów i API działają na bazie w pamięci**, bo są szybkie. To, co zależy od SQL Servera (migracje, indeksy,
  współbieżność, długości tekstów), sprawdza `Dara.Database.IntegrationTests`.
- **Ostrzeżenia kompilatora są błędami tylko w CI**, żeby niedokończona zmiana dała się uruchomić na komputerze autora.

## Projekty

| Folder w `Dara` | Co zawiera |
|---|---|
| `src/Api` | `Dara.Api` (serwer centralny, serwuje też panel) i `Dara.Storage.Api` (serwer plików wtyczek) |
| `src/Modules` | moduły `Identity` (konta i urządzenia), `Authorization` (uprawnienia), `Groups` (grupy, agent, plany), `Plugins` (wtyczki, wydania, instalacje) |
| `src/BuildingBlocks` | wspólne części modułów: warstwy, kolejki wiadomości, kontrola dostępu |
| `src/Clients` | `Dara.Clients.Sdk` (biblioteka kliencka), `Dara.Clients.Cli` (klient konsolowy), `Dara.Clients.Web` (panel) |
| `src/Shared` | `Dara.Contracts` (kontrakty HTTP i huba) |
| `plugins` | 19 przykładowych wtyczek |
| `tests` | testy jednostkowe i integracyjne, także na prawdziwym SQL Server LocalDB |
| `tools` | `Dara.DevTools` (uruchamianie środowiska), `Dara.MigrationService` (migracje i dane startowe), `Dara.Measurements` (pomiary do pracy) |
| `samples/ToolCalling` | wczesna próba wywoływania funkcji przez model, niezależna od aplikacji |

## Ograniczenia

- **Konta zakłada administrator serwera**, w panelu nie ma rejestracji. Pierwsze konto powstaje przy przygotowaniu bazy
  przez `Dara.MigrationService`: login z `ServerAdminLogin` (domyślnie `admin`), hasło z `ServerAdminPassword` w
  `Dara/tools/Dara.MigrationService/.env`. To zwykłe konto, bez szczególnych praw. Następne dodaje polecenie z sekcji
  „Nowe konto”, a do prób służą konta z seeda `dev`, na przykład `alice`.
- **Wtyczka ma prawa użytkownika**, na którego koncie działa klient. Osobny proces chroni przed awarią wtyczki, a nie
  przed złośliwym kodem, dlatego instaluj tylko wtyczki, którym ufasz.
- **Serwer działa w jednej instancji**, bo spis połączeń i część stanu trzyma w pamięci. Drugi proces
  na tej samej bazie pytałby też model o te same plany.
- **Światło i muzyka są symulowane.** Wtyczki `Lights` i `Music` zapamiętują stan w pamięci i nie łączą się z żadnym
  sprzętem, a `RoomComputer` domyślnie tylko opisuje, co by zrobił.
- Plan powstaje w całości przed wykonaniem i nie zmienia się w trakcie, a kroki idą po kolei.
- Agent nie pamięta poprzednich poleceń: każde jest planowane osobno.
- Tekst odczytany z jednego urządzenia może trafić do argumentu na innym. Zatwierdzenie planu nie sprawdza tej treści.
- Serwer pyta modele najwyżej o dwa plany naraz, wspólnie dla wszystkich kont
  (`Modules:Groups:Messaging:ConcurrencyLimits`), a o plany jednego konta po kolei. Dwa konta z wolnym modelem wydłużają
  więc czekanie pozostałym. Plan ma najwyżej 50 kroków.
- Agent potrzebuje modelu językowego: klucza dostawcy (Google Gemini albo OpenAI) lub własnego serwera zgodnego z API
  OpenAI. Bez klucza reszta systemu działa, a przebieg agenta kończy się komunikatem o jego braku. Własny serwer modelu
  albo wtyczek pod adresem prywatnym (`localhost`, sieć domowa) administrator dopisuje do
  `Modules__<Moduł>__Outbound__AllowedPrivateHosts__<n>`, wzór jest w `Dara/src/.env.example`.

## Uruchomienie lokalne

Wymagania: .NET SDK 10 lub nowszy (z nowszym także środowisko uruchomieniowe ASP.NET Core 10), Docker (Docker Desktop
z kontenerami Linux) i Windows PowerShell 5.1 lub nowszy. Polecenia
`dotnet` i `docker compose` poniżej działają z folderu `Dara`; skrypty w `Dara/scripts` działają z dowolnego folderu.
Gdy Windows blokuje niepodpisane skrypty (domyślna polityka `Restricted`), uruchamiaj je przez
`powershell -ExecutionPolicy Bypass -File Dara/scripts/<skrypt>.ps1 <argumenty>`; polityka systemu się nie zmienia.

### Przez DevTools

`Dara.DevTools` uruchamia i zatrzymuje całe środowisko: `dotnet run --project tools/Dara.DevTools -- <polecenie>`
(`--help` wypisuje polecenia, części i zestawy). Uruchomione części działają dalej po końcu polecenia; stan jest w
`Dara/.data/devtools/state.json`, logi w `Dara/.data/devtools/logs/`.

Bez polecenia otwiera się menu: nad nim widać, które części działają, strzałki i Enter wybierają, Esc albo Backspace
wraca. Działa też numer pozycji i nazwa polecenia (np. `logs`), a przy przekierowanym wejściu lub wyjściu menu jest
zwykłym tekstem z numerami. `Quit`, Ctrl+C i zamknięcie okna zatrzymują to, co uruchomiło menu.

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
5. Wtyczki: `plugins list` pokazuje wtyczki zbudowane w `Dara/artifacts/plugins`, menu (`More tools`, `Try plugins`)
   wywołuje ich funkcje tak jak klient, a `plugins upload <wtyczka> --account <konto>` wgrywa ją do działającego API
   razem z dokumentacją (`<wtyczka>.documentation.json`).
6. `status [--json]` pokazuje części, `logs <część> [--follow]` ich log bez sekretów, `restart <część>` uruchamia
   jedną od nowa, `down` zatrzymuje wszystko, co narzędzie uruchomiło.

Klucz modelu: agent grupy `Dom` to Gemini (`gemini-3.5-flash-lite`). Klucz z Google AI Studio, wystarczy darmowy,
wpisujesz w `Seed__Providers__Gemini__ApiKey` przed seedem albo dodajesz później w panelu konta `alice` (klucze i
konfiguracje agenta) i wybierasz w konfiguracji `Gemini`. Bez klucza przebieg kończy się komunikatem
`the agent configuration has no api key`.

### Bez DevTools

1. `powershell -ExecutionPolicy Bypass -File Dara/scripts/setup-dev.ps1`
2. `docker compose up -d --wait` (SQL Server; dane zostają w wolumenie `dara_sqlserver-data`, kontener zatrzymuje
   `docker compose stop`).
3. `dotnet run --project tools/Dara.MigrationService -- --seed dev`: migracje baz `Dara_<Moduł>` i seed; `--reset`
   najpierw usuwa bazy. `--reset` i `--seed` działają tylko w środowisku `Development` (ustawia je `dotnet run`) i na
   serwerze baz tego komputera; w innym wypadku program odmawia, chyba że dostanie `--force`. API nie migruje baz
   ani nie sprawdza ich wersji, dlatego po zmianie kodu najpierw trzeba je zatrzymać i uruchomić ten program.
4. `dotnet run --project src/Api/Dara.Storage.Api`, w drugim terminalu `dotnet run --project src/Api/Dara.Api`.
5. Klient: `dotnet run --project src/Clients/Dara.Clients.Cli -- --instance bob-laptop --register-code <kod z panelu>
   --name Bob-Laptop`; kolejne starty tylko z `--instance bob-laptop` (sesja zapisana w `%LOCALAPPDATA%/Dara/<instancja>`).

### Nowe konto

`dotnet run --project tools/Dara.MigrationService -- --add-user jan --email jan@example.com` pyta dwa razy o hasło i
zakłada konto na bazach z aktualnymi migracjami, także przy działającym API (wtedy pozostałe moduły widzą je najpóźniej po
pół minucie). Hasła nie podaje się w argumencie: skrypt przekazuje je w pierwszym wierszu wejścia. Nowa osoba loguje się
w panelu, może tam zmienić hasło, a do grupy dołącza jej identyfikatorem i kodem od właściciela.

### API przez HTTPS

Opcjonalnie profil `https` API (`https://localhost:7105`) działa po jednorazowym `dotnet dev-certs https --trust`.

### Gotowe programy

`dotnet publish` robi foldery, które działają bez SDK i bez kodu Dary:

- Klient: `dotnet publish src/Clients/Dara.Clients.Cli -c Release -r win-x64 --self-contained -o <folder>`. Folder kopiuje się na
  urządzenie i uruchamia `Dara.Clients.Cli.exe --server https://<adres serwera> --register-code <kod z panelu>`; następne
  starty tylko z `--server`. Bez `-r win-x64 --self-contained` folder jest mniejszy, ale urządzenie musi mieć .NET
  Runtime 10. Wtyczki klient pobiera sam.
- Serwer: tak samo `src/Api/Dara.Api` (razem z panelem), `src/Api/Dara.Storage.Api` i `tools/Dara.MigrationService`, który
  przygotowuje bazy przed pierwszym startem i po każdej nowej wersji. Sekrety nie trafiają do folderu: programy czytają
  je ze zmiennych środowiska o nazwach z `Dara/src/.env.example` i `Dara/tools/Dara.MigrationService/.env.example`.
  Wtyczki są w folderze `Dara.Storage.Api`. Gdy ten serwer działa pod adresem prywatnym, API potrzebuje jeszcze
  `Modules__Plugins__Outbound__AllowedPrivateHosts__0=<adres>:<port>`, bo wpis `localhost:5290` ma tylko `Development`.
- Poza jednym komputerem API musi stać za HTTPS, bo klient odmawia zwykłego HTTP (`--allow-http` tylko w zamkniętej sieci
  do prób).

### Testy

`dotnet test` z folderu `Dara` uruchamia wszystkie testy solucji (`global.json` włącza Microsoft.Testing.Platform).
Testy baz potrzebują SQL Server LocalDB (Windows); bez niego są pomijane.
CI sprawdza też format kodu według `Dara/.editorconfig`; poprawia go `dotnet format`.
Stron panelu w przeglądarce żaden test nie otwiera: testy panelu sprawdzają jego wywołania API, sesję, połączenie z hubem i
szkic ustawień funkcji, a wygląd i kliknięcia sprawdza się ręcznie w uruchomionej aplikacji.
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

Konto `sa` z tych plików jest tylko dla lokalnego kontenera, który słucha na `127.0.0.1`. Na innym serwerze oba
programy dostają w `ConnectionStrings__Dara` osobne konta: `Dara.Api` konto z prawem odczytu i zapisu wyłącznie w
czterech bazach `Dara_<Moduł>`, a `Dara.MigrationService` konto, które może te bazy tworzyć i zmieniać.

- `appsettings.json` każdego programu: ustawienia startu z wartością domyślną (np. `Jwt:AccessTokenLifetime`,
  `Auth:ClientCodePermitsPerMinute`, `Auth:PasswordPermitsPerMinuteOfAddress`, `Auth:CurrentPasswordPermitsPerMinute`,
  `Modules:Identity:RefreshTokenGracePeriod`, `SignalR`, `Plugins:MaxUploadBytes`, `Messaging`,
  `Modules:Groups:PlanGenerator`, w `Dara.Storage.Api` `Urls` i `Storage`). Każde można nadpisać w `Dara/src/.env`
  kluczem `Sekcja__Klucz`, np. `Plugins__MaxUploadBytes=20971520`. Wyjątkiem jest `Urls`: ten plik czytają oba serwery,
  więc adres jednego z nich podaje się zmienną środowiska jego procesu. Dane (konta, serwer plików, dostawcy modeli)
  są tylko w seedzie `Dara.MigrationService`.
- Porty (profile `launchSettings.json`): API `http://localhost:5273` i `https://localhost:7105`, `Dara.Storage.Api`
  `http://localhost:5290`, SQL Server `127.0.0.1,1433`. Panel serwuje API; własny profil projektu `Dara.Clients.Web`
  nie ma tras API ani sesji.
- Wyniki builda są w `Dara/artifacts/` (`Directory.Build.props`), dane lokalnego uruchomienia w folderach `.data/`
  (pliki `Dara.Storage.Api` w `.data/storage` jego folderu roboczego, stan i logi DevTools w `Dara/.data/devtools/`);
  jedno i drugie jest poza gitem.
- `Dara/samples/ToolCalling` ma osobny `.env` (klucze Gemini eksperymentu, szablon `.env.example` obok), niezwiązany
  z aplikacją.

## Licencja

Kod w folderze [`Dara`](Dara) jest na licencji [MIT](LICENSE). Licencja nie obejmuje folderu `thesis` (tekst i rysunki
pracy, szablon `urdpl.cls`, znak uczelni) ani szkicu pracy `engineering-thesis.docx`. Pakiety NuGet, z których korzysta
kod, mają własne licencje.
