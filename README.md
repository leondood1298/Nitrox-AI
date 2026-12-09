<p align="center">
    <img src="https://i.imgur.com/ofnNX5z.gif" alt="Nitrox Subnautica Multiplayer Mod" />
</p>

# Nitrox-AI

**Subnautica as it was made, now with your friends.** Nitrox-AI is a fork of [Nitrox](https://github.com/SubnauticaNitrox/Nitrox), the open-source multiplayer mod for [Subnautica](https://unknownworlds.com/subnautica/). It syncs much of what Nitrox does not sync yet, and it adds no new items or content. You play the same game, together.

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](https://www.gnu.org/licenses/gpl-3.0)
[![Latest release](https://img.shields.io/github/v/release/leondood1298/Nitrox-AI)](https://github.com/leondood1298/Nitrox-AI/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/leondood1298/Nitrox-AI/total)](https://github.com/leondood1298/Nitrox-AI/releases)
![Windows | Linux](https://img.shields.io/badge/platform-Windows%20x64%20%7C%20Linux%20x64%20%7C%20Linux%20arm64-informational)

> [!WARNING]
> This is **not** an official Nitrox release, and the Nitrox team does not support it. Please report its bugs [here](https://github.com/leondood1298/Nitrox-AI/issues), not to them.

## Why Nitrox-AI

- **The whole story, together.** From the Lifepod to the rocket launch: data boxes, Precursor terminals, the cure, the Sunbeam and a launch that waits for everyone aboard.
- **Tested by playing.** Besides the unit tests, bots played the whole story unattended with up to four players at once, and ran a 2.5-hour session with rejoins and a server restart.
- **Nothing new to learn.** No new items, modules or content. If it works one way in single player, it works that way here; the few places where several players need a rule are listed [below](#what-works-differently-with-several-players).
- **A server that checks what it is sent.** It checks every packet's type and size before reading it, decides who may change power, Scanner Room, vehicle, Cyclops, plant and creature data, and ties player names to per-world keys.
- **Windows and Linux downloads.** Every release has zips for Windows x64, Linux x64 and Linux arm64.
- **Newer than the latest Nitrox release.** Built on the Nitrox 1.9 development code, not the 1.8.1 release.

## What it syncs that Nitrox doesn't yet

Compared with the code of the latest official release, Nitrox 1.8.1:

| | Nitrox 1.8.1 | Nitrox-AI |
|---|---|---|
| Scanner Rooms: scans, targets and camera drones | not synced | synced |
| Base power: the charge of solar panels, thermal plants and reactors | not synced | synced |
| Picture frames | not synced | synced, pictures kept on the server |
| Creature health and infection | not synced | synced |
| Water filtration machines and spotlights | not synced | synced |
| The Precursor gun's terminal and bulkhead doors | not synced | synced |
| Fires | shown to others, gone after a rejoin | kept, with regrowth |
| Cyclops damage points | shown to others, not kept | kept, with part-finished repairs |
| Vehicle damage | only from what the vehicle's own player simulates | from any creature or player, shown to everyone |
| Blueprints from data boxes and story goals | partly | synced |
| Packet type and size checks before reading, names tied to keys | no | yes |

Farming, containments, eggs, the radio and the Sunbeam already sync in Nitrox 1.8.1; here they got fixes for cases where two players act at once or a player joins later. The full list of changes is in the [release notes](https://github.com/leondood1298/Nitrox-AI/releases).

## What works differently with several players

Nitrox-AI adds no new items. A few rules exist because several players share one world:

- **Rocket launch:** the rocket launches only when every player in the world is aboard, and all get the ending together.
- **Infection and the cure:** shared by the whole world. When one player is cured, everyone is, also players who join later.
- **Sleeping:** the night is skipped when every player in the game is in bed (as in the Nitrox 1.9 code).

## Who it is for

- 2 to 4 friends who want to play the real game through, start to finish.
- Players who want more of the game synced than official Nitrox syncs today.
- Hosts who want a server that checks what clients send.

If you want new co-op mechanics or new content, other forks of Nitrox add those. Nitrox-AI keeps the game as it is.

## How to play

1. Install the [.NET 11 Runtime and the ASP.NET Core 11 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/11.0).
2. Download the zip for your system from the [latest release](https://github.com/leondood1298/Nitrox-AI/releases/latest) and unpack it outside your game folder.
3. Start `Nitrox.Launcher`. Installing, hosting and joining work as in Nitrox, so the [Nitrox setup guide](https://nitrox.rux.gg/wizard) applies.

Every player and the server need the same Nitrox-AI build. It cannot connect to official Nitrox, and official Nitrox cannot connect to it. Worlds saved with official Nitrox may not load, so back up your saves first.

## Known limits

- Most testing was done by bots on Windows. Looks, sounds and animations as other players see them were checked less than the sync itself.
- The Linux downloads are built for every release but were not run in our tests.
- Each release's notes list its known issues.

## Problems, bugs and issues

Please report them in the [issues of this repository](https://github.com/leondood1298/Nitrox-AI/issues), after checking that the bug isn't reported already. When the launcher crashes, its crash window opens a report with the crash text filled in.

## Building it

You need the .NET 11 SDK and Subnautica installed. Then run `dotnet build Nitrox.slnx -c Release`. The Nitrox [developer documentation](https://subnauticanitrox.github.io/Documentation/) describes the development setup, which is the same for this fork.

## Credits

Nitrox-AI exists thanks to Nitrox, made by the Nitrox team and its many contributors: https://github.com/SubnauticaNitrox/Nitrox. All credit for the mod itself goes to them. Like Nitrox, it is licensed under the GNU General Public License v3.0.

### Why the name 'Nitrox'?
Nitrox is an alternative air mixture, used by scuba divers, to achieve longer bottom times. As a mod, it will provide a new dimension of gameplay to extend your enjoyment.
