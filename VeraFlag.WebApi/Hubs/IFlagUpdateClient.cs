namespace VeraFlag.WebApi.Hubs;

public interface IFlagUpdateClient
{
    Task OnFlagUpdated(Guid environmentId, string flagKey, bool isEnabled, string value);
    Task OnSecretUpdated(Guid environmentId, string secretKey, int version);
    Task OnEnvironmentRefreshed(Guid environmentId);
}
