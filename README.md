# IZ_PLANETA_MSC

Мод Planeta (мопед) для My Summer Car (MSCLoader). Мультиплеєр через WreckMP.

## Встановлення
1. `IZ_plnetaV2/PlanetaOR.dll` -> `My Summer Car/Mods/`
2. `IZ_plnetaV2/Assets/Planeta/PlanetaWreck.dll` і `planeta5` -> `My Summer Car/Mods/Assets/Planeta/`

Без WreckMP мод працює в одиночному режимі й не падає. Мультиплеєр вмикається сам, коли WreckMP_Ref.dll є в грі.

## Збірка (Linux)
    sudo pacman -S mono        # або: sudo apt install mono-mcs
    cd IZ_plnetaV2/source
    MSC_DIR="/шлях/до/My Summer Car" INSTALL=1 ./build.sh

Якщо WreckMP_Ref.dll нема, збірка йде проти заглушки (`source/stub`).

## Що виправлено
Помилка "classes in the module cannot be loaded ... WreckMP_Ref": PlanetaOR.dll більше не посилається на WreckMP_Ref. Усе, що торкається WreckAPI, винесено в окремий PlanetaWreck.dll, який підвантажується лише коли WreckMP присутній.
