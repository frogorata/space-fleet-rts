using System;
using System.Linq;

namespace SpaceFleet;

public static class FleetCatalogue
{
    public static Blueprint Builder() => Design("Сборщик",1," B ","EHC"," F ");

    public static Blueprint[] Defaults() => new[]
    {
        Builder(), Design("Перехватчик",1," BA","EHT/","CHT\\"," E "),
        Design("Дозорный",1," B/","EHL","CHL"," E\\"),
        Design("Ракетный катер",1," BA","EHM)","CHW("," E "),
        Design("Корсар",2,"  BB/"," EEHM)"," SCHM>","  HHA(","  TW\\"),
        Design("Призма",2,"  BB)"," ECHL/","EEHHL\\","  SB("),
        Design("Эгида",2,"  BAA"," EEHT"," SCHT","  HHM","  W  "),
        Design("Инженерный транспорт",2,"  BB "," EEHF"," SCHT","  HHA","  WE "),
        Design("Крепость",3,"  BHM)"," EBHHT/","EECHHA>","  SHHM(","  SBHW","     A"),
        Design("Горизонт",3,"  BHL/","EECHHL)","EEBHHL>","  SHHA(","  SBA\\")
    };

    private static Blueprint Design(string name, int tier, params string[] rows)
    {
        var result = new Blueprint { Id = $"stock-t{tier}-{name}", Name = name, Tier = tier };
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
        {
            ModuleKind? part = rows[y][x] switch
            {
                'H' => ModuleKind.Hull, 'A' => ModuleKind.Ammo, 'E' => ModuleKind.Engine,
                'T' => ModuleKind.Turret, 'L' => ModuleKind.Laser, 'B' => ModuleKind.Battery,
                'M' => ModuleKind.Missile, 'F' => ModuleKind.Fabricator, 'W' => ModuleKind.Flak,
                '/' or '\\' => ModuleKind.ArmorCorner, ')' or '(' => ModuleKind.ArmorSlope, '>' => ModuleKind.ArmorWedge,
                'S' => ModuleKind.Shield, 'C' => ModuleKind.Cockpit, _ => null
            };
            if (part != null) result.Modules.Add(new ModulePlacement { Kind = part.Value, X = x - 2, Y = y - rows.Length / 2,
                Rotation = rows[y][x] is '\\' or '(' ? 1 : 0 });
        }
        return result;
    }

    public static Blueprint[] ForTier(BlueprintLibrary library,int tier)
    {
        var defaults = Defaults().Where(b => b.Tier == tier).ToArray();
        return defaults.Select((b,i) => library.ActiveDesign(tier,i) ?? b).ToArray();
    }
}
