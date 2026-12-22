using System;
using System.Linq;

namespace SpaceFleet;

public static class FleetCatalogue
{
    public static Blueprint Builder() => Design("Сборщик",1," B ","EHC"," F ");

    public static Blueprint[] Defaults() => new[]
    {
        Builder(), Design("Перехватчик",1," EHT/","BAHC>"," EHT\\"),
        Design("Дозорный",1," EHL^"," BCHH>"," EHLf"),
        Design("Ракетный катер",1," EHM/","BAHCH>"," EHW\\"),
        Design("Корсар",2,"  Srt"," EHHGrt","EBCHHTH>"," EHHWvu","  AMvu"),
        Design("Призма",2,"  ^"," EHDHrt","EBCK.H)"," SH..H("," EHDHvu","  f"),
        Design("Эгида",2,"   rt"," EBQ.Trt","ECH..MH>"," ESHAHvu","  HWvu"),
        Design("Инженерный транспорт",2,"  BF/"," EHHHrt","ECHSHTA~"," EHHHvu","  BF\\"),
        Design("Крепость",3,"   Srt","  EHHMrt"," EBQ.GHHrt","ECH..J.P.>","ESHQ.....>"," EB..HGAvu","  EHHWvu","   Avu"),
        Design("Горизонт",3,"  EBHDrt"," EBQ.K.Hrt","ECH....R..>","ESHQ.SH...>"," EB..HLHvu","  EBHDvu")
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
                'G' => ModuleKind.Cannon, 'J' => ModuleKind.Artillery, '^' or 'f' => ModuleKind.ArmorFin,
                'r' or 'v' => ModuleKind.ArmorRampBase, 't' or 'u' => ModuleKind.ArmorRampTip,
                'S' => ModuleKind.Shield, 'C' => ModuleKind.Cockpit, _ => null
            };
            if (part != null) result.Modules.Add(new ModulePlacement { Kind = part.Value, X = x - centerX, Y = y - rows.Length / 2,
                Mirrored = rows[y][x] is 'v' or 'u' or 'f',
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
