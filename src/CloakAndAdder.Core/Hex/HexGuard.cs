namespace CloakAndAdder.Core.Hex;

/// <summary>The hex grid's <see cref="Guard"/>: where it is, the way it faces and what it is doing.</summary>
public sealed class HexGuard
{
    public HexCell Position { get; internal set; }
    public HexDir Facing { get; internal set; }
    public GuardMode Mode { get; internal set; } = GuardMode.Patrol;
    /// <summary>Where it last saw the head, and so where it is going.</summary>
    public HexCell LastSeen { get; internal set; }
    public bool IsAlerted => Mode is GuardMode.Suss or GuardMode.Chase or GuardMode.Search;

    internal int PatrolIndex;
    internal int Clock;
    internal bool SawHead;

    internal HexGuard(HexCell at) => Position = at;
}
