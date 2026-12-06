using System.Text;

namespace Most.Core.Errors;

/// <summary>
/// Message codes for resource (entity) names, format <c>resource.&lt;entity_name&gt;</c>.
/// Add a constant here, with translations, for every entity used with <c>NotFoundException&lt;T&gt;</c>.
/// </summary>
public static class ResourceNames
{
    private const string Prefix = "resource.";

    public const string User = Prefix + "user";
    public const string Workspace = Prefix + "workspace";
    public const string WorkspaceMembership = Prefix + "workspace_membership";
    public const string ContentItem = Prefix + "content_item";
    public const string ContentCategory = Prefix + "content_category";
    public const string MediaAsset = Prefix + "media_asset";

    /// <summary>Returns the resource code for an entity type, e.g. <c>RecipeIngredient</c> → <c>resource.recipe_ingredient</c>.</summary>
    public static string For(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);

        var name = type.Name;
        var builder = new StringBuilder(Prefix, Prefix.Length + name.Length + 4);

        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }
}
