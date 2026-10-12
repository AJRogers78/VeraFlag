namespace VeraFlag.Domain.Exceptions;

public class TenantContextMissingException : Exception
{
    public TenantContextMissingException()
        : base("CRITICAL: A database operation was attempted without a valid tenant ID context."){}
}
