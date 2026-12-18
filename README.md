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
| Place a structure with builders | Click a build icon, then left-click or drag a row. B or middle-click repeats the choice |
| Switch the active blueprint | Click another build icon |
| Create or select a squad | Shift + 1–9 to assign, number to select |
| Disband a squad | Click × on the card to free the number and keep the selection |
| Repair a ship or structure | Select builders and right-click a damaged unit or building you own |
| Accelerate production | Right-click an undamaged shipyard with builders |
| Open ship designer | Tab |
| Pan and zoom | WASD or middle-drag, scroll wheel |

Choose the dark theme for black space on the battlefield, minimap and map previews. The light theme keeps a pale sky.

## New sectors in 0.9.4

Pick a card in **Skirmish** or in a multiplayer lobby. Amber diamonds mark guarded nodes. Destroy every guard at the node before capturing it or building a mine. Guards attack all teams and never respawn. Starting zones and Sandbox are free of guards. Select a builder and right-click a visible wreck to recover alloy.

| Sector | Size | Nodes | Opening |
|---|---|---:|---|
| Dead Zone | 12,000 × 8,000 | 5 | Salvage six abandoned stations and nearby ship hulls. |
| Forgotten Bastion | 16,000 × 10,000 | 7 | Build a shipyard first when all deposits are guarded. The central node has a shield station. |
| The Great Void | 24,000 × 15,000 | 3 | Secure your near deposit and protect the long route to the center. |
| Saturn’s Ring | 18,000 × 12,000 | 9 | Use gaps in the asteroid belt to flank the center. |
| Last Stand | 24,000 × 16,000 | 12 | Split up to cover both flanks and four fortified nodes in battles up to 5v5. |

## Defense and supplies

Shields stop only energy weapons. A **laser interceptor** costs 260 alloy, covers 310 units and stores five pulses. It recharges one pulse every two seconds. A ship's **point-defense laser** draws 12 energy per pulse within 190 units. One pulse stops a bullet or shell. A missile takes three, so keep flak for missile volleys. For long-range fire, upgrade a turret to **artillery** (range 1,300 or 1,550 at T2).

An amber magazine marks 20% ammo or less. Red means the ship cannot fire its ammo weapons. Select a repair dock to see its 350-unit service radius. Each of your ships in range receives 18 rounds/s at T1 or 30 at T2 for free. You can disable alloy-funded repairs without stopping resupply. Click a stack in a mixed selection to control matching structures together.

## Tactical pause and speed

- **Space** pauses or resumes the battle. You can move the camera, select units and issue orders while paused. Ships move when play resumes.
- **− / +** step through ×0.25, ×0.5, ×1, ×2 and ×4. The number pad and the buttons beside the clock work too. While paused, choose the speed for resuming. Change the shortcuts in **Settings → Controls**.
- **Esc** cancels the active order mode or opens the match menu. The **Menu** button is in the upper left. Closing the menu preserves tactical pause.
- Online, the menu is local. Pausing, resuming and changing speed require all connected players to agree within 20 seconds.

## Orders and match history

- Select turrets to see their range. Right-click a visible enemy in range to focus fire. Shift + right-click adds targets in order, up to 16. Right-click empty space to resume automatic fire.
- A standard builder adds 50% production speed while assisting a shipyard, up to 3× total speed. Builders can follow damaged ships and repair them for alloy after four seconds without damage. Repair a damaged yard first, then right-click again to assist production.
- Select your HQ to upgrade it to T2 for 10,000 alloy. After 18 seconds it gains 50% more maximum HP and two guns. Downgrades take half the upgrade time rounded up and refund half the cost on completion. Canceling a downgrade keeps the upgrade.
- **Match history** in the main menu stores the last 20 completed matches locally. Select one to reopen its five charts.

## Playing against bots

In **Attrition**, bots build a mine before a shipyard if a deposit is available. They expand to more deposits, upgrade mines and replace destroyed turrets near their HQ and mines. In **Control**, bots start with a shipyard and send ships to capture points.

## Ship design

Shipyards show one, two or three lights per side for their tier. Repair docks use a green cross, shield stations a cyan crystal and mines an amber core.

Zoom in on a working yard to see two lasers assemble your design. The faint outline shows the remaining modules. If a finished ship stays in the dock with a full progress bar, clear space around the yard for launch.

Zoom in during battle to see which side took fire. Hard hits strip away plating and expose the frame. Repairs restore the skin as health returns. Both layers share the same health pool. Detailed ship damage appears at close range with effects set to medium or high.

Open **Tab** and choose a tier. The bow points right. Left-click to place a part, right-click any occupied cell to remove the whole part. Press **R** over empty space to turn the brush or over a part to rotate it in place. A red outline means the position is unavailable.

**F** flips left to right and **V** flips top to bottom. Hover over a part and press the key to change it in place. Over an empty cell, the same keys change the brush. Hover over a part for 1.5 seconds to see its name, HP, mass and price.

**Symmetry** places and removes matching parts above and below the centerline. Parts on the centerline and the cockpit are placed once. Both halves must fit on the grid and within the cell limit.

| Tier | Cells | Alloy budget | Shields | New options |
| --- | ---: | ---: | ---: | --- |
| T1 | 14 | 580 | 0 | Hull, shaped armor, Gatling, blaster, laser, flak and missiles |
| T2 | 28 | 1,450 | 1 | 2×2 frame, carapace and twin blaster, plus the cannon, shield and point-defense laser |
| T3 | 56 | 3,200 | 2 | 2×2 artillery and 3×2 railgun |

A 2×2 part uses four cells and has one health bar. Mount weapons, the cockpit and fabricators along a hull or frame edge. Kinetic and missile weapons need ammo. Energy weapons and shields share battery charge. Blasters favor shields over armor. The cannon, artillery and railgun can damage up to two, four and six parts respectively, with less damage at each step. The laser and railgun fire in a forward arc relative to their placement.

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
