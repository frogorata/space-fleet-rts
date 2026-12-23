# Space Fleet RTS

**English** · [Русский](README.ru.md)

[Community License 1.0](LICENSE.md) · [Лицензия на русском](LICENSE.ru.md)

Free noncommercial mods and credited unofficial versions are welcome. Gameplay videos and streams may be monetized. Selling the game or listing builds in stores requires written permission. See section 6 before contributing.

**Experimental source · [test](https://github.com/frogorata/space-fleet-rts/tree/test) · 0.9.16**

The Windows download below is the stable release. To try the latest code, see [Build and contribute](CONTRIBUTING.md). Artists can start with the [PNG model guide](docs/MODELS.en.md).

Design ships one block at a time, build an economy around asteroid fields, and command your fleet in real time. Face the AI, challenge friends or team up against bots in matches with up to 10 players.

**[Download for Windows x64](https://github.com/frogorata/space-fleet-rts/releases/latest/download/SpaceFleetRTS-Windows-x64.zip)** · [All releases](https://github.com/frogorata/space-fleet-rts/releases) · [Multiplayer guide](docs/MULTIPLAYER.en.md)

![Space Fleet RTS — blue and red fleets exchanging fire above Saturn’s rings](docs/images/space-fleet-rts.png)

## First launch

1. Download **SpaceFleetRTS-Windows-x64.zip** above. GitHub’s **Code → Download ZIP** contains the source project.
2. Extract the entire archive into a new folder. Keep `data_SpaceFleetRTS_windows_x86_64` next to **SpaceFleetRTS.exe**.
3. Run **SpaceFleetRTS.exe**. Press **F1** during a match for help. No separate engine or SDK is needed.

New installations start in English. Older profiles keep Russian. To switch, go to **Settings → Language / Язык** in the main menu and choose **Save and back**. If your menu is in Russian, select **Настройки → Language / Язык → English → Сохранить и назад**.

## Your first match

Use **Play → Skirmish** to choose a map, teams and AI difficulty. To play together, open **Play → Multiplayer** and put allies on the same team in the lobby. **New game** is reserved for the upcoming campaign. Match history and settings open on the right. Esc returns to the previous screen.

Burnt struts mark where a module was lost and show the direction of impact. The module stops working until repaired.

Try **Play → Skirmish → First Contact**. In **Attrition**, select your builder, place a mine on an ore deposit and build a shipyard. Destroy the opposing bases to win. In **Control**, hold capture points to reach 500 points first. Use **Sandbox** to try new designs without opponents.

### Sandbox

Open **Play → Sandbox**. Press **F2** or click the button below the resource bar. The panel works while paused. The whole map is visible and losing an HQ does not end the session.

- Before starting, use **+ Add AI** to add up to seven bots and choose each difficulty, or start on your own.
- In the panel, choose a team from A1 to H1, a ship design, a quantity and **Place fleet**. Hold the left mouse button at the spawn point, drag in the desired direction and release to set the whole fleet’s facing. For structures, choose the type and tier, then left-click to place. Hold Shift to repeat or right-click to cancel. Place mines on ore.
- To create an opponent, pick a difficulty, click **Create AI** and place its HQ. A builder appears if the team has none. For an existing HQ, click **Enable AI**.
- Click another team's ship or select a team and press **Take control**. The AI keeps playing alongside you. Press **Disable AI** for full manual control.
- Each team starts with 640 alloy. An HQ generates 5 alloy per second and mines increase income. Ordinary orders and construction cost alloy. Panel placement is free. **+1 000** grants alloy to the selected team.
- **Statistics** shows charts for all eight teams in the current match.
- **Weapon test** places one indestructible target. Click an open spot, select a ship or turret and right-click the target. All teams can fire at it. To compare ships, test them one at a time away from other weapons.
- The target shows total damage, hits and DPS. DPS is damage in the last 5 game seconds divided by 5. Allow 5 seconds of fire for a full window. Pausing freezes the timer. **Reset DPS** clears all readings, **Move** starts a fresh test elsewhere and **Remove** ends the test.
- **Eraser** removes one object without leaving debris. **Destroy all → Confirm** destroys all ships, structures and HQs, preserving existing ruins and leaving new wrecks. **Clear map → Confirm** also removes all plans and wrecks, disables AI and resets resources. Asteroids and ore deposits remain.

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

Version 0.9.16 uses a single dark theme. In the ship designer, use **All**, **Hull**, **Systems** and **Weapons** to filter parts. Check cell and budget usage on the right.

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
- **− / +** step through ×0.25, ×0.5, ×1, ×2, ×4, ×8 and ×16. Disable the ×8 and ×16 warning in **Settings → Audio & display**. The number pad and the buttons beside the clock work too. While paused, choose the speed for resuming. Change the shortcuts in **Settings → Controls**.
- **Esc** cancels the active order mode or opens the match menu. The **Menu** button is in the upper left. Closing the menu preserves tactical pause.
- Online, the menu is local. Pausing, resuming and changing speed require all connected players to agree within 20 seconds.

## Orders and match history

- Select builders, press **Assist** and left-click another builder to join all remaining construction sites in its plan. Hold Shift to append the plan after current work. Each structure is paid for once.
- Right-click a wreck, then Shift + right-click more wrecks and a destination. Numbered rings show the queue. Builders fly to the destination after salvaging. Destroyed buildings yield 25% of their cost including upgrades. HQs yield 340 alloy and guards yield 110.
- Select ships and press **P** or **Patrol**. Left-click the first and last points on the map or minimap. Shift-click between them to add waypoints (up to 16 points total). Ships repeat the loop. Right-click or Esc cancels placement. Stop ends the patrol.
- Salvage a destroyed mine before rebuilding on its deposit. T1 costs 180 and yields 8 alloy per second. The production branch yields 18 at T2 (380 to upgrade) and 28 at T3 (1,450 to upgrade) and explodes five seconds after destruction. The defense branch yields 10 at T2 and 13 at T3 (1,050 to upgrade). The T3 defense mine has 1,800 HP and a small gun with 360 range.
- Double-click to select matching buildings on screen. Shift + left-click adds or removes a building. Mixed shipyard groups show separate upgrade buttons for each tier. Prices include only eligible yards. Upgrade buttons turn gray when alloy is short. The cyan bar shows weapon reload progress.
- Turrets track targets while reloading. Flak needs two hits to destroy a full-health missile and reloads in 0.42 seconds. Missile hits scorch adjacent blocks without reducing their HP.
- Select an HQ or turrets to see their range. Right-click a visible enemy in range to focus fire. Shift + right-click adds targets in order, up to 16. Right-click empty space to resume automatic fire.
- When an HQ falls, its owner's remaining structures stop working. A builder can salvage them for alloy. Clear abandoned mines before building on the same deposit.
- Each fabricator builds at 15 alloy per second. Multiple fabricators and builders combine their power. A standard builder adds 25% production speed while assisting a shipyard, up to 3× total speed. Builders can follow damaged ships and repair them for alloy after four seconds without damage. Repair a damaged yard first, then right-click again to assist production.
- Select your HQ to upgrade it to T2 for 10,000 alloy. After 18 seconds it gains 50% more maximum HP and two guns. Downgrades take half the upgrade time rounded up and refund half the cost on completion. Canceling a downgrade keeps the upgrade.
- **Match history** in the main menu stores the last 20 completed matches locally. Select one to reopen its five charts.

## Playing against bots

In **Attrition**, bots build a mine before a shipyard if a deposit is available. They expand to more deposits, upgrade mines and replace destroyed turrets near their HQ and mines. In **Control**, bots start with a shipyard and send ships to capture points.

## Ship design

Place Ramp · Root on the left and Ramp · Tip on the right to form a continuous 2×1 slope. Enable symmetry first to mirror the opposite wing. Each half takes one cell and can be damaged independently.

Drag with LMB to paint or RMB to erase. **Shift+LMB** replaces a part of the same size. **MMB** samples a part with its rotation and reflection. **Ctrl+Z / Ctrl+Y** undo and redo a whole stroke. Arrow keys move the ship as a unit. The wheel zooms around the cursor.

Use the menu above the grid to see module HP, firing arcs, hull connections or a grid-free preview. Red outlines flag attachment or tier errors. A circle indicates full turret rotation. Arc sizes are illustrative.

**Test ship** opens a separate sandbox window with a target. You can try any valid draft before saving. **Back to designer** closes the test and leaves your original design, edit history and library intact. Online matches continue during a test.

Shipyards show one, two or three lights per side for their tier. Repair docks use a green cross, shield stations a cyan crystal and mines an amber core.

Zoom in on a working yard to see two lasers assemble your design. The faint outline shows the remaining modules. If a finished ship stays in the dock with a full progress bar, clear space around the yard for launch.

Zoom in during battle to see which side took fire. Heavy hits tear off plating and break exposed ribs. The edges cool over four seconds of game time. Breaches remain until repaired. Both layers share the same health pool. Detailed ship damage appears at close range with effects set to medium or high.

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
