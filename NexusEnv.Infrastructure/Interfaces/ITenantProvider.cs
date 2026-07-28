using System;
using System.Collections.Generic;
using System.Text;

namespace NexusEnv.Infrastructure.Interfaces
{
    public interface ITenantProvider
    {
        Guid? GetTenantId();
    }
}
