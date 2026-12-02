#!/bin/bash
# creates a module in src/Modules/<name>: four layer projects named Dara.Modules.<name>.<layer>, each in a folder of
# the same name, with the references to the building blocks; run from Dara/: scripts/create-module.sh <name>

MODULE_NAME=$1
BASE_DIR="src/Modules/$MODULE_NAME"
BB_DIR="src/BuildingBlocks"

PROJECT_PREFIX="Dara.Modules.$MODULE_NAME"
BB_PREFIX="Dara.BuildingBlocks"

module() { echo "$BASE_DIR/$PROJECT_PREFIX.$1/$PROJECT_PREFIX.$1.csproj"; }
blocks() { echo "$BB_DIR/$BB_PREFIX.$1/$BB_PREFIX.$1.csproj"; }

echo "creating module $MODULE_NAME at dir $BASE_DIR with prefix $PROJECT_PREFIX"

for LAYER in Domain Application Infrastructure Integration; do
  dotnet new classlib -n "$PROJECT_PREFIX.$LAYER" -o "$BASE_DIR/$PROJECT_PREFIX.$LAYER"
done

echo "Adding domain layer references"
dotnet add "$(module Domain)" reference "$(blocks Domain)"

echo "Adding application layer references"
dotnet add "$(module Application)" reference "$(blocks Application)" "$(module Domain)"

echo "Adding infrastructure layer references"
dotnet add "$(module Infrastructure)" reference "$(blocks Infrastructure)" "$(module Application)" "$(module Domain)"

echo "Adding integration layer references"
dotnet add "$(module Integration)" reference "$(blocks Integration)"

echo "Updating Dara.slnx"
if command -v pwsh >/dev/null 2>&1; then
  pwsh -NoProfile -File scripts/update-solution.ps1
elif command -v powershell.exe >/dev/null 2>&1; then
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts/update-solution.ps1
else
  echo "run scripts/update-solution.ps1 to add the projects to Dara.slnx"
fi

echo "Done"
