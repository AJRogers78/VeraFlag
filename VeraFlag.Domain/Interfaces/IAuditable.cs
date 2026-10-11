namespace VeraFlag.Domain.Interfaces;

public interface IAuditable
{
    //friendly resource identifier for logging
    //e.g. "Project: my-app", "Flag: use-v2"
    string AuditIdentifier { get; }
}
