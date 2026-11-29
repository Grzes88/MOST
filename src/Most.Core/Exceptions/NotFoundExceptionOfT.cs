namespace Most.Core.Exceptions;

public sealed class NotFoundException<T> : NotFoundException
{
    public NotFoundException(object id)
        : base(typeof(T).Name, id)
    {
    }
}
