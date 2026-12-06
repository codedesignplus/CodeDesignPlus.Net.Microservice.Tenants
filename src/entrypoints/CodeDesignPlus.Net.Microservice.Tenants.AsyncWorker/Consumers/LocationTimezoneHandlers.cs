using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.DomainEvents;
using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Services;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ServiceDomain;

namespace CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Consumers;

/// <summary>
/// Lo común de llevar a las copropiedades la zona horaria corregida en ms-locations (pendings/791).
/// </summary>
/// <remarks>
/// Cada micro lee la zona de la copia de ubicación que guarda la copropiedad (<c>ITenant.TimeZone</c>: la de la ciudad y,
/// si no trae, la del país). Por cada copropiedad afectada se guarda, se republica su foto —la que leen los micros por
/// el SDK— y se publica <c>TenantLocationUpdated</c>.
/// </remarks>
public static class LocationTimezoneSync
{
    /// <summary>
    /// Aplica el cambio a cada copropiedad y la republica.
    /// </summary>
    /// <param name="repository">El repositorio de copropiedades.</param>
    /// <param name="snapshots">Quien publica la foto del tenant.</param>
    /// <param name="pubsub">El bus.</param>
    /// <param name="tenants">Las copropiedades de la ciudad o del país.</param>
    /// <param name="apply">El cambio; devuelve <c>false</c> si la copropiedad ya tenía esa zona.</param>
    /// <param name="logger">El registro.</param>
    /// <param name="token">Token de cancelación.</param>
    /// <returns>La tarea.</returns>
    public static async Task ApplyAsync(ITenantRepository repository, ITenantSnapshotPublisher snapshots, IPubSub pubsub, IEnumerable<TenantAggregate> tenants, Func<TenantAggregate, bool> apply, ILogger logger, CancellationToken token)
    {
        foreach (var tenant in tenants)
        {
            if (!apply(tenant))
                continue;

            await repository.UpdateAsync(tenant, token);

            await snapshots.PublishAsync(tenant, token);

            await pubsub.PublishAsync(tenant.GetAndClearEvents(), token);

            logger.LogInformation("The location of tenant {TenantId} now carries the corrected time zone.", tenant.Id);
        }
    }
}

/// <summary>
/// Lleva a las copropiedades de una ciudad la zona horaria que se le corrigió en ms-locations (pendings/791).
/// </summary>
[QueueName<TenantAggregate>("SyncCityTimezoneHandler")]
public class SyncCityTimezoneHandler(ITenantRepository repository, ITenantSnapshotPublisher snapshots, IPubSub pubsub, ILogger<SyncCityTimezoneHandler> logger) : IEventHandler<CityUpdatedDomainEvent>
{
    /// <inheritdoc/>
    public async Task HandleAsync(CityUpdatedDomainEvent data, CancellationToken token)
    {
        // Una ciudad sin zona no se copia: la copropiedad conserva la que tenía y, si nunca tuvo, ITenant.TimeZone cae a la
        // del país.
        if (string.IsNullOrWhiteSpace(data.Timezone))
            return;

        var tenants = await repository.FindByCityAsync(data.AggregateId, token);

        await LocationTimezoneSync.ApplyAsync(repository, snapshots, pubsub, tenants, tenant => tenant.SyncCityTimezone(data.AggregateId, data.Timezone, TenantSnapshotReconciliationService.SystemUserId), logger, token);
    }
}

/// <summary>
/// Lleva a las copropiedades de un país la zona horaria que se le corrigió en ms-locations (pendings/791).
/// </summary>
[QueueName<TenantAggregate>("SyncCountryTimezoneHandler")]
public class SyncCountryTimezoneHandler(ITenantRepository repository, ITenantSnapshotPublisher snapshots, IPubSub pubsub, ILogger<SyncCountryTimezoneHandler> logger) : IEventHandler<CountryUpdatedDomainEvent>
{
    /// <inheritdoc/>
    public async Task HandleAsync(CountryUpdatedDomainEvent data, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(data.Timezone))
            return;

        var tenants = await repository.FindByCountryAsync(data.AggregateId, token);

        await LocationTimezoneSync.ApplyAsync(repository, snapshots, pubsub, tenants, tenant => tenant.SyncCountryTimezone(data.AggregateId, data.Timezone, TenantSnapshotReconciliationService.SystemUserId), logger, token);
    }
}
