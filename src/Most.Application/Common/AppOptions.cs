using System.ComponentModel.DataAnnotations;

namespace Most.Application.Common;

public sealed class AppOptions
{
    public const string SectionName = "App";

    [Required(AllowEmptyStrings = false)]
    public string Name { get; init; } = string.Empty;
}
