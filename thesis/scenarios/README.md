# Scenariusze z rozdziału 5

Skrypt wykonuje scenariusze S1-S12 i W1-W14 (bez W10, który sprawdza tylko test automatyczny) na działającym systemie: na
nowo utworzonych bazach uruchamia oba serwery i aplikacje konsolowe urządzeń, a zamiast czynności użytkownika w panelu wysyła
żądania HTTP do tych samych tras. Plany układa prawdziwy model.

Potrzebne są: Windows, .NET SDK 10, SQL Server LocalDB z `sqlcmd`, Node.js 22 lub nowszy i klucz Gemini API.

```powershell
.\stack.ps1 up -Commit <hash>            # kompiluje podany commit i wtyczki z folderu plugins, tworzy bazy
$env:GEMINI_API_KEY = '<klucz>'
node run.mjs --repeat 10                 # wszystkie scenariusze po dziesięć razy
node run.mjs --repeat 10 S9 S10 S11 W11  # wybrane scenariusze
.\stack.ps1 down                         # zatrzymuje programy, usuwa bazy i pliki
```

- Każde powtórzenie ma własne urządzenie, własną grupę i własną wtyczkę. S10 trwa ponad pięć minut, więc jego powtórzenia
  działają jednocześnie.
- Klucz trafia tylko do serwera, przez jego API. Skrypt go nie wypisuje i nie zapisuje.
- Wyniki: `../data/scenarios/checks.csv`, jeden wiersz na sprawdzenie. Kolumna `result` ma wartość `passed`, `failed` albo
  `no plan`, gdy dostawca modelu nie zwrócił planu. Takie powtórzenie niczego nie sprawdza, więc skrypt wykonuje je ponownie.
- Wtyczki z folderu `plugins` nie należą do solucji Dary, więc serwer kompiluje się bez żadnej wiedzy o nich.
