# XIVRolladeck Plugin

**See who's spinning in Eorzea right now — and get there without ever leaving the game.**

XIVRolladeck is a Dalamud plugin that brings the [XIV Rolladeck](https://xivrolladeck.com) DJ and venue directory directly into Final Fantasy XIV. Track your favourite DJs, browse open venues, and save housing addresses for one-click teleporting.

---

## Features

- **Live DJ feed** — see every DJ currently streaming, their viewer count, and which venue they're playing at
- **Live venue feed** — browse venues open right now, including event name and location
- **Track favourites** — star any DJ or venue to keep them pinned in your saved tab
- **Save addresses** — save a housing address directly from the plugin for quick in-game navigation (requires the [Lifestream](https://github.com/NightmareXIV/Lifestream) plugin)
- **Status at a glance** — avatar borders show live status, saved status, and whether a DJ is playing at one of your saved venues
- **Offline saved cards** — your tracked DJs and venues are still listed when they're not live
- **Venue detection** — automatically notified when you enter a housing plot where a DJ is live; clickable toast + optional Echo chat line with watch link; configurable cooldown; all five housing districts supported
- **Account sync** (beta) — link your xivrolladeck.com account with a 6-char link code; saved DJs and venues sync to your web account in real time; web is source of truth; supports multiple linked installs per account; Saved tab relabelled "Fav DJs / Fav Venues" when linked
- **Party Finder companion** — when the Party Finder window opens, XIV Rolladeck auto-opens beside it (left side, same height); position and size lock to match; optionally closes when Party Finder closes

---

## Installation

XIVRolladeck is distributed as a custom Dalamud plugin repository.

1. Open **Dalamud Settings** (`/xlsettings`)
2. Go to the **Experimental** tab
3. Under **Custom Plugin Repositories**, paste the following URL and hit **+**:

```
https://plugin.xivrolladeck.com/repo.json
```

4. Click **Save & Close**
5. Open the **Plugin Installer** (`/xlplugins`), search for **XIVRolladeck**, and install

---

## Usage

Open the plugin window with `/rolladeck` or from the Dalamud plugin menu.

| Tab | What it shows |
|-----|--------------|
| **Live DJs** | All DJs currently streaming on Twitch |
| **Live Venues** | Venues open right now via event or Discord |
| **Saved DJs** / **Fav DJs** | Your tracked DJs (live at top, offline below); "Fav DJs" when account is linked |
| **Saved Venues** / **Fav Venues** | Your tracked venues (live at top, offline below); "Fav Venues" when account is linked |

**Starring** a DJ or venue (★ next to their name) adds them to your saved tabs.
**Go to Venue** and **Save Address** require the [Lifestream](https://github.com/NightmareXIV/Lifestream) plugin — they appear greyed out with a tooltip if it isn't installed.
**Unlink This Install** (in the Account tab) requires holding **Ctrl** while clicking to prevent accidental unlinking.

Config tabs: **General · Venue Detection · Party Finder · Filters · Debug**
> The **Account** tab is in beta — enable it by typing `/rolladeck beta` in chat.

---

## Links

- **Website:** [xivrolladeck.com](https://xivrolladeck.com)
- **Submit your DJ or venue:** [xivrolladeck.com](https://xivrolladeck.com)
- **Discord:** Listed on the website

---

## For DJs & Venue Managers

The plugin pulls live data directly from XIV Rolladeck. To appear in the plugin, your DJ or venue profile needs to be listed on [xivrolladeck.com](https://xivrolladeck.com). Listings are free.

---

## Issues & Feedback

Found a bug or have a suggestion? Open an issue on this repository or reach out via the XIV Rolladeck Discord.
