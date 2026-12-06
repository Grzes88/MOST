namespace Most.Core.Enums;

/// <summary>
/// The stored status. "Scheduled" is not a status of its own: it is <see cref="Published"/> with the publication
/// time in the future (see <see cref="ContentPublicationState"/>).
/// </summary>
public enum ContentStatus
{
    Draft = 1,
    Published = 2
}
