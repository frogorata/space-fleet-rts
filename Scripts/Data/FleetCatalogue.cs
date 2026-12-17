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
        Design("Корсар",2,"  BAM/"," EHHHG)","ECHHHT>"," EHSHA(","  BHW\\"),
        Design("Призма",2,"  BBHD/"," EHK.H/","ECH..H>"," EHSHD\\","  BHE"),
        Design("Эгида",2,"  AHW/"," EHQ.T)","ECH..M>"," EHSHA(","  BHE^"),
        Design("Инженерный транспорт",2,"  BHF/"," EHHH~","ECHHHT>"," EHSHA(","  BHF\\"),
        Design("Крепость",3,"   AHM/","  EHHHG~"," EBQ.J./","ECH....P.>"," ESQ.HH..>"," EB..HGA(","  EHHHW\\","   SAH"),
        Design("Горизонт",3,"   BBH/","  EHHHD~"," EBQ.K./","ECH....R..>"," ESQ.HH...>"," EB..HL(","  EHHHD\\","   SBH")
    };

    internal static Blueprint Design(string name, int tier, params string[] rows)
    {
        // A dot reserves the continuation of one multi-cell part.
        int centerX = tier == 1 ? 2 : rows.Max(r=>r.Length)/2;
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
                'Q' => ModuleKind.HeavyHull, 'P' => ModuleKind.HeavyArmor, '~' => ModuleKind.ArmorBevel,
                'D' => ModuleKind.Blaster, 'K' => ModuleKind.TwinBlaster, 'R' => ModuleKind.Railgun,
                'G' => ModuleKind.Cannon, 'J' => ModuleKind.Artillery, '^' => ModuleKind.ArmorFin,
                'S' => ModuleKind.Shield, 'C' => ModuleKind.Cockpit, _ => null
            };
            if (part != null) result.Modules.Add(new ModulePlacement { Kind = part.Value, X = x - centerX, Y = y - rows.Length / 2,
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
