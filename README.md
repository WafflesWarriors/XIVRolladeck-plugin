# XIV Rolladeck

A [Dalamud](https://goatcorp.github.io/) plugin for Final Fantasy XIV that brings the [XIV Rolladeck](https://xivrolladeck.com) live DJ and venue tracker directly into your game.

See who's spinning in Eorzea right now — and teleport there without ever leaving the game.

---

## Features

- **Live DJs** — See every DJ currently streaming from an in-game venue, including their name, stream viewer count, data center, world, venue name, and housing address.
- **Live Venues** — Browse the same data organized by venue instead of by DJ.
- **Track DJs & Venues** — Star any DJ or venue to save them. You'll see at a glance whether they're live or offline, and your saved list persists between sessions.
- **In-game notifications** — Get a Dalamud toast notification the moment a DJ or venue you've tracked goes live.
- **One-click teleport** — If you have the [Lifestream](https://github.com/NightmareXIV/Lifestream) plugin installed, you can teleport directly to any venue's housing address with a single button.
- **Lifestream address book** — Save a venue's address to Lifestream's address book under a "Rolladeck addresses" folder so you can revisit it later.
- **Search & filter** — Filter the live list by DJ name or venue name, and set a default Region, Data Center, or World in settings so your home region is always front and center.
- **Auto-refresh** — The live list updates automatically in the background. The interval is configurable from 30 seconds to 10 minutes.

---

## Installation

XIV Rolladeck is distributed as a custom Dalamud repository. Updates are delivered automatically through the plugin installer once you've added the repo.

1. Open the Dalamud settings (`/xlsettings`) and go to **Experimental**.
2. Add the following custom repository URL:
   ```
   https://raw.githubusercontent.com/Yodhrin13/XIVRolladeck/master/repo.json
   ```
3. Click **Save & Close**, then open the plugin installer (`/xlplugins`), search for **XIVRolladeck**, and install it.

---

## Usage

Type `/rolladeck` in chat to open the main window. You can also open it from the Dalamud plugin list.

### Tabs

| Tab | What it shows |
|-----|---------------|
| **Live DJs** | All DJs currently live, with their viewer count, world, venue, and address |
| **Live Venues** | All open venues, organized by location |
| **Saved DJs** | Your tracked DJs — split into live now and offline |
| **Saved Venues** | Your tracked venues — split into live now and offline |

### DJ & Venue Cards

Each card has a row of action buttons:

- **Copy Address** — Copies the housing address to your clipboard.
- **Go to Venue** — Teleports you to the venue using Lifestream *(requires Lifestream plugin)*.
- **Open Stream** — Opens the DJ's stream. By default this uses the Rolladeck watch page (`xivrolladeck.com/?watch=username`); you can switch to direct Twitch links in settings.
- **Track / Untrack** — Adds or removes the DJ or venue from your saved list.
- **Save to Address Book** — Adds the venue to Lifestream's address book under a "Rolladeck addresses" folder *(requires Lifestream plugin)*.

---

## Configuration

Open the config window by clicking **Config** in the main window header, or via the Dalamud plugin settings.

| Setting | Default | Description |
|---------|---------|-------------|
| Show viewer count | On | Displays the Twitch viewer count on each DJ card |
| Open streams using Rolladeck watch page | On | Opens `xivrolladeck.com/?watch=...` instead of going directly to Twitch |
| Enable auto-refresh | On | Automatically refreshes the live list in the background |
| Auto-refresh interval | 360s | How often to refresh, from 30 to 600 seconds |
| Default Region / Data Center / World | (Any) | Pre-filters the live list to your home server |

---

## Requirements

- **Final Fantasy XIV** (obviously)
- **Dalamud** API level 14 or higher
- **[Lifestream](https://github.com/NightmareXIV/Lifestream)** *(optional)* — required for the "Go to Venue" teleport and address book features

---

## About XIV Rolladeck

[XIV Rolladeck](https://xivrolladeck.com) is a community platform for tracking live DJ sets happening in FFXIV player housing. DJs register their streams on the website, and the data is published to a live API that this plugin reads from.

This plugin is the official companion plugin for the XIV Rolladeck platform.
