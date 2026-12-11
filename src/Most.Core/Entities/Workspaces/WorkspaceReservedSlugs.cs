using System.Collections.Frozen;

namespace Most.Core.Entities.Workspaces;

/// <summary>
/// Slugs no workspace may take: the panel serves a workspace at <c>/{slug}</c>, next to its own pages and the old
/// addresses it redirects (docs/frontend.md, "Strony i routing"). Every new page in the root of the panel adds its
/// first path segment here; web/admin/test/unit/routes.test.ts checks the panel's route map against this list.
/// </summary>
public static class WorkspaceReservedSlugs
{
    public static readonly FrozenSet<string> All = FrozenSet.ToFrozenSet(
    [
        // Panel pages and paths of the hosting.
        "operator", "konto", "logowanie", "wyloguj", "brak-dostepu", "api", "admin", "panel", "w", "assets", "static",
        // Likely future pages in the root of the panel.
        "ustawienia", "pomoc", "powiadomienia", "szukaj", "rejestracja", "reset-hasla", "en",
        // Old addresses (before 006a), redirected to the new ones.
        "sign-in", "forbidden", "account"
    ]);

    public static bool Contains(string slug) => All.Contains(slug);
}
