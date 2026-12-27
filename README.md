<div align="center">

# 🐾 TamaPoke PC

**A retro Pokémon Tamagotchi that lives on your Windows desktop**

Hatch an egg, raise your Pokémon, take it for walks, battle gyms, and Mega Evolve — all in a tiny Poké Ball widget.

![Platform](https://img.shields.io/badge/platform-Windows-0078D6?style=flat-square)
![.NET](https://img.shields.io/badge/.NET-9.0-512BD4?style=flat-square)
![WPF](https://img.shields.io/badge/UI-WPF-5C2D91?style=flat-square)
[![License](https://img.shields.io/badge/license-MIT-green?style=flat-square)](./LICENSE)

🌐 **English** · [한국어](./README.ko.md) · 📘 [Manual](./MANUAL.md) · 🕹️ [Web version](https://tamapoke.gomdolit.com/)

<img src="./ScreenShot/Idle.jpg" width="300"/>&nbsp;&nbsp;<img src="./ScreenShot/battle.jpg" width="300"/>

</div>

---

## ✨ Highlights

| | | |
|:---:|:---:|:---:|
| 🥚 **Raise & Evolve**<br/><sub>Hatch, feed, play, sleep and bathe.<br/>Level up over real time and evolve.</sub> | 🚶 **Desktop Walks**<br/><sub>Your party roams the taskbar<br/>and digs items out of the grass.</sub> | ⚔️ **Battles & Gyms**<br/><sub>Wild battles, status effects, catching,<br/>and 64 gym leaders across 9 regions.</sub> |
| 💎 **Mega Evolution**<br/><sub>Earn the Mega Ring, collect stone shards,<br/>and Mega Evolve once per battle.</sub> | 📖 **Pokédex**<br/><sub>All 1,025 Pokémon, sorted by region.<br/>Fill it by hatching and catching.</sub> | 🌐 **Korean / English**<br/><sub>Switch languages instantly,<br/>including Pokémon and move names.</sub> |
| 🔥 **Survival & Defense**<br/><sub>Last 10 minutes among swarms of Pokémon,<br/>or guard the road for 25 waves.</sub> | 🏆 **Arena & Rankings**<br/><sub>Battle other trainers' Pokémon<br/>and climb the weekly ranking.</sub> | ☁️ **Cloud Save**<br/><sub>Pick up where you left off on the web<br/>with Google, and keep playing offline.</sub> |

---

## 📸 Screenshots

| Main screen | Sleeping at night | Feeding |
|:---:|:---:|:---:|
| <img src="./ScreenShot/Idle.jpg" width="260"/> | <img src="./ScreenShot/Idle2.jpg" width="260"/> | <img src="./ScreenShot/eat.jpg" width="260"/> |
| **Wild battle** | **Mega Evolution** | **Gym badges** |
| <img src="./ScreenShot/battle.jpg" width="260"/> | <img src="./ScreenShot/mega.jpg" width="260"/> | <img src="./ScreenShot/gym.jpg" width="260"/> |
| **Pokédex** | **Party** | **Bag & Mega Stones** |
| <img src="./ScreenShot/dex.jpg" width="260"/> | <img src="./ScreenShot/party.jpg" width="260"/> | <img src="./ScreenShot/bag.jpg" width="260"/> |

<div align="center">

**Walk mode — your party wanders across the taskbar**

<img src="./ScreenShot/walking.jpg" width="600"/>

| Survival | Defense |
|:---:|:---:|
| <img src="./ScreenShot/survival.jpg" width="380"/> | <img src="./ScreenShot/defense.jpg" width="380"/> |

| Settings | Updater |
|:---:|:---:|
| <img src="./ScreenShot/setting.jpg" width="260"/> | <img src="./ScreenShot/update.jpg" width="260"/> |

</div>

---

## 🚀 Getting Started

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (Windows 10 / 11; .NET 9 works too if you already have it).
2. Download the latest `TamaPoke_vX.X.X.X.zip` from [Releases](https://github.com/gomdolit-jeong/TamaPoke_PC/releases/latest) and extract it anywhere.
3. Run `TamaPoke.exe` and choose **Play as guest** or **Google sign-in** on the start screen. (If you have a Pokémon from an older version, you go straight to it.)
4. On the first run you'll be asked to download the Pokémon images — click **Yes** and the updater fetches them for you (takes a few minutes).

> The game screen is shown with Microsoft [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/), which Windows 11 and up-to-date Windows 10 already have.

> Your progress is saved automatically to `web-save.json` next to the program, with a backup in `web-save.bak.json`. The `save.json` of older versions is moved over on the first start and is never deleted.

> 🕹️ **Web version**: play right in your browser at **[https://tamapoke.gomdolit.com/](https://tamapoke.gomdolit.com/)**. Sign in to the same account with **Google sign-in** on the start screen or in the right-click menu, and your Pokémon syncs between PC and web — raise it offline on PC, and it uploads once you're back online.

---

## 🎮 How to Play

> 📘 For details on every feature, see the **[Manual](./MANUAL.md)**.

Drag the Poké Ball with the left mouse button to place it anywhere on your desktop.

### Care buttons
| Button | Action |
|:---:|---|
| 🍎 | **Feed** — choose a berry to fill *Fullness* |
| 🎮 | **Play** — pick a mini-game to raise *Joy* |
| 🌙 | **Sleep** — rest to recover *Energy* |
| 🫧 | **Bath** — keep *Hygiene* up |

### Menu (right-click or ☰)
**Right-click** the Poké Ball to open a small menu next to it. Scroll down with the mouse wheel to see the rest. ([What each item does](./MANUAL.md#right-click-menu))

<img src="./ScreenShot/menu.jpg" width="560"/>

⚔️ Battle · 🏆 Arena · 🔥 Survival · 🛡️ Defense · 🏅 Gyms · 📋 Profile (stats, moves, medals) · 📂 Party · 🎒 Bag · 📖 Dex · 🌿 Walk · 🍃 Return to the wild · ⚙️ Settings · Google sign-in · 🌐 Language · ⬇️ Updates

### Tray menu & shortcuts
| Menu | Shortcut | Description |
|---|:---:|---|
| Show TamaPoke | | Bring the Poké Ball back to the front, or end a walk |
| Walk mode | `Ctrl` + `W` | Let your party roam the desktop |
| Stay on top of the taskbar | | Keep walkers on top of the taskbar |
| Settings | `Ctrl` + `O` | Farewell age, walk options, notifications, hatch generations, save backup |
| User manual | | Open the manual in your browser |
| Update TamaPoke | `Ctrl` + `U` | Download data / images and check for a new version |
| Notify me about new versions | | Get a notification when a new version or new images are out |
| Quit | | Save everything and exit |

<sub>Shortcuts work while the main screen is focused.</sub>

---

## 🌟 Features in Detail

<details>
<summary><b>🥚 Life cycle & evolution</b></summary>

- Manage four stats — Fullness, Joy, Energy and Hygiene. Neglect causes care mistakes, and a Pokémon that is left alone too long may run away.
- Your Pokémon gains one level per hour of running time and evolves at its evolution level (evolution can be postponed).
- Shiny Pokémon, gender differences and regional forms can hatch.
- When the farewell age is reached, you say goodbye and a new egg begins.
</details>

<details>
<summary><b>🚶 Walk mode</b></summary>

- Party Pokémon walk around the desktop (or on top of the taskbar) at an adjustable size.
- Time keeps flowing: stats never drop below a safe floor, so nobody runs away while you're busy. The whole party grows, at ⅓ of the usual speed.
- Pokémon sometimes dive into the grass and find items such as Potions, Poké Balls — and Mega Stone shards.
- Pokémon that can Mega Evolve sometimes do so for a few minutes while walking. Set how many go and their size in Settings before you leave.
</details>

<details>
<summary><b>⚔️ Battles, catching & gyms</b></summary>

- Turn-based battles with type matchups, STAB, dodging and status conditions (burn, poison, bad poison, paralysis, sleep, freeze).
- Speed decides who moves first (the slower side still gets a chance), and stat moves like Growl or Swords Dance change stats up to ±6 stages.
- Weaken wild Pokémon and throw Poké Balls to catch them — if your party is full, choose who to send away.
- Challenge 64 gym leaders from Kanto to Paldea in order, and rematch the ones you've beaten.
- Learn new moves after winning.
</details>

<details>
<summary><b>💎 Mega Evolution</b></summary>

- Earn the **Mega Ring** by collecting 8 gym badges.
- Collect **10 shards** to complete a Mega Stone. Shards come from wild battles, gym wins and walk mode, mostly for your lead and party Pokémon.
- Press **💎 Mega Evolve** in battle — once per battle, without using your turn. Stats and types change to the Mega form until the battle ends.
- Every Mega form with a sprite is supported, including the new Mega Evolutions from *Legends: Z-A*, and Primal Reversion.
</details>

<details>
<summary><b>🔥 Arena, Survival & Defense</b></summary>

- **Arena**: battle Pokémon registered by other trainers, or computer trainers, for your weekly score (needs an internet connection and a Google sign-in).
- **Survival**: last 10 minutes as the first stage of a Pokémon you've caught. Attacks are automatic, and each level-up lets you pick a move or an upgrade.
- **Defense**: place Pokémon beside the road and hold off 25 waves. Three of the same Pokémon merge and evolve.
- Survival and Defense work offline, and your records go up on the weekly ranking when you're signed in.
</details>

<details>
<summary><b>🛡️ Safe saves & data</b></summary>

- Saves are written safely and backed up, and a damaged save is restored automatically from the backup.
- Sign in with Google to save online too and continue in the web version. If you played in both places, TamaPoke asks which save to use.
- On startup, missing or damaged data files and sprites are detected, and the updater opens with only the needed items checked.
- Pokémon and forms newly added to the web version are checked once a day and downloaded automatically (once the Pokémon images are installed).
</details>

---

## 🛠️ Tech Stack

- **Language**: C#
- **Framework**: WPF on .NET 9
- **Game screen**: the [web version](https://tamapoke.gomdolit.com/)'s screen files (Blazor WebAssembly), bundled and shown with WebView2 inside the round window
- **Architecture**: MVVM
- **Data**: JSON (game data from [PokéAPI](https://pokeapi.co/), save files, translations)

---

## 🔗 References (Open Source Projects)

This desktop project was reimagined for the desktop environment by referencing the game loops, planning, and ideas from the following embedded/web-based original `TamaPoke` projects:

* [socquique/TamaPoke](https://github.com/socquique/TamaPoke) — Original firmware and basic Tamagotchi mechanics.
* [ShadowEnemyx/TamaPoke (Expanded Update)](https://github.com/ShadowEnemyx/TamaPoke/tree/tamapoke-expanded-update) — Expanded features and content references.
* [DylanPDao/TamaPoke](https://github.com/DylanPDao/TamaPoke) — Battle and additional system expansion ideas.

---

## 📝 Credits & Acknowledgements

* **Sprite Assets**: All Pokemon dot sprites used in this game utilize the original resources from the Pokemon Mystery Dungeon community's open-source project, [PMDCollab/SpriteCollab](https://github.com/PMDCollab/SpriteCollab). Deep thanks to the community contributors for providing high-quality sprites.
  * These resources are used strictly for non-commercial purposes under the **Creative Commons Attribution-NonCommercial 4.0 International (CC BY-NC 4.0)** license.
  * Read the full license: [https://creativecommons.org/licenses/by-nc/4.0/](https://creativecommons.org/licenses/by-nc/4.0/).
* **Badge Images**: Gym badges are 32×32 pixel art made for this project, based on the official badge designs (The Pokémon Company / Nintendo / Game Freak).
* **Game Data**: Pokémon names, base stats, evolutions, moves and Mega Evolution data were generated from [PokéAPI](https://pokeapi.co/) ([PokeAPI/api-data](https://github.com/PokeAPI/api-data), BSD-3-Clause). The ability data used in Survival comes from [PokeAPI/pokeapi](https://github.com/PokeAPI/pokeapi) (BSD-3-Clause).
* **Survival Moves**: The signature moves in Survival were compiled from [pkmn/randbats](https://github.com/pkmn/randbats). Copyright (c) 2020-2024 pkmn contributors, MIT License (full text in `Web/data/survival_moves.LICENSE.txt`).
* **Disclaimer**: This is a non-commercial fan project. All copyrights and trademarks related to Pokémon belong to Nintendo, Creatures Inc., and GAME FREAK inc.

---

## ⚖️ License

- **Source code**: [MIT](./LICENSE). The MIT license covers the source code only.
- **Images and data**: Sprites, gym badges and Pokémon names/data belong to their respective owners (see Credits above) and are **not** covered by the MIT license. They may be used for **non-commercial purposes only**.
- Pokémon © Nintendo / Creatures Inc. / GAME FREAK inc. This project is unofficial and not affiliated with or endorsed by them.
