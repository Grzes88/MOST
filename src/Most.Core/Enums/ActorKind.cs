namespace Most.Core.Enums;

public enum ActorKind
{
    User = 1,
    Operator = 2,
    System = 3,

    /// <summary>A reader of the public Delivery API: no user, no permissions, only the workspace from the address.</summary>
    Anonymous = 4
}
