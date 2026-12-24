# Demeo Workshop for macOS

The [Workshop](../Demeo-Workshop/) as a Mac app: the same tabs, the same functions, in French or English. It works offline and has nothing else to install.

**Version 0.1.9, test version.** For macOS 13 or later, on Apple silicon and Intel.

The [user guide](../Demeo-Workshop/GUIDE.md) explains every function, for both systems.

## Install

1. Download [**DemeoWorkshop-Mac.zip**](https://github.com/runiiii60/Demeo-Mods/raw/master/Demeo-Workshop-Mac/DemeoWorkshop-Mac.zip), open it, and move *Demeo Workshop* to your *Applications* folder.
2. Open the app. It is not signed with an Apple developer account, so macOS blocks it the first time: go to *System Settings > Privacy & Security*, scroll down and click *Open Anyway*.
3. In *Settings* (*Paramètres*), check your game folder. The app looks in the usual Steam folder: `~/Library/Application Support/Steam/steamapps/common/Demeo`.

The app edits rulesets; it does not add mods to the game. Whether BepInEx and HouseRules run in the Mac version of Demeo has not been tested. Without them, you can still create rulesets here and use them on a Windows PC.

## Build

The page of the app is the one in [`Demeo-Workshop/src/www`](../Demeo-Workshop/src/www). On a Mac with the Xcode command line tools, run `src/build.sh`. GitHub does it at every change of the sources, runs the app on a real Mac and updates the download ([`workshop.yml`](../.github/workflows/workshop.yml)).
