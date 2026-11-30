namespace Most.Application.Abstractions;

/// <summary>
/// The execution context caches user data (operator flag, language) for a few minutes.
/// Handlers that change that data call <see cref="Invalidate"/> after saving.
/// </summary>
public interface IUserContextCache
{
    void Invalidate(Guid userId);
}
