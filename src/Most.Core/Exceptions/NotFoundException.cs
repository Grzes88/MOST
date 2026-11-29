namespace Most.Core.Exceptions;

public class NotFoundException : CustomException
{
    public NotFoundException(string resource, object id)
        : base("not_found", $"Nie znaleziono obiektu „{resource}” o identyfikatorze {id}.")
    {
        Resource = resource;
        ResourceId = id;
    }

    public string Resource { get; }

    public object ResourceId { get; }
}
