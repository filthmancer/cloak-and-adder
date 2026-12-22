namespace CloakAndAdder.Core;

/// <summary>
/// A powerup bought in the shop between levels. Each one sits on a tail segment of its own (never the
/// head) and is lost with that segment. Copies stack: see each kind's notes in <see cref="Powerups.All"/>.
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
}

/// <summary>One powerup in the shop: what it is called, what it does, what it costs and whether it is used by hand.</summary>
public sealed record PowerupDef(PowerupKind Kind, string Name, string Effect, int Cost, bool IsActive)
{
    /// <summary>What the shop pays back for one: half its cost, rounded down.</summary>
    public int SellPrice => Cost / 2;
}

public static class Powerups
{
    /// <summary>Every powerup the shop sells, in shop order. Costs are in points.</summary>
    public static readonly IReadOnlyList<PowerupDef> All = new PowerupDef[]
    {
        new(PowerupKind.ScreeningScales, "Screening Scales", "Your tail blocks guards' line of sight, like a wall.", 150, false),
        new(PowerupKind.LowProfile, "Low Profile", "Guards see one cell less. Copies stack, down to one cell.", 120, false),
        new(PowerupKind.HeatProofScales, "Heat-Proof Scales", "The first fire grate burn in each room does no harm. Each copy shields one more burn.", 80, false),
        new(PowerupKind.VenomScales, "Venom Scales", "A guard that walks onto your tail is stunned for 5 steps: it neither moves nor sees.", 80, false),
        new(PowerupKind.BodyArmour, "Body Armour", "Takes one hit from a guard in place of a tail segment, then breaks.", 60, false),
        new(PowerupKind.Sledgehammer, "Sledgehammer", "Move into a cracked wall to smash through it.", 100, false),
        new(PowerupKind.TrajectoryAnalysis, "Trajectory Analysis", "Marks where each guard will be after your next move.", 80, false),
        new(PowerupKind.AutoSentry, "Auto Sentry", "Shoots the first guard that starts chasing you. Tanks are immune. Once per level per copy.", 140, false),
        new(PowerupKind.Ouroboros, "Ouroboros", "Swap ends: the tip of your tail becomes your head. Once per level per copy.", 150, true),
        new(PowerupKind.Rattle, "Rattle", "Awake guards that have not spotted you stop and look at the cell this segment is on for 3 turns. Once per room per copy.", 120, true),
    };

    public static PowerupDef Get(PowerupKind kind) => All.First(p => p.Kind == kind);
}
