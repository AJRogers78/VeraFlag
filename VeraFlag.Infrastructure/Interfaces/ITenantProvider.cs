namespace VeraFlag.Infrastructure.Interfaces
{
    public interface ITenantProvider
    {
        Guid? GetTenantId();
    }
}
