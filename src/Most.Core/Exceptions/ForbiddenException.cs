namespace Most.Core.Exceptions;

public sealed class ForbiddenException : CustomException
{
    public ForbiddenException()
        : this("Brak uprawnień do wykonania tej operacji.")
    {
    }

    public ForbiddenException(string message)
        : base("forbidden", message)
    {
    }
}
