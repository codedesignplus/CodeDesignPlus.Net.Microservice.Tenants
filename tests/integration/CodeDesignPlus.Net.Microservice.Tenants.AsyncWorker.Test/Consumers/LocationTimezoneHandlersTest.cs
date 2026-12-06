using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.DomainEvents;
using CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Test.Helpers;
using CodeDesignPlus.Net.Microservice.Tenants.Domain;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.Repositories;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Financial;
using CodeDesignPlus.Net.ValueObjects.Location;

namespace CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Test.Consumers;

/// <summary>
/// La zona corregida en ms-locations llega, por RabbitMQ y con Mongo de verdad, a la copia de ubicación de cada
/// copropiedad (pendings/791). Cuatro copropiedades en México, en ciudades de zonas distintas.
/// </summary>
public class LocationTimezoneHandlersTest(Server<Program> server) : ConsumerServerBase(server)
{
    private static readonly Country Mexico = Country.Create(Guid.NewGuid(), "México", "MX", "MEX", 484, "+52", "America/Mexico_City",
        Currency.Create(Guid.NewGuid(), "Peso mexicano", "MXN", "$", 2, 484));

    private static TenantAggregate CreateTenant(Country country, string stateName, string stateCode, string cityName, string cityZone)
    {
        var location = Location.Create(country, State.Create(Guid.NewGuid(), stateName, stateCode), City.Create(Guid.NewGuid(), cityName, cityZone),
            null, null, "Calle 1 #2-3", "22000");

        var license = License.Create(Guid.NewGuid(), "Licencia de prueba", SystemClock.Instance.GetCurrentInstant(),
            SystemClock.Instance.GetCurrentInstant().Plus(Duration.FromDays(30)), [], new Dictionary<string, string> { { "User", "10" } });

        return TenantAggregate.Create(Guid.NewGuid(), $"Conjunto {cityName}", TypeDocument.Create("CC", "Cédula de Ciudadanía"), "123456789", null,
            "3107845123", "fake@fake.com", location, license, true, Guid.NewGuid(), DocumentCheckDigitRules.None);
    }

    private async Task<TenantAggregate> ReadAsync(ITenantRepository repository, Guid id) => await repository.FindAsync<TenantAggregate>(id, CancellationToken.None);

    /// <summary>
    /// Tijuana se sembró con la zona de Ciudad de México y se corrige a America/Tijuana: solo cambia su copropiedad;
    /// Hermosillo, Ciudad de México y Cancún conservan la suya.
    /// </summary>
    [Fact]
    public async Task CityUpdated_CorrectsOnlyTheTenantsOfThatCity()
    {
        var repository = this.Services.GetRequiredService<ITenantRepository>();
        var pubsub = this.Services.GetRequiredService<IPubSub>();

        var tijuana = CreateTenant(Mexico, "Baja California", "02", "Tijuana", "America/Mexico_City");
        var hermosillo = CreateTenant(Mexico, "Sonora", "26", "Hermosillo", "America/Hermosillo");
        var cdmx = CreateTenant(Mexico, "Ciudad de México", "09", "Cuauhtémoc", "America/Mexico_City");
        var cancun = CreateTenant(Mexico, "Quintana Roo", "23", "Benito Juárez", "America/Cancun");

        foreach (var tenant in new[] { tijuana, hermosillo, cdmx, cancun })
            await repository.CreateAsync(tenant, CancellationToken.None);

        await this.WaitForSubscriptionsAsync();
        await pubsub.PublishAsync(new CityUpdatedDomainEvent(tijuana.Location.City.Id, "America/Tijuana"), CancellationToken.None);

        var corrected = await WaitUntilAsync(async () => (await ReadAsync(repository, tijuana.Id)).Location.City.Timezone == "America/Tijuana");

        Assert.True(corrected, "La copropiedad de Tijuana no tomó America/Tijuana.");
        Assert.Equal("America/Hermosillo", (await ReadAsync(repository, hermosillo.Id)).Location.City.Timezone);
        Assert.Equal("America/Mexico_City", (await ReadAsync(repository, cdmx.Id)).Location.City.Timezone);
        Assert.Equal("America/Cancun", (await ReadAsync(repository, cancun.Id)).Location.City.Timezone);
    }

    /// <summary>
    /// Se corrige la zona del país: la copropiedad la toma en su país y conserva la de su ciudad, que es la que manda.
    /// </summary>
    [Fact]
    public async Task CountryUpdated_CopiesTheCountryZoneAndKeepsTheCityZone()
    {
        var repository = this.Services.GetRequiredService<ITenantRepository>();
        var pubsub = this.Services.GetRequiredService<IPubSub>();

        var country = Country.Create(Guid.NewGuid(), "México", "MX", "MEX", 484, "+52", "America/Mexico_City",
            Currency.Create(Guid.NewGuid(), "Peso mexicano", "MXN", "$", 2, 484));
        var cancun = CreateTenant(country, "Quintana Roo", "23", "Benito Juárez", "America/Cancun");

        await repository.CreateAsync(cancun, CancellationToken.None);

        await this.WaitForSubscriptionsAsync();
        await pubsub.PublishAsync(new CountryUpdatedDomainEvent(country.Id, "America/Monterrey"), CancellationToken.None);

        var corrected = await WaitUntilAsync(async () => (await ReadAsync(repository, cancun.Id)).Location.Country.Timezone == "America/Monterrey");

        Assert.True(corrected, "La copropiedad no tomó la zona corregida del país.");
        Assert.Equal("America/Cancun", (await ReadAsync(repository, cancun.Id)).Location.City.Timezone);
    }
}
