namespace Most.Core.Enums;

/// <summary>The status as readers see it at a given moment, computed from the status and the publication time.</summary>
public enum ContentPublicationState
{
    Draft = 1,
    Scheduled = 2,
    Published = 3
}
