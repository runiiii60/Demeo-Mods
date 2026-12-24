# Demeo Workshop

A Windows app to create and edit Demeo rulesets (custom game modes) for HouseRules and AscendedRules. It works offline and has nothing to install.

**Version 0.1.9, test version.** On a Mac, see [`Demeo-Workshop-Mac/`](../Demeo-Workshop-Mac/).

**New here? Read the [user guide](GUIDE.md):** every tab and function, with pictures.

## What it does

- Edit a ruleset: rules, decks and cards, stats, scaling, perks and levels, or the JSON itself. Errors are shown as you type.
- Generate a random ruleset.
- Read the game's logs and spot known errors.
- Look up every rule, piece and ability of the game.

The interface opens in French on a French Windows and in English on any other. The FR / EN button, top right, changes it.

## Install

1. Download [**DemeoWorkshop.exe**](https://github.com/runiiii60/Demeo-Mods/raw/master/Demeo-Workshop/DemeoWorkshop.exe) and run it. It is not signed, so Windows may show a warning: click *More info*, then *Run anyway*.
2. In *Settings* (*Paramètres*), choose your game folder: Meta / Oculus or Steam.

It needs Windows 10 or 11, 64-bit, with Microsoft Edge WebView2, which is normally already there.

A ruleset opened from your `HouseRules` folder is saved there automatically while you edit it. The previous version is kept in `HouseRules/_backup_atelier`.

Rulesets made with it may use rules from [Demeo Revolutions](https://github.com/TheGrayAlien/DemeoMods/releases), TheGrayAlien's enhanced version of HouseRules. The editor says so when a ruleset needs it: the original HouseRules would refuse that ruleset.

The source code is in [`src/`](src/). GitHub builds the app again, runs it on a real Windows machine and updates the download at every change of the sources ([`workshop.yml`](../.github/workflows/workshop.yml)).
