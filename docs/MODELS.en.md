# Space Fleet RTS models · Format 1

[Русский](MODELS.ru.md) · [Running the test branch](../CONTRIBUTING.md)

Starting with 0.9.16, local packs replace artwork for existing modules and structures. Only players who install the pack see it. Footprints, hit detection, weapon stats, names and blueprints stay the same. Format 1 does not load new module types or executable scripts.

## Your first module

1. From the main menu, choose **Settings → Models → Create pack**. Each new folder (`Studio`, `Studio-2` and so on) contains 69 PNG templates.
2. Select **Mods folder**. Open `Studio/ships/Cockpit.png` in a pixel editor. Zoom in while keeping the image at 16×16. The bow points right.
3. Change the canopy. Save a transparent PNG without smoothing. Click **Refresh**, choose **Ship modules → Cockpit.png** and compare both team colors with the original.
4. Choose **Save and back**. Place the cockpit in the designer, rotate it, test the ship and zoom out. Refresh and reapply after further edits.
5. To revert, select **Built-in models → Save and back**. Your files stay on disk.

## Share a pack

Create a folder such as `MyFleet`. Include `pack.json` and only the changed images in their respective subfolders. The recipient extracts it into **Mods folder**, presses **Refresh**, selects `MyFleet` and applies it. One pack can be active at a time.

```text
mods/
  MyFleet/
    pack.json
    ships/Cockpit.png
    heads/Turret.png
    stations/Mine.png
```

Use `{"format":1}` for `pack.json`. The folder name is the pack name. Keep each PNG at or below 512 KB. Use RGBA8 and preferably fully opaque or fully transparent pixels. Match the filename case and canvas size of the templates. A recognized file with incorrect dimensions blocks the entire candidate. If the selected pack fails at startup, the game uses the original artwork.

## Layers and sizes

| File | Drawing rules |
| --- | --- |
| `ships/*.png` | Fixed module body. Each cell is 16×16. A 2×2 module is 32×32. The railgun is 48×32. |
| `heads/*.png` | Rotating ship weapons. The canvas is 24×24 or 48×48. Center the pivot and point the barrel right. For a turret, edit its mount in `ships/Turret.png` and its barrel in `heads/Turret.png`. |
| `far/*.png` | Optional simplified version matching the corresponding ship module dimensions. If absent, the game uses your regular module, then the built-in artwork. |
| `stations/*.png` | A structure layer, usually 112×112. Check `catalog.json` for exceptions. Preserve padding around the center pivot. |

The generated `catalog.json` lists individual tile dimensions and the number of columns (`grid`). It is a reference file only. Import `team.gpl` or click a pink swatch to copy its exact code. Use `#FF1CFF` for the main team paint, `#FF87FF` for highlights and `#8C008C` for shade. Other colors outside this palette remain fixed.

### Hull and armor connections

Use one tile everywhere or a gapless 4×4 sheet. Number tiles 0–15 from left to right, then top to bottom. Add 1 for a matching neighbor above, 2 on the right, 4 below and 8 on the left. The middle of a horizontal strip needs tile 10 (2 + 8), third column of the third row. Remove its left and right outer edges. Use **Join** to inspect variants. Large blocks combine corners from the same variants.

### Structure layers

- Headquarters use `Command` and `CommandGun` at T1, `Command2` and `CommandGun2` at T2. Auxiliary T2 turrets use `heads/Turret.png`.
- `Mount` and `HeavyMount` support rotating `Gun`, `Cannon`, `Missile`, `Laser` and `Artillery` layers. Upgraded heads use a `2` suffix. The interceptor uses `Interceptor` and `Emitter`.
- Mines use `Mine`, `Refinery`, `IndustrialMine`, `Bunker` and `FortressMine`. The three `Drill0–2` animation frames overlay working mines. T3 defense mines also use `LightGun`.
- Shipyards use `Yard1–3`. Stations use `Station`, `Repair`, `Hospital`, `Shield` and `ShieldArray`. The game applies damage effects. Test both a live structure and its wreck.

## Finding your way around the code

Start with `Scripts/Visuals/SpriteCatalog.cs` for paths, sizes and drawing functions. `ModelPack.cs` reads PNGs and resolves team colors. `Scripts/Ships/ModulePainter.cs` calculates connections and paints original modules. `Scripts/Visuals/StationPainter.cs` assembles structures. `ModuleAtlas.cs` packs ship sprites into one texture per team. `ShipVisual.cs` rotates weapons and `Plating.gdshader` adds damage. The preview UI lives in `Scripts/UI/ModelWorkshop.cs`.

After `dotnet build`, run Godot .NET with `--headless --audio-driver Dummy --path . -- --systems-test --model-test`. The checks compare templates against the originals and test invalid packs in a separate directory.
