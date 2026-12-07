#!/usr/bin/env bash
# Збірка PlanetaOR.dll для My Summer Car (MSCLoader, Unity / Mono profile).
# Мод більше НЕ залежить від WreckMP_Ref.dll - потрібні лише dll самої гри.
#
# Потрібно:  sudo apt install mono-mcs      (Kubuntu/Ubuntu)
# Запуск:    ./build.sh                      # збирає і СРАЗУ ставить у папку Mods гри
#            MSC_DIR="/шлях/до/My Summer Car" ./build.sh
#            INSTALL=0 ./build.sh            # тільки зібрати, у гру не копіювати
#            SRC_DIR="/шлях/до/вихідників" ./build.sh   # за замовчуванням - папка скрипта

set -euo pipefail

HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC_DIR="${SRC_DIR:-$HERE}"
BUNDLE="${BUNDLE:-$HERE/../Assets/Planeta/planeta5}"
OUT="$HERE/PlanetaOR.dll"

command -v mcs >/dev/null || { echo "mcs не знайдено: sudo apt install mono-mcs"; exit 1; }

# --- шукаємо гру ---
MSC_CANDIDATES=(
    "${MSC_DIR:-}"
    "$HOME/.steam/debian-installation/steamapps/common/My Summer Car"
    "$HOME/.steam/steam/steamapps/common/My Summer Car"
    "$HOME/.local/share/Steam/steamapps/common/My Summer Car"
    "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/common/My Summer Car"
)
MSC_DIR=""
for c in "${MSC_CANDIDATES[@]}"; do
    [ -n "$c" ] && [ -d "$c/mysummercar_Data/Managed" ] && { MSC_DIR="$c"; break; }
done
if [ -z "$MSC_DIR" ]; then
    echo "Не знайшов папку My Summer Car."
    echo "Вкажи шлях: MSC_DIR=\"/шлях/до/My Summer Car\" ./build.sh"
    exit 1
fi
MANAGED="$MSC_DIR/mysummercar_Data/Managed"
echo "Гра: $MSC_DIR"

_find_dll() {
    local name="$1" f
    f="$MANAGED/$name.dll"
    [ -f "$f" ] && { echo "$f"; return; }
    f="$(find "$MSC_DIR" -iname "$name.dll" -print -quit 2>/dev/null || true)"
    [ -n "$f" ] && [ -f "$f" ] && { echo "$f"; return; }
    echo ""
}

REFS=()
for name in mscorlib System System.Core UnityEngine Assembly-CSharp PlayMaker MSCLoader; do
    f="$(_find_dll "$name")"
    if [ -z "$f" ] || [ ! -f "$f" ]; then
        echo "Не знайдено $name.dll"
        exit 1
    fi
    echo "ref: $f"
    REFS+=("-r:$f")
done

# Збираємо .cs; nullglob - щоб порожній збіг давав порожній масив, а не буквальний шаблон
shopt -s nullglob
SOURCES=("$SRC_DIR"/*.cs)
shopt -u nullglob

if [ ${#SOURCES[@]} -eq 0 ]; then
    echo "Помилка: у $SRC_DIR немає жодного .cs файлу!"
    exit 1
fi
echo "Джерела (${#SOURCES[@]}) з: $SRC_DIR"

# -nostdlib: використовуємо mscorlib із гри, не системний
# -langversion:7: безпечно для Mono mcs (без C# 8+ фіч)
mcs -nostdlib -langversion:7 -target:library -optimize+ -debug- \
    -out:"$OUT" "${REFS[@]}" "${SOURCES[@]}"
echo "OK -> $OUT"

# За замовчуванням одразу ставимо в гру (INSTALL=0 - не ставити)
if [ "${INSTALL:-1}" = "1" ]; then
    mkdir -p "$MSC_DIR/Mods/Assets/Planeta"
    cp -v "$OUT" "$MSC_DIR/Mods/PlanetaOR.dll"
    if [ -f "$BUNDLE" ]; then
        cp -v "$BUNDLE" "$MSC_DIR/Mods/Assets/Planeta/planeta5"
    else
        echo "Увага: бандл planeta5 не знайдено ($BUNDLE) - ассети не скопійовано"
    fi
    # старий допоміжний dll з попередньої спроби (залежав від WreckMP_Ref) більше не потрібен
    for old in "$MSC_DIR/Mods/Assets/Planeta/PlanetaWreck.dll" "$MSC_DIR/Mods/PlanetaWreck.dll"; do
        [ -f "$old" ] && { rm -v "$old"; }
    done
    echo "Встановлено в гру: $MSC_DIR/Mods"
fi
