using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodeDesignPlus.Net.Core.Abstractions;
using CodeDesignPlus.Net.Microservice.Tenants.Application.Test.Helpers;
using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Consumers;
using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.DomainEvents;
using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Services;
using CodeDesignPlus.Net.Microservice.Tenants.Domain;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ServiceDomain;
using CodeDesignPlus.Net.PubSub.Abstractions;
using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.ValueObjects.Location;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Test.Consumers;

/// <summary>
/// La zona horaria corregida en ms-locations llega a la copia de ubicación de cada copropiedad (pendings/791). Mexico tiene
/// varias zonas: el cambio de una ciudad solo toca a las copropiedades de esa ciudad.
/// </summary>
public class LocationTimezoneHandlersTest
{
    private static readonly Country Mexico = Country.Create(Guid.NewGuid(), "México", "MX", "MEX", 484, "+52", "America/Mexico_City",
        Currency.Create(Guid.NewGuid(), "Peso mexicano", "MXN", "$", 2, 484));

    private static readonly State BajaCalifornia = State.Create(Guid.NewGuid(), "Baja California", "02");

    private static readonly State QuintanaRoo = State.Create(Guid.NewGuid(), "Quintana Roo", "23");

    private readonly Mock<ITenantRepository> repository = new();
    private readonly Mock<ITenantSnapshotPublisher> snapshots = new();
    private readonly Mock<IPubSub> pubsub = new();

    private readonly TenantAggregate tijuana = CreateTenant(BajaCalifornia, City.Create(Guid.NewGuid(), "Tijuana", "America/Mexico_City"));
    private readonly TenantAggregate cancun = CreateTenant(QuintanaRoo, City.Create(Guid.NewGuid(), "Cancún", "America/Cancun"));

    private static TenantAggregate CreateTenant(State state, City city)
    {
        var location = Location.Create(Mexico, state, city, null, null, "Calle 1 #2-3", "22000");

        var tenant = TenantAggregate.Create(Guid.NewGuid(), $"Conjunto {city.Name}", Utils.TypeDocument, "123456789", null, "3107845123", "fake@fake.com", location,
            Utils.License, true, Guid.NewGuid(), DocumentCheckDigitRules.None);

        tenant.GetAndClearEvents();

        return tenant;
    }

    private SyncCityTimezoneHandler CityHandler() => new(repository.Object, snapshots.Object, pubsub.Object, NullLogger<SyncCityTimezoneHandler>.Instance);

    private SyncCountryTimezoneHandler CountryHandler() => new(repository.Object, snapshots.Object, pubsub.Object, NullLogger<SyncCountryTimezoneHandler>.Instance);

    /// <summary>
    /// Se corrige la zona de Tijuana: su copropiedad la toma, se guarda, se republica su foto y sale
    /// <c>TenantLocationUpdated</c>; la de Cancún, en otra ciudad, no se toca.
    /// </summary>
    [Fact]
    public async Task CityUpdated_CopiesTheZoneOnlyToTenantsOfThatCity()
    {
        var cityId = tijuana.Location.City.Id;
        repository.Setup(x => x.FindByCityAsync(cityId, It.IsAny<CancellationToken>())).ReturnsAsync([tijuana]);

        await CityHandler().HandleAsync(new CityUpdatedDomainEvent(cityId, "America/Tijuana"), CancellationToken.None);

        Assert.Equal("America/Tijuana", tijuana.Location.City.Timezone);
        Assert.Equal("America/Cancun", cancun.Location.City.Timezone);
        Assert.Equal(TenantSnapshotReconciliationService.SystemUserId, tijuana.UpdatedBy);

        repository.Verify(x => x.UpdateAsync(tijuana, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.UpdateAsync(cancun, It.IsAny<CancellationToken>()), Times.Never);
        snapshots.Verify(x => x.PublishAsync(tijuana, It.IsAny<CancellationToken>()), Times.Once);
        pubsub.Verify(x => x.PublishAsync(It.Is<IReadOnlyList<IDomainEvent>>(e => e.Count == 1 && e[0] is TenantLocationUpdatedDomainEvent), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>
    /// Una reentrega con la misma zona no guarda ni publica nada.
    /// </summary>
    [Fact]
    public async Task CityUpdated_SameZone_DoesNothing()
    {
        var cityId = cancun.Location.City.Id;
        repository.Setup(x => x.FindByCityAsync(cityId, It.IsAny<CancellationToken>())).ReturnsAsync([cancun]);

        await CityHandler().HandleAsync(new CityUpdatedDomainEvent(cityId, "America/Cancun"), CancellationToken.None);

        repository.Verify(x => x.UpdateAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        snapshots.Verify(x => x.PublishAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
        pubsub.Verify(x => x.PublishAsync(It.IsAny<IReadOnlyList<IDomainEvent>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Una ciudad que llega sin zona no borra la que tenía la copropiedad: ni siquiera se consulta.
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task CityUpdated_WithoutZone_KeepsTheCurrentOne(string timezone)
    {
        await CityHandler().HandleAsync(new CityUpdatedDomainEvent(tijuana.Location.City.Id, timezone), CancellationToken.None);

        Assert.Equal("America/Mexico_City", tijuana.Location.City.Timezone);
        repository.Verify(x => x.FindByCityAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>
    /// Se corrige la zona del país: las dos copropiedades la copian en su país y cada una conserva la de su ciudad, que es
    /// la que manda.
    /// </summary>
    [Fact]
    public async Task CountryUpdated_CopiesTheZoneToEveryTenantOfTheCountryAndKeepsTheirCities()
    {
        repository.Setup(x => x.FindByCountryAsync(Mexico.Id, It.IsAny<CancellationToken>())).ReturnsAsync([tijuana, cancun]);

        await CountryHandler().HandleAsync(new CountryUpdatedDomainEvent(Mexico.Id, "America/Monterrey"), CancellationToken.None);

        Assert.Equal("America/Monterrey", tijuana.Location.Country.Timezone);
        Assert.Equal("America/Monterrey", cancun.Location.Country.Timezone);
        Assert.Equal("America/Mexico_City", tijuana.Location.City.Timezone);
        Assert.Equal("America/Cancun", cancun.Location.City.Timezone);
        Assert.Equal("MXN", cancun.Location.Country.Currency.Code);

        repository.Verify(x => x.UpdateAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        snapshots.Verify(x => x.PublishAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
