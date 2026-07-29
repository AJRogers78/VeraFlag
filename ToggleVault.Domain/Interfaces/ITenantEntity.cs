using System;
using System.Collections.Generic;
using System.Text;

namespace ToggleVault.Domain.Interfaces;
    public interface ITenantEntity
    {
        Guid TenantId { get; set; }
    }

