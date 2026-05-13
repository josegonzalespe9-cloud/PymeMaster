using System;
using System.Collections.Generic;
using System.Text;

namespace PymeMaster.Domain.Interfaces
{
    public interface ITenantService
    {
        // Esta función devolverá el ID de la empresa (Tenant) del usuario actual
        Guid GetTenantId();
    }
}
