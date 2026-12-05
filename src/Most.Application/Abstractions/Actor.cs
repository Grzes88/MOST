using Most.Core.Enums;

namespace Most.Application.Abstractions;

public sealed record Actor(Guid Id, ActorKind Kind, string DisplayName);
