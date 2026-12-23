# Workshop for macOS

The [Workshop](../Workshop/) as a Mac app: the same tabs, the same functions, in French or English. It works offline and has nothing else to install.

**Version 0.1.7, test version.** For macOS 13 or later, on Apple silicon and Intel.

## Install

1. Download [**DemeoModsWorkshop-Mac.zip**](https://github.com/runiiii60/Demeo-Mods/raw/master/Workshop-Mac/DemeoModsWorkshop-Mac.zip), open it, and move *Demeo Mods Workshop* to your *Applications* folder.
2. Open the app. It is not signed with an Apple developer account, so macOS blocks it the first time: go to *System Settings > Privacy & Security*, scroll down and click *Open Anyway*.
3. In *Settings* (*Paramètres*), check your game folder. The app looks in the usual Steam folder: `~/Library/Application Support/Steam/steamapps/common/Demeo`.

The app edits game modes; it does not add mods to the game. Whether BepInEx and HouseRules run in the Mac version of Demeo has not been tested. Without them, you can still create modes here and use them on a Windows PC.

## Build

The page of the app is the one in [`Workshop/src/www`](../Workshop/src/www). On a Mac with the Xcode command line tools, run `src/build.sh`. GitHub does it at every change of the sources, runs the app on a real Mac and updates the download ([`workshop.yml`](../.github/workflows/workshop.yml)).
