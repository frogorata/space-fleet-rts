namespace SpaceFleet;

public enum InstallationKind { Mine = 0, Defense = 1, Yard1 = 5, Station = 6, Interceptor = 7 }
public enum InstallationUpgrade
{
    None, MineArmor, MineOutput, Yard2, Yard3,
    Repair, Repair2, Shield, Shield2, Cannon, Cannon2, Missile, Missile2, Laser, Laser2, Artillery, Artillery2,
    MineOutput3, MineFortress
}

public static class InstallationUpgrades
{
    public sealed record Option(InstallationUpgrade Id,InstallationUpgrade Parent,string Name,int Cost,string Description)
    {
        public int Duration => (Cost + 69) / 70 + 2;
    }
    private static readonly Option[] Mine =
    {
        new(InstallationUpgrade.MineOutput,InstallationUpgrade.None,"Улучшенная шахта",320,"18 спл./с. При уничтожении взрывается через 5 секунд."),
        new(InstallationUpgrade.MineArmor,InstallationUpgrade.None,"Укреплённая шахта",240,"1100 HP · 10 спл./с."),
        new(InstallationUpgrade.MineOutput3,InstallationUpgrade.MineOutput,"Промышленная шахта T3",1200,"28 спл./с. При уничтожении взрывается через 5 секунд."),
        new(InstallationUpgrade.MineFortress,InstallationUpgrade.MineArmor,"Оборонная шахта T3",1050,"1800 HP · 13 спл./с. Мини-пушка · дальность 360, урон 12.")
    };
    private static readonly Option[] Yard =
    {
        new(InstallationUpgrade.Yard2,InstallationUpgrade.None,"Верфь T2",650,"Открывает производство кораблей T2."),
        new(InstallationUpgrade.Yard3,InstallationUpgrade.Yard2,"Верфь T3",1150,"Открывает производство кораблей T3.")
    };
    private static readonly Option[] Station =
    {
        new(InstallationUpgrade.Repair,InstallationUpgrade.None,"Ремонтная станция",330,"Ремонт за сплав до 80 HP/с. Боезапас +18/с бесплатно."),
        new(InstallationUpgrade.Repair2,InstallationUpgrade.Repair,"Ремонтная станция T2",480,"Ремонт за сплав до 150 HP/с. Боезапас +30/с бесплатно."),
        new(InstallationUpgrade.Shield,InstallationUpgrade.None,"Щитовое поле",450,"Только против энергии. Радиус 520 · 900 щита. До трёх союзных полей."),
        new(InstallationUpgrade.Shield2,InstallationUpgrade.Shield,"Щитовое поле T2",680,"Только против энергии. Радиус 720 · 1600 щита · ускоренная перезарядка.")
    };
    private static readonly Option[] Defense =
    {
        new(InstallationUpgrade.Artillery,InstallationUpgrade.None,"Артиллерийская турель",520,"Дальность 1300 · 105 урона каждые 4 с. Пробивает до четырёх блоков."),
        new(InstallationUpgrade.Artillery2,InstallationUpgrade.Artillery,"Артиллерийская турель T2",780,"Дальность 1550 · 145 урона каждые 3,6 с. Пробивает до четырёх блоков."),
        new(InstallationUpgrade.Missile,InstallationUpgrade.None,"Ракетная турель",275,"Дальнобойные ракеты, которые можно перехватить."),
        new(InstallationUpgrade.Missile2,InstallationUpgrade.Missile,"Ракетная турель T2",440,"Выше дальность, урон и скорострельность."),
        new(InstallationUpgrade.Cannon,InstallationUpgrade.None,"Пулемётная турель",220,"Быстрые очереди на ближней дистанции."),
        new(InstallationUpgrade.Cannon2,InstallationUpgrade.Cannon,"Пулемётная турель T2",380,"Выше дальность, урон и скорострельность."),
        new(InstallationUpgrade.Laser,InstallationUpgrade.None,"Лазерная турель",250,"Мощные мгновенные выстрелы на средней дистанции."),
        new(InstallationUpgrade.Laser2,InstallationUpgrade.Laser,"Лазерная турель T2",415,"Выше дальность, урон и скорострельность.")
    };

    public static Option[] For(InstallationKind kind) => kind switch
    {
        InstallationKind.Mine => Mine,
        InstallationKind.Yard1 => Yard,
        InstallationKind.Station => Station,
        InstallationKind.Defense => Defense,
        _ => System.Array.Empty<Option>()
    };
}
