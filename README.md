<p align="center">
    <img src="https://i.imgur.com/ofnNX5z.gif" alt="Nitrox Subnautica Multiplayer Mod" />
</p>

# Nitrox-AI
A fork of <a href="https://github.com/SubnauticaNitrox/Nitrox">Nitrox</a>, the open-source multiplayer modification for the game <a href="https://unknownworlds.com/subnautica/">Subnautica</a>, that syncs much of what Nitrox does not sync yet.

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](https://www.gnu.org/licenses/gpl-3.0)
[![GitHub release (latest by date)](https://img.shields.io/github/v/release/leondood1298/Nitrox-AI)](https://github.com/leondood1298/Nitrox-AI/releases)

> [!WARNING]
> This is **not** an official Nitrox release, and the Nitrox team does not support it. Please do not report its bugs to them.

## FAQ

### What does it add to Nitrox?
Nitrox-AI is built on the Nitrox 1.9 development code. On top of it, it syncs:

* Fires, Cyclops health and vehicle damage
* Scanner Rooms (scans, targets and cameras) and base power
* Creatures, the Seamoth, the Prawn Suit and the Cyclops, including passengers
* Base devices, picture frames, farming, containments, eggs and hatching
* The story, from radio messages and locked blueprints to Precursor doors, the cure, the Sunbeam and the rocket launch (the launch needs every player aboard)

The server also checks every packet before reading it, decides who may change each kind of world data, and ties player names to per-world keys.

The full list of changes is in the <a href="https://github.com/leondood1298/Nitrox-AI/releases">release notes</a>.

### How was it tested?
Besides the unit tests, bots played the game unattended with up to four players at once:
- building and stress runs
- large worlds with big bases
- the whole story from the Lifepod to the rocket launch
- a 2.5-hour soak with rejoins and a server restart

Looks, sounds and animations as other players see them were checked less than the sync itself.

### How can I play this mod?
1. Install the <a href="https://dotnet.microsoft.com/en-us/download/dotnet/11.0">.NET 11 Runtime and the ASP.NET Core 11 Runtime</a>.
2. Download the zip for your system from the <a href="https://github.com/leondood1298/Nitrox-AI/releases">latest release</a> (Windows x64, Linux x64 or Linux arm64) and unpack it outside your game folder.
3. Start `Nitrox.Launcher`. Installing, hosting and joining work as in Nitrox, so the <a href="https://nitrox.rux.gg/wizard">Nitrox setup guide</a> applies.

Every player and the server need the same Nitrox-AI build: it cannot connect to official Nitrox, and official Nitrox cannot connect to it. Worlds saved with official Nitrox may not load, so back up your saves first.

### Problems/bugs/issues
Please report them in the <a href="https://github.com/leondood1298/Nitrox-AI/issues">issues of this repository</a>, after checking that the bug isn't reported already. When the launcher crashes, its crash window opens a report with the crash text filled in. Known issues are listed in each release's notes.

### How can I build it?
You need the .NET 11 SDK and Subnautica installed, then run `dotnet build Nitrox.slnx -c Release`. The Nitrox <a href="https://subnauticanitrox.github.io/Documentation/">developer documentation</a> describes the development setup, which is the same for this fork.

### Credits
Nitrox-AI exists thanks to Nitrox, made by the Nitrox team and its many contributors: https://github.com/SubnauticaNitrox/Nitrox. All credit for the mod itself goes to them. Like Nitrox, it is licensed under the GNU General Public License v3.0.

### Why the name 'Nitrox'?
Nitrox is an alternative air mixture, used by scuba divers, to achieve longer bottom times. As a mod, it will provide a new dimension of gameplay to extend your enjoyment.
