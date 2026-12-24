# Demeo Workshop: user guide

Demeo Workshop is a free app for Windows and macOS to create and edit rulesets for Demeo, without writing code. A ruleset is a custom game mode, played with HouseRules. This guide covers version 0.1.9.

- [What it does](#what-it-does)
  - [What a ruleset needs in the game](#what-a-ruleset-needs-in-the-game)
- [Install and first start](#install-and-first-start)
  - [Windows 10 or 11 (64-bit)](#windows-10-or-11-64-bit)
  - [macOS 13 or later](#macos-13-or-later)
  - [Set your game folder](#set-your-game-folder)
- [Quick start](#quick-start)
  - [Change a ruleset you already have](#change-a-ruleset-you-already-have)
  - [Get a random ruleset in one click](#get-a-random-ruleset-in-one-click)
- [Rulesets](#rulesets)
- [Editor](#editor)
  - [Left column](#left-column)
  - [Rules](#rules)
  - [Decks and cards](#decks-and-cards)
  - [Stats](#stats)
  - [Scaling](#scaling)
  - [Perks and Leveling](#perks-and-leveling)
  - [JSON](#json)
- [Saving, backups and sharing](#saving-backups-and-sharing)
  - [Get an old version back](#get-an-old-version-back)
  - [Share a ruleset](#share-a-ruleset)
- [Generator](#generator)
  - [Rules to add](#rules-to-add)
  - [Boxes to tick](#boxes-to-tick)
  - [The result](#the-result)
- [Log analysis](#log-analysis)
  - [What the workshop learned from your games](#what-the-workshop-learned-from-your-games)
- [Reference](#reference)
- [Settings](#settings)
- [Troubleshooting](#troubleshooting)
  - [Limits of this test version](#limits-of-this-test-version)

## What it does

A ruleset (a custom game mode) is one `.json` file in the `HouseRules` folder of the game. It holds a list of rules, such as monster stats, start cards or maps. The Workshop opens, checks and writes that file for you.

| Tab | Use it to |
| --- | --- |
| Editor | Change a ruleset and check it for errors |
| Generator | Create a random ruleset that HouseRules can load |
| Log analysis | Find out why a game went wrong |
| Rulesets | See and open the rulesets installed in your game |
| Reference | Look up rules, monsters, cards and known bugs |
| Settings | Tell the app where your game is |

The **FR / EN** buttons at the top right change the language of the whole app. The app works offline and sends nothing.

### What a ruleset needs in the game

The app itself needs no mod. To play a ruleset, the game needs the plugins that its rules come from.

| Badge in the app | What the game needs | What it adds |
| --- | --- | --- |
| Original HouseRules | [HouseRules](https://github.com/orendain/DemeoMods) | The basic rules |
| Revolutions | [Demeo Revolutions](https://github.com/TheGrayAlien/DemeoMods/releases), TheGrayAlien’s version of HouseRules | Many more rules, and the Revolutions rulesets |
| DLL Ascended | [AscendedRules](https://github.com/runiiii60/Demeo-Mods/releases), on top of Revolutions | Custom levels and perks, scaling enemies, boss rules |

**One missing plugin hides the whole ruleset.** HouseRules skips a file that contains a rule it does not know, and says nothing in game. The **Needed** line in the Editor shows what each ruleset requires.

## Install and first start

### Windows 10 or 11 (64-bit)

1. Download [DemeoWorkshop.exe](https://github.com/runiiii60/Demeo-Mods/raw/master/Demeo-Workshop/DemeoWorkshop.exe) and double-click it. There is nothing to install.
2. The app is not signed, so Windows may show a warning. Click **More info**, then **Run anyway**.
3. If Microsoft Edge WebView2 is missing, the app offers to open its download page. Most PCs already have it.

### macOS 13 or later

1. Download [DemeoWorkshop-Mac.zip](https://github.com/runiiii60/Demeo-Mods/raw/master/Demeo-Workshop-Mac/DemeoWorkshop-Mac.zip), open it, and move **Demeo Workshop** to your Applications folder.
2. Open the app. macOS blocks it the first time, because it is not signed with an Apple developer account.
3. Go to **System Settings > Privacy & Security**, scroll down and click **Open Anyway**.

The Mac app creates and edits rulesets in the same way. Whether BepInEx and HouseRules run in the Mac version of Demeo has not been tested.

### Set your game folder

Do this once, before anything else.

1. Open **Settings**.
2. On Windows, click **Meta / Oculus** or **Steam** to fill in the usual folder. If your game is elsewhere, type its path: it is the folder that contains `HouseRules` and `BepInEx`.
3. Click **Save**. The app then lists what it found, with a ✓ or a ✗ on each line.

## Quick start

### Change a ruleset you already have

1. Open **Rulesets** and click **Copy** next to a ruleset. You work on a copy, and the original stays as it is.
2. Type a new name in **Ruleset name**. Two rulesets with the same name cannot both load.
3. Change what you want in the six Editor tabs.
4. Look at the counters on the left. Fix every **error**: HouseRules may ignore a ruleset that has one.
5. Click **Save**. The file goes into your `HouseRules` folder.
6. Restart the game and pick the ruleset in the HouseRules menu.

### Get a random ruleset in one click

1. Open **Generator** and click **Generate**.
2. Read **What was done** on the right. Click **Roll again** if you want another one.
3. Click **Export JSON** to put it in your game, or **Open in the editor** to adjust it first.

## Rulesets

This tab lists the rulesets found in your `HouseRules` folder and in its `ExampleRulesets` subfolder. The app reads them again every 2 minutes, or when you click **Re-read the HouseRules folder**.

Each line shows the number of rules, the errors and warnings, and the plugin the ruleset needs.

![The Rulesets tab: each installed ruleset with its rules, status and buttons](guide/rulesets.png)

| Button | What it does |
| --- | --- |
| Open | Opens the file itself. Your changes are then saved into it automatically. |
| Copy | Opens a copy with a new name. The original file is not touched. |
| Generate from | Uses the ruleset as the starting template of the Generator. |

## Editor

The left column describes the ruleset and holds the main buttons. The six tabs on the right change its content. They all edit the same ruleset: a change in one shows up in the others. **Undo**, at the top, takes back your last 50 changes.

![The Editor: ruleset name, counters and buttons on the left, rules on the right](guide/editor.png)

### Left column

| Item | What it does |
| --- | --- |
| Ruleset name, Description | The texts shown in the HouseRules menu |
| No DLL | Warns you when a rule needs AscendedRules.dll. Tick it for a ruleset meant for players who do not have it. |
| Errors, warnings, rules | Click a number to go to the next error, the next warning or the rule list |
| Needed | The plugins this ruleset requires |
| Estimated difficulty | A score out of 10, compared with your installed rulesets. Click it for details. |
| Save | Writes the ruleset into the `HouseRules` folder |
| Copy JSON, Download JSON | Copies the file, or saves it wherever you like, for example to share it |
| New | Starts an empty ruleset |
| Full JSON | Opens the JSON tab |
| Convert to a progressive ruleset | Creates a copy where heroes level up. See **Perks and Leveling** below. |
| Import a file | Opens a `.json` ruleset from anywhere on your computer |

### Rules

Each rule is one line. Click it to open its sheet, with an explanation, its settings and a check badge.

- **Add a rule:** type its name, an effect or a keyword in the search box, then pick it in the list.
- **Delete a rule:** click the red bin.
- **Close a sheet:** click ✕. The rule stays in the ruleset.
- **Dots:** red is an error that can stop the ruleset from loading, yellow is a trap, blue is a rule that needs a plugin, green is fine.

### Decks and cards

This tab changes most of a ruleset without touching a rule.

![Decks and cards: the monsters of each part of each floor](guide/decks.png)

- **Maps:** the maps the adventure can use. Only maps that exist in the game and are safe as a boss floor are offered.
- **Key holders and boss:** who holds the key on floors 1 and 2, and who is the boss.
- **Monster decks:** the monsters of each part of each floor. Double-click a number to change it. **0** (shown as ∞) means the monster comes back forever.
- **Start cards:** the hand of each hero at the start.
- **Cards on a critical hit:** the card each hero earns.

Click **×** to remove an item and use the **+** lists to add one. The **↗** links open the matching rule.

Keep at least one monster at **0** in every deck. A deck that runs out can freeze the floor while it loads.

### Stats

HP, armor, attack and movement of each monster and hero. Grey numbers are the values of the base game. Type a number to change it, or clear the box to go back to the game’s value.

![Stats: changed values have a green border](guide/stats.png)

- **+ other** adds a less common stat, such as critical hit chance.
- **Show all monsters** lists the ones that are not in your decks.
- Below the table, you can set immunities, effects when a piece is hit, and what it leaves behind when it dies.

### Scaling

| Block | What it sets |
| --- | --- |
| Enemy strength | A fixed multiplier for enemy attack and health, or a rise that follows the heroes’ average level |
| Card mana | How much mana heroes gain from attacks and from recycling cards |
| Monster spawns | How many monsters appear, and the wave around the boss |

A rise that follows the heroes’ level needs a progressive ruleset. That option and **Monster spawns** both need AscendedRules.

![Scaling: enemy strength, card mana and monster spawns](guide/scaling.png)

### Perks and Leveling

This tab builds rulesets where heroes level up during the game. It needs AscendedRules. If the plugin is missing, the tab shows a download link and a **Check again** button.

To start from an existing ruleset, click **Convert to a progressive ruleset**. You get a copy with **10 empty levels**. The original ruleset is not changed.

1. Choose how heroes level up. **Mana Base** gives a level each time the mana bar fills up. **Point Base** gives a level every 100 points, earned by actions.
2. Set the number of levels, 15 at most, and the points per action if you use Point Base.
3. In **Levels**, pick a hero, or **All** for everyone.
4. For each level, use **+ add a perk…** to choose the reward: a card, a free card, a bigger hand, a stat, or a bonus on a critical hit or on a kill.
5. Write the text shown at that level. **+ colour** adds a part in another colour, and the preview shows the result.
6. In **General settings**, write the intro message and the summary of the perks, and choose what the in-game display shows.

Perks start at level 2, because heroes begin at level 1 with their start cards.

![Levels: the rewards of the Sorcerer at level 2, with the coloured preview](guide/perks.png)

### JSON

The whole file as text, for people who prefer to edit it directly. Click **Check** to test it and **Apply** to use your changes. Until you click **Apply**, nothing is saved. Search with Ctrl+F, or Cmd+F on a Mac.

## Saving, backups and sharing

**A ruleset opened with Open saves itself** about 2 seconds after each change. The text next to **Save** tells you when it was done. A new, copied, converted or generated ruleset has no file yet: click **Save** once, and it then saves itself too.

Automatic saving stops in these cases, and the app says why:

- The ruleset has an error. The file keeps the last version without errors.
- You changed the ruleset’s name. **Save** then creates a new file and keeps the old one.
- You typed in the JSON tab and have not clicked **Apply**.
- Another program changed the file since you opened it. Open the ruleset again from **Rulesets**.

### Get an old version back

Each time you click Save, and at the first automatic save of a session, the app copies the previous file to `HouseRules/_backup_atelier`, with the date and time in its name. To go back, click **Import a file** and choose that copy.

The app asks before replacing a different ruleset that has the same file name.

### Share a ruleset

1. Click **Download JSON** and send the file.
2. The other player puts it in their own `HouseRules` folder, or opens it with **Import a file** and clicks **Save**.
3. Tell them which plugins are listed in **Needed**. In a multiplayer game, AscendedRules is only needed by the host.

## Generator

The Generator builds a ruleset from values already used in working rulesets, then checks it before showing it to you. It never changes the HP, attack or abilities of monsters at random.

![The Generator: options on the left, the generated ruleset on the right](guide/generator.png)

| Option | Choices |
| --- | --- |
| Starting template | None, a clean base, or one of your installed rulesets |
| Map biome | Forest, Elven, Madness (Town), Sewers, Desert, or all five mixed |
| Number of maps | 3, 2 or 1 (2 and 1 need Revolutions) |
| Difficulty | Easy, Medium, Hard |
| Amount of randomness | Light, Medium, Strong |
| Ruleset size | Compact (10–15 rules), Medium (18–26), Large (28–39) or Random |
| Floor content | Exact numbers of items per floor. **Auto** lets the app decide. |
| Base cards | Keep, remove or replace each hero’s basic card |

### Rules to add

Click a rule to change its state: dotted means random, filled means always, struck through means never. **All random**, **Check all** and **Exclude all** set the whole list. Level-up rules and hero stat bonuses are only added when you choose **always**.

### Boxes to tick

| Box | Effect |
| --- | --- |
| Use the Revolutions rules | Allows rules that need Demeo Revolutions |
| Allow the AscendedRules.dll rules | Allows rules that need AscendedRules. The app checks that you have it. |
| Board sync | Players who join see the same summoned monsters as the host. Needs AscendedRules 0.9.13. |
| Allow bosses as key holder | Big bosses can appear on floors 1 and 2 |
| Share potions | A potion also affects nearby heroes |
| Friendly fire | Hero attacks can hurt other heroes, as in the base game |

### The result

The right side shows the name, the estimated difficulty, the check result and the list of what was done. **Export JSON** saves the ruleset into your game, and **Open in the editor** lets you change it.

## Log analysis

Use this tab when a ruleset is missing from the menu, or when a game froze or crashed. The game writes what happens in two files, and the app reads them for you.

1. Right after the problem, click **Read the game’s LogOutput.log**. The game replaces this file each time it starts.
2. If the game froze, also click **Read Player.log**.
3. Open **Analysis**.

You can also choose files, drop them on the page, or paste a piece of a log that someone sent you.

The analysis shows the ruleset that was played, the rulesets that were refused and why, the known bugs it recognised, and the errors grouped together. When it knows a safe correction, it offers to fix the ruleset.

![Log analysis: the ruleset played and the known bugs recognised](guide/logs.png)

### What the workshop learned from your games

This list guides the Generator. Type the name of a rule, a monster or an ability, then click one of these:

- **Ban:** the Generator never uses it again.
- **Tested in game:** the Generator picks it more often.

## Reference

Four searchable pages. The app opens the last one you used.

| Page | What you find |
| --- | --- |
| Rules | The 124 rules, with their format and examples. Filter them by plugin. |
| Game data | The values of the base game: HP, attack and abilities of 146 pieces, cards, floors and levels |
| Knowledge | 20 articles on how rulesets work. Start with **The essentials in 20 rules**. |
| Known bugs | 42 sheets with the symptom, the cause and the fix |

## Settings

| Setting | When to change it |
| --- | --- |
| Game folder | Always check it once. Click **Meta / Oculus** or **Steam**, or type your own path. |
| HouseRules folder | Only if it is not inside the game folder |
| BepInEx folder | Only if it is not inside the game folder |
| Player.log file | Only if your log is not in its usual place |
| AscendedRules.dll is installed | Only if the app cannot see your game folder |

**Save** keeps the paths and checks them. **Check the folders** repeats the check. **Defaults** puts the usual paths back.

![Settings after a check: every folder was found](guide/settings.png)

## Troubleshooting

| Problem | What to do |
| --- | --- |
| The Rulesets tab is empty | Check the game folder in **Settings**. It must contain `HouseRules`. |
| The ruleset does not appear in the game | Restart the game. Then check the errors in the Editor, the plugins listed in **Needed**, and that no other ruleset has the same name. |
| My changes do not reach the game | Read the text next to **Save**, then restart the game. |
| The game freezes on a floor | Read both logs in **Log analysis**. Often a monster deck has no **0** entry. |
| Perks and Leveling asks for AscendedRules.dll | Install it in `BepInEx/plugins`, then click **Check again**. |
| Everything is in French | Click **EN** at the top right. |
| The Windows app shows an error and closes | Send the file `%LOCALAPPDATA%\DemeoModsWorkshop\erreur.txt` with your report. |

### Limits of this test version

- The app checks a ruleset against known rules and bugs. A ruleset without errors can still be unbalanced or behave oddly, so test it in game.
- The app does not install HouseRules, Revolutions or AscendedRules.
- It does not update itself. Download the latest version from [GitHub](https://github.com/runiiii60/Demeo-Mods/tree/master/Demeo-Workshop).

Report a problem on the [Issues page](https://github.com/runiiii60/Demeo-Mods/issues), with the ruleset’s `.json` file and `LogOutput.log`.
