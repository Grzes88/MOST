using Most.Core.Enums;

namespace Most.Application.Features.Identity.Account.Models;

public sealed record GrantedPermissionDto(Area Area, PermissionAction Action);
