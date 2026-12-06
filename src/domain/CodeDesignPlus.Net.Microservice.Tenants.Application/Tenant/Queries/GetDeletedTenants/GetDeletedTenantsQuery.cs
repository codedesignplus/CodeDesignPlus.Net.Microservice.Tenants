namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Queries.GetDeletedTenants;

public record GetDeletedTenantsQuery() : IQuery<List<TenantDto>>;
