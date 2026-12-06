using Microsoft.EntityFrameworkCore;
using Most.Application.Abstractions;
using Most.Core.Errors;
using Most.Core.Exceptions;

namespace Most.Application.Features.Content;

internal static class ContentPersistence
{
    /// <summary>
    /// Saves changes; a row changed by someone else since it was read (its <c>xmin</c> moved on) is a
    /// 409 <c>content.concurrency_conflict</c>, so the panel can offer to reload.
    /// </summary>
    public static async Task SaveContentChangesAsync(this IAppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(ContentErrors.ConcurrencyConflict);
        }
    }
}
