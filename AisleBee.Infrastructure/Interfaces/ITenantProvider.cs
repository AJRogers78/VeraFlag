using System;
using System.Collections.Generic;
using System.Text;

namespace AisleBee.Infrastructure.Interfaces
{
    public interface ITenantProvider
    {
        Guid? GetTenantId();
    }
}
