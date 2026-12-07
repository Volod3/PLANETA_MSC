# PLANETA_MSC

Мод **Planeta** (мопед Іж Планета) для My Summer Car (MSCLoader).

## Встановлення (готовий мод)
Завантаж з **Releases** файл `Planeta-vX.Y-install.zip` і розпакуй його прямо в папку гри `My Summer Car` (з заміною).
Усі потрібні файли вже всередині:

    Mods/PlanetaOR.dll
    Mods/Assets/Planeta/planeta5

Вихідний код - окремо, кнопка **Source code (zip)** під тим самим релізом.

## Мультиплеєр
Мод **не залежить від WreckMP_Ref.dll** і нічого про WreckMP не знає. Мопед - звичайний клон Jonnez, його синхронізує сам WreckMP.

## Що нового в 1.1
- Після падіння мопед сам стає на колеса (навіть коли ввімкнена 1-ша передача) і не падає знову: на час підйому двигун відключається, потім потужність плавно повертається.
- Налаштування (MSCLoader): галочка `Auto stand moped up after a fall` і кнопка `Stand moped up now`.
- Прибрано весь код WreckAPI / handshake / клонів інших гравців.

## Збірка (Linux)
    sudo apt install mono-mcs
    cd IZ_plnetaV2/source
    ./build.sh                       # збирає і одразу ставить у папку Mods гри
    INSTALL=0 ./build.sh             # тільки зібрати
    MSC_DIR="/шлях/до/My Summer Car" ./build.sh

## Реліз на GitHub
    sudo apt install gh && gh auth login   # один раз
    ./release.sh 1.1                       # збірка + зіп + GitHub Release v1.1
