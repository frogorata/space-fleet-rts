# Space Fleet RTS

**English** · [Русский](README.ru.md)

Design ships one block at a time, build an economy around asteroid fields, and command your fleet in real time. Face the AI, challenge friends or team up against bots in matches with up to 10 players.

**[Download for Windows x64](https://github.com/frogorata/space-fleet-rts/releases/latest/download/SpaceFleetRTS-Windows-x64.zip)** · [All releases](https://github.com/frogorata/space-fleet-rts/releases) · [Multiplayer guide](docs/MULTIPLAYER.en.md)

![Two fleets battling for control of a sector](docs/images/battle-en.png)

## First launch

1. Download **SpaceFleetRTS-Windows-x64.zip** above. GitHub’s **Code → Download ZIP** contains the source project.
2. Extract the entire archive into a new folder. Keep `data_SpaceFleetRTS_windows_x86_64` next to **SpaceFleetRTS.exe**.
3. Run **SpaceFleetRTS.exe**. Press **F1** during a match for help. No separate engine or SDK is needed.

New installations start in English. Older profiles keep Russian. To switch, go to **Settings → Language / Язык** in the main menu and choose **Save and back**. If your menu is in Russian, select **Настройки → Language / Язык → English → Сохранить и назад**.

## Your first match

Try **Play → Skirmish → First Contact**. In **Attrition**, select your builder, place a mine on an ore deposit and build a shipyard. Destroy the opposing bases to win. In **Control**, hold capture points to reach 500 points first. Use **Sandbox** to try new designs without opponents.

| Action | Default control |
| --- | --- |
| Select ships or structures | Left-click or drag a box |
| Give an order / queue an order | Right-click / Shift + right-click |
| Place a structure with builders | B, then left-click or drag a row |
| Repair a structure | Select a builder and right-click the damaged structure |
| Open ship designer | Tab |
| Pan and zoom | WASD or middle mouse button, scroll wheel |

## Play together

Everyone needs the same game version. Open **Play → Multiplayer**.

- **Host** — select **Host via Playit**, enter the public tunnel address and port, then select **Create room → Copy for internet**. [One-time setup](docs/MULTIPLAYER.en.md#host-via-playit)
- **Guest** — select **Join by code**, paste the full invitation and click **Join**. Guests only need the game.
- **LAN** — use **Create room** and share the LAN invitation.

Use A1 and B1 for a duel. For co-op, put both players on team A and add bots on team B. Each team can have up to five players.

<details>
<summary>Match reports</summary>

Compare income, total earnings, fleet value, structures and net worth. Hover over the chart to see each player’s values at a specific time.

![Post-match net worth chart with sample data](docs/images/results-en.png)

</details>

## Development

Built with Godot 4.7.2 .NET, C# and .NET 8. Open `project.godot` with the .NET edition of Godot, let it import the project and run `dotnet build` from the repository root. Press F5 in the editor to play.

[Build and release notes (Russian)](docs/DEVELOPMENT.md) · [Changelog](CHANGELOG.md) · [Report a bug](https://github.com/frogorata/space-fleet-rts/issues/new)

This is an alpha. Please include the version number, map and steps to reproduce the issue. Hide invitations and server addresses before sharing screenshots.
