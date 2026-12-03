# Seedy

Każdy folder tutaj to jeden zestaw danych startowych. API seeduje tylko z flagą `--seed <folder>` i tylko pustą bazę;
bez flagi startuje bez danych. `Dara/scripts/run-api.ps1` i DevTools (`start-server`) podają `default`, a
`run-api.ps1 -Seed <folder>` albo `-NoSeed` to zmienia.

## Pliki zestawu

- `seed-manifest.json`: co ma istnieć w bazie. Sekcje (`Users`, `Clients`, `Groups`, `Plugins` ...) z nazwanymi
  kluczami i `KeyPrefix` (`"$ref:"`).
- `<moduł>.seed.json` (`identity`, `authorization`, `groups`, `plugins`, `orchestration`): wartości każdego klucza
  manifestu, pod kluczem z przedrostkiem (`"$ref:Bob": { ... }`). Każdy klucz manifestu ma wartość dokładnie raz.

Wartości specjalne:

- `"$ref:<klucz>"`: odwołanie do innego klucza (pole typu `Ref<T>`); kolejność seedowania wynika z odwołań.
- `"$env:<NAZWA>"`: wartość z konfiguracji API (`.env`, np. `$env:Seed__UserPassword`); `"$env:<NAZWA>?"` daje pusty
  tekst, gdy zmiennej nie ma. Sekrety nigdy nie trafiają do tych plików.
- `"$app:<ścieżka>"`: plik względem katalogu wyjściowego API (np. buildy wtyczek w `Plugins/`); ścieżka bez
  przedrostka jest względem folderu zestawu.

## Nowy zestaw

Skopiuj `default` do nowego folderu, zmień manifest i pliki modułów, uruchom
`Dara/scripts/run-api.ps1 -Seed Dara/seeds/<folder>`. Błędny zestaw zatrzymuje start API z listą błędów (plik, klucz,
ścieżka JSON). Po dodaniu folderu uruchom `Dara/scripts/update-solution.ps1`, żeby pliki pojawiły się w `Dara.slnx`.
