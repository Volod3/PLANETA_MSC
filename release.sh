#!/usr/bin/env bash
# Збирає DLL, пакує готовий зіп для гравців і (якщо є gh) публікує реліз.
# Використання:  ./release.sh v1.2          (тільки зібрати зіп)
#                PUBLISH=1 ./release.sh v1.2 (ще й створити реліз на GitHub через gh)
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
TAG="${1:-v1.2}"
"$HERE/source/build.sh"
STAGE="$(mktemp -d)"
mkdir -p "$STAGE/Mods/Assets/Planeta"
cp "$HERE/source/PlanetaOR.dll" "$STAGE/Mods/PlanetaOR.dll"
cp "$HERE/Assets/Planeta/planeta5" "$STAGE/Mods/Assets/Planeta/planeta5"
cat > "$STAGE/README.txt" <<'TXT'
Planeta (Іж Планета) для My Summer Car.
Розпакуй папку Mods у папку гри (злити з існуючою):
  Mods/PlanetaOR.dll
  Mods/Assets/Planeta/planeta5
Потрібен MSCLoader. WreckMP_Ref.dll НЕ потрібен.
TXT
OUTZIP="$HERE/Planeta-$TAG.zip"
rm -f "$OUTZIP"
(cd "$STAGE" && zip -r "$OUTZIP" .)
echo "Зіп: $OUTZIP"
if [ "${PUBLISH:-0}" = "1" ]; then
    gh release create "$TAG" "$OUTZIP" --repo Volod3/PLANETA_MSC --title "Planeta $TAG" \
        --notes "Готовий до встановлення зіп (DLL + бандл). Сорс - у репозиторії, окремо." 
fi
