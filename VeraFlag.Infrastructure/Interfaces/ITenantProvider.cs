using System;
using System.Collections.Generic;
using System.Text;

namespace VeraFlag.Infrastructure.Interfaces
{
    public interface ITenantProvider
    {
        Guid? GetTenantId();
    }
}
