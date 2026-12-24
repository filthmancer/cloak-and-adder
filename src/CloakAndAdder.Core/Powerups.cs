namespace CloakAndAdder.Core;

/// <summary>
/// A powerup bought in the shop between levels. Each one sits on a tail segment of its own (never the
/// head) and is lost, upgrades and all, with that segment. Only Body Armour can be carried more than once.
/// </summary>
public enum PowerupKind
{
    ScreeningScales,
    Ouroboros,
    HeatProofScales,
    LowProfile,
    Rattle,
    VenomScales,
    BodyArmour,
    Sledgehammer,
    TrajectoryAnalysis,
    AutoSentry,
    Gorge,
    ColdBlood,
    Pickpocket,
}

/// <summary>One upgrade of a powerup: what it adds and what it costs.</summary>
public sealed record Upgrade(string Effect, int Cost);

/// <summary>One powerup in the shop: what it is called, what it does, what it costs and whether it is used by hand.</summary>
public sealed record PowerupDef(PowerupKind Kind, string Name, string Effect, int Cost, bool IsActive, params Upgrade[] Upgrades)
{
    /// <summary>Whether the tail can carry more than one.</summary>
    public bool Stacks => Kind == PowerupKind.BodyArmour;

    /// <summary>What the shop pays back for one upgraded <paramref name="level"/> times: half of all that was paid for it, rounded down.</summary>
    public int SellPrice(int level = 0) => (Cost + Upgrades.Take(level).Sum(u => u.Cost)) / 2;
}

public static class Powerups
{
    /// <summary>Every powerup the shop sells, in shop order. Costs are in points; upgrades are bought in order.</summary>
    public static readonly IReadOnlyList<PowerupDef> All = new PowerupDef[]
    {
        new(PowerupKind.ScreeningScales, "Screening Scales", "Your tail blocks guards' distant sight.", 225, false,
            new Upgrade("Your tail blocks their close sight too.", 225)),
        new(PowerupKind.LowProfile, "Low Profile", "Guards see one cell less.", 450, false,
            new Upgrade("Guards see one more cell less.", 450)),
        new(PowerupKind.HeatProofScales, "Heat-Proof Scales", "The first fire grate burn in each room does no harm.", 125, false,
            new Upgrade("Shields two burns in each room.", 125),
            new Upgrade("A grate that burns the shield goes out for good.", 125),
            new Upgrade("Shields three burns in each room.", 125)),
        new(PowerupKind.VenomScales, "Venom Scales", "A guard that walks onto your tail is stunned for 3 steps: it neither moves nor sees.", 150, false,
            new Upgrade("The stun lasts 2 steps longer.", 150),
            new Upgrade("Tanks are stunned as well.", 150)),
        new(PowerupKind.BodyArmour, "Body Armour", "Takes one hit from a guard in place of a tail segment, then breaks. You can carry several.", 150, false),
        new(PowerupKind.Sledgehammer, "Sledgehammer", "Move into a cracked wall to smash through it.", 150, false,
            new Upgrade("Also smashes one plain wall inside a room, once per level.", 250),
            new Upgrade("Smashes a second plain wall each level.", 250)),
        new(PowerupKind.TrajectoryAnalysis, "Trajectory Analysis", "Marks where each guard will be after your next move.", 250, false,
            new Upgrade("Looks one move further ahead.", 250),
            new Upgrade("Also shows what guards will see after your next move.", 250)),
        new(PowerupKind.AutoSentry, "Auto Sentry", "Shoots the first guard that starts chasing you, once per level. Tanks are immune.", 250, false,
            new Upgrade("A second shot each level.", 250),
            new Upgrade("A guard it shoots does not count as an alert.", 250),
            new Upgrade("A third shot each level.", 250)),
        new(PowerupKind.Gorge, "Gorge", "Eat one guard in each room: from its side or back, or any side while it susses. Not while it chases.", 300, false,
            new Upgrade("Guards that see you eat one are stunned for 3 steps.", 300)),
        new(PowerupKind.ColdBlood, "Cold Blood", "After you coil, guards cannot see you while this segment is still out.", 200, false,
            new Upgrade("You stay unseen for 1 move after coiling.", 200)),
        new(PowerupKind.Ouroboros, "Ouroboros", "Swap ends: the tip of your tail becomes your head. Once per level.", 200, true,
            new Upgrade("A second use each level.", 200),
            new Upgrade("A third use each level.", 200)),
        new(PowerupKind.Rattle, "Rattle", "Awake guards that have not spotted you stop and look at the cell this segment is on for 3 turns. Once per room.", 150, true,
            new Upgrade("A second use in each room.", 150),
            new Upgrade("The same cell rattles again 5 turns after it wears off.", 150)),
        new(PowerupKind.Pickpocket, "Pickpocket", "When this segment passes beside a guard that is not chasing you, it lifts their ration: a meal. Once per guard.", 300, false,
            new Upgrade("The guard is stunned for 3 steps too.", 300)),
    };

    public static PowerupDef Get(PowerupKind kind) => All.First(p => p.Kind == kind);
}
