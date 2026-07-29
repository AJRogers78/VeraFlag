using System;
using System.Collections.Generic;
using System.Text;

namespace ToggleVault.Infrastructure.Interfaces
{
    public interface ITenantProvider
    {
        Guid? GetTenantId();
    }
}
