namespace AttendanceIsland;

/// <summary>Which weapons the animals use.</summary>
public enum Arsenal { Both, Own, Modern }

/// <summary>How the weapons look: bright toys, or black and olive.</summary>
public enum Finish { Toy, Army }

/// <summary>What a soldier fights with. Own: that of its kind.</summary>
public enum Weapon { Own, Pistol, Sniper, Gun, Bazooka, Grenade }

/// <summary>What may happen between the acts of a massive war.</summary>
public enum Surprise { Airdrop, Saucer }

/// <summary>How a spy gets to the enemy.</summary>
public enum Ruse { Disguise, Box, Drone }

/// <summary>What the user chose about the weapons. A war keeps the kit it began with.</summary>
public readonly record struct Kit(Arsenal Arsenal, Finish Finish)
{
    /// <summary>Some of the weapons may be modern.</summary>
    public bool Modern => Arsenal != Arsenal.Own;

    /// <summary>The weapons of an army, the general first.</summary>
    /// <param name="sniper">It has one for certain, unless all weapons are their own: it won the training.</param>
    public Weapon[] Deal(int soldiers, bool sniper, Random dice)
    {
        var dealt = new Weapon[soldiers];
        // With both kinds the general keeps its own, and half of the army gets a modern one. A lone soldier gets either.
        int[] who = [.. Enumerable.Range(0, soldiers)];
        dice.Shuffle(who);
        who = Arsenal switch
        {
            Arsenal.Own => [],
            Arsenal.Modern => who,
            _ when soldiers == 1 => sniper || dice.Next(2) == 0 ? who : [],
            _ => [.. who.Where(i => i > 0).Take(soldiers / 2)],
        };
        // One of each before any comes twice, so two soldiers never have only grenades. There is no second sniper or bazooka.
        Weapon[] rack = [Weapon.Pistol, Weapon.Sniper, Weapon.Gun, Weapon.Bazooka, Weapon.Grenade], more = [Weapon.Pistol, Weapon.Gun, Weapon.Grenade];
        dice.Shuffle(rack);
        if (sniper) rack = [Weapon.Sniper, .. rack.Where(w => w != Weapon.Sniper)];
        if (soldiers == 1) rack = [.. rack.Where(w => w != Weapon.Grenade)];
        for (int i = 0; i < who.Length; i++) dealt[who[i]] = i < rack.Length ? rack[i] : more[dice.Next(more.Length)];
        return dealt;
    }

    /// <summary>The surprise of a massive war: an airdrop in one of three, a saucer in one of eight. Never with funny weapons only.</summary>
    public static Surprise? Between(Kit kit, Random dice) => !kit.Modern ? null : dice.Next(24) switch
    {
        < 8 => Surprise.Airdrop,
        < 11 => Surprise.Saucer,
        _ => null,
    };

    /// <summary>The three ways to spy are as likely. With funny weapons only it is always the disguise.</summary>
    public Ruse Spy(Random dice) => Modern ? (Ruse)dice.Next(3) : Ruse.Disguise;

    /// <summary>The army that gets the helicopter in a massive war: the one that won the supplies, or either. A lone animal always flies. The other army gets the tank.</summary>
    public static Side? Flyer(Edge edge, bool lone, Random dice) => lone ? Side.Left : edge.Stock ?? (Side)dice.Next(2);
}
