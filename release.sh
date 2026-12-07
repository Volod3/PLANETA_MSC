#!/usr/bin/env bash
# Збирає мод, пакує зіп "розпакуй у папку гри і грай" і викладає його в GitHub Releases.
#
#   ./release.sh 1.1            # збірка + зіп + реліз v1.1 на GitHub
#   DRY_RUN=1 ./release.sh 1.1  # лише збірка і зіп (у dist/), без GitHub
#   SKIP_BUILD=1 ./release.sh 1.1   # не перезбирати, взяти вже зібраний PlanetaOR.dll
#
# Потрібно для GitHub: sudo apt install gh  і один раз  gh auth login
# Сорс окремо викладати не треба: GitHub сам додає "Source code (zip)" до кожного релізу (тега).

set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJ="$ROOT/IZ_plnetaV2"
VER="${1:-}"
[ -n "$VER" ] || { echo "Вкажи версію: ./release.sh 1.1"; exit 1; }
TAG="v${VER#v}"
DLL="$PROJ/source/PlanetaOR.dll"
BUNDLE="$PROJ/Assets/Planeta/planeta5"
ZIP="$ROOT/dist/Planeta-$TAG-install.zip"

# 1) збірка (без копіювання в гру - це окремо)
if [ "${SKIP_BUILD:-0}" != "1" ]; then
    INSTALL=0 "$PROJ/source/build.sh"
fi
[ -f "$DLL" ] || { echo "Нема $DLL - спочатку збери мод"; exit 1; }
[ -f "$BUNDLE" ] || { echo "Нема $BUNDLE"; exit 1; }

# 2) зіп: у корені Mods/..., розпаковується прямо в папку "My Summer Car"
mkdir -p "$ROOT/dist"
rm -f "$ZIP"
python3 - "$ZIP" "$DLL" "$BUNDLE" "$TAG" <<'PY'
import sys, zipfile
zip_path, dll, bundle, tag = sys.argv[1:5]
readme = """Planeta (Іж Планета) %s для My Summer Car
=========================================

Встановлення:
  Розпакуй цей зіп ПРЯМО В ПАПКУ ГРИ ("My Summer Car"), з заміною файлів.
  Вийде:
    Mods/PlanetaOR.dll
    Mods/Assets/Planeta/planeta5

Потрібен MSCLoader. WreckMP_Ref.dll НЕ потрібен - мод з ним не пов'язаний,
у мультиплеєрі мопед синхронізує сам WreckMP.

Якщо лишився старий Mods/Assets/Planeta/PlanetaWreck.dll - видали його.
""" % tag
with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
    z.write(dll, "Mods/PlanetaOR.dll")
    z.write(bundle, "Mods/Assets/Planeta/planeta5")
    z.writestr("README_INSTALL.txt", readme.encode("utf-8"))
print("Зіп:", zip_path)
PY
python3 -m zipfile -l "$ZIP"

[ "${DRY_RUN:-0}" = "1" ] && { echo "DRY_RUN: на GitHub не викладаю."; exit 0; }

# 3) GitHub Release
command -v gh >/dev/null || { echo "gh не знайдено: sudo apt install gh && gh auth login"; echo "Або завантаж $ZIP вручну: GitHub -> Releases -> Draft a new release."; exit 1; }
NOTES="Planeta $TAG. Завантаж Planeta-$TAG-install.zip і розпакуй у папку My Summer Car (всі потрібні файли вже всередині). Вихідний код - 'Source code (zip)' нижче."
if gh release view "$TAG" >/dev/null 2>&1; then
    gh release upload "$TAG" "$ZIP" --clobber
    echo "Реліз $TAG вже був - зіп оновлено."
else
    gh release create "$TAG" "$ZIP" --target main --title "Planeta $TAG" --notes "$NOTES"
fi
echo "Готово: реліз $TAG."
