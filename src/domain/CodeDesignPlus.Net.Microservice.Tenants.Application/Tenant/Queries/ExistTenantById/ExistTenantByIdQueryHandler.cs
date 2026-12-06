namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Queries.ExistTenantById;

public class ExistTenantByIdQueryHandler(ITenantRepository repository, ICacheManager cacheManager)
    : IQueryHandler<ExistTenantByIdQuery, bool>
{
    public async ValueTask<bool> Handle(ExistTenantByIdQuery request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var exists = await cacheManager.ExistsAsync(TenantQueryCacheKeys.ById(request.Id));

        if(!exists)
            exists = await repository.ExistsAsync<TenantAggregate>(request.Id, cancellationToken);

        return exists;
    }
}
