
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ValueObjects;

namespace CodeDesignPlus.Net.Microservice.Tenants.Rest.Test.Controllers;

public class TenantControllerTest : ServerBase<Program>, IClassFixture<Server<Program>>
{
    private readonly Currency currency;
    private readonly Country country;
    private readonly State state;
    private readonly City city;
    private readonly Locality locality;
    private readonly Neighborhood neighborhood;
    private readonly Location location;
    private readonly License license;
    private readonly TypeDocument typeDocument = TypeDocument.Create("CC", "Cedula de Ciudadania");

    public TenantControllerTest(Server<Program> server) : base(server)
    {
        this.currency = Currency.Create(Guid.NewGuid(), "Colombian Peso", "COP", "$", 2, 170);
        this.country = Country.Create(Guid.NewGuid(), "Colombia", "CO", "COL", 170, "+57", "America/Bogota", this.currency);
        this.state = State.Create(Guid.NewGuid(), "Bogota", "DC");
        this.city = City.Create(Guid.NewGuid(), "Bogota", "America/Bogota");
        this.locality = Locality.Create(Guid.NewGuid(), "Punta Aranda");
        this.neighborhood = Neighborhood.Create(Guid.NewGuid(), "Galán");
        this.location = Location.Create(this.country, this.state, this.city, this.locality, this.neighborhood, "Calle 123 #45-67", "110111");

        this.license = License.Create(Guid.NewGuid(), "License Test", SystemClock.Instance.GetCurrentInstant(), SystemClock.Instance.GetCurrentInstant().Plus(Duration.FromDays(30)), [], new Dictionary<string, string>{
            { "User", "10" },
            { "Admin", "1" },
            { "Invoice", "1" }
        });

        server.InMemoryCollection = (x) =>
        {
            x.Add("Vault:Enable", "false");
            x.Add("Vault:Address", "http://localhost:8200");
            x.Add("Vault:Token", "root");
            x.Add("Solution", "CodeDesignPlus");
            x.Add("AppName", "my-test");
            x.Add("RabbitMQ:UserName", "guest");
            x.Add("RabbitMQ:Password", "guest");
            x.Add("Security:ValidAudiences:0", Guid.NewGuid().ToString());
            x.Add("Security:ValidIssuer", "https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0");
            x.Add("ServiceBus:Enable", "false");
            x.Add("RabbitMQ:Enable", "true");
            // The compose of the fixture returns before RabbitMQ accepts connections: retry instead of failing the first publish.
            x.Add("RabbitMQ:MaxRetry", "10");
            x.Add("RabbitMQ:RetryInterval", "5000");
        };
    }

    [Fact]
    public async Task GetTenants_ReturnOk()
    {
        var tenant = await this.CreateTenantAsync();

        var response = await this.RequestAsync("http://localhost/api/Tenant", null, HttpMethod.Get);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        var tenants = JsonSerializer.Deserialize<Pagination<TenantDto>>(json);

        Assert.NotNull(tenants);
        Assert.NotEmpty(tenants.Data);
        Assert.Contains(tenants.Data, x => x.Id == tenant.Id);
    }

    [Fact]
    public async Task GetTenantById_ReturnOk()
    {
        var tenantCreated = await this.CreateTenantAsync();

        var response = await this.RequestAsync($"http://localhost/api/Tenant/{tenantCreated.Id}", null, HttpMethod.Get);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await response.Content.ReadAsStringAsync();

        var tenant = JsonSerializer.Deserialize<TenantDto>(json);

        Assert.NotNull(tenant);
        Assert.Equal(tenantCreated.Id, tenant.Id);
        Assert.Equal(tenantCreated.Name, tenant.Name);
        Assert.Equal(tenantCreated.Domain, tenant.Domain);
    }

    [Fact]
    public async Task CreateTenant_ReturnNoContent()
    {
        var data = new CreateTenantDto()
        {
            Id = Guid.NewGuid(),
            Name = "Tenant Test",
            TypeDocument = this.typeDocument,
            NumberDocument = NewNumberDocument(),
            Domain = new Uri("http://localhost"),
            Phone = "+573107845123",
            Email = "administracion@tenant-test.com",
            License = this.license,
            Location = this.location,
            IsActive = true
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync("http://localhost/api/Tenant", content, HttpMethod.Post);

        var tenant = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(data.Id, tenant.Id);
        Assert.Equal(data.Name, tenant.Name);
        Assert.Equal(data.Domain, tenant.Domain);
        Assert.Equal(data.TypeDocument.Code, tenant.TypeDocument.Code);
        Assert.Equal(data.TypeDocument.Name, tenant.TypeDocument.Name);
        Assert.Equal(data.NumberDocument, tenant.NumberDocument);
        Assert.Equal(data.Phone, tenant.Phone);
        Assert.Equal(data.Email, tenant.Email);
        Assert.Equal(data.IsActive, tenant.IsActive);
        Assert.Equal(data.License.Id, tenant.License.Id);
        Assert.Equal(data.License.Name, tenant.License.Name);
        Assert.Equal(data.License.StartDate.ToString(), tenant.License.StartDate.ToString());
        Assert.Equal(data.License.EndDate.ToString(), tenant.License.EndDate.ToString());
        Assert.Equal(data.License.Metadata, tenant.License.Metadata);
        Assert.Equal(data.Location.Country.Id, tenant.Location.Country.Id);
        Assert.Equal(data.Location.Country.Name, tenant.Location.Country.Name);
        Assert.Equal(data.Location.Country.Code, tenant.Location.Country.Code);
        Assert.Equal(data.Location.Country.Timezone, tenant.Location.Country.Timezone);
        Assert.Equal(data.Location.Country.Currency.CurrencyId, tenant.Location.Country.Currency.CurrencyId);
        Assert.Equal(data.Location.Country.Currency.Code, tenant.Location.Country.Currency.Code);
        Assert.Equal(data.Location.Country.Currency.Name, tenant.Location.Country.Currency.Name);
        Assert.Equal(data.Location.State.Id, tenant.Location.State.Id);
        Assert.Equal(data.Location.State.Name, tenant.Location.State.Name);
        Assert.Equal(data.Location.City.Id, tenant.Location.City.Id);
        Assert.Equal(data.Location.City.Name, tenant.Location.City.Name);
        Assert.Equal(data.Location.City.Timezone, tenant.Location.City.Timezone);
        Assert.Equal(data.Location.Locality.Id, tenant.Location.Locality.Id);
        Assert.Equal(data.Location.Locality.Name, tenant.Location.Locality.Name);
        Assert.Equal(data.Location.Neighborhood.Id, tenant.Location.Neighborhood.Id);
        Assert.Equal(data.Location.Neighborhood.Name, tenant.Location.Neighborhood.Name);
    }

    [Fact]
    public async Task UpdateTenant_ReturnNoContent()
    {
        var tenantCreated = await this.CreateTenantAsync();

        var data = new UpdateTenantDto()
        {
            Id = tenantCreated.Id,
            Name = "Tenant Test Updated",
            TypeDocument = tenantCreated.TypeDocument,
            NumberDocument = tenantCreated.NumberDocument,
            Domain = new Uri("http://localhost"),
            Phone = "+573209876543",
            Email = "contacto@tenant-test-updated.com",
            License = this.license,
            Location = this.location,
            IsActive = true
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await this.RequestAsync($"http://localhost/api/Tenant/{tenantCreated.Id}", content, HttpMethod.Put);

        var Tenant = await this.GetRecordAsync(data.Id);

        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(data.Id, Tenant.Id);
        Assert.Equal(data.Name, Tenant.Name);
        Assert.Equal(data.Domain, Tenant.Domain);
        Assert.Equal(data.TypeDocument.Code, Tenant.TypeDocument.Code);
        Assert.Equal(data.TypeDocument.Name, Tenant.TypeDocument.Name);
        Assert.Equal(data.NumberDocument, Tenant.NumberDocument);
        Assert.Equal(data.Phone, Tenant.Phone);
        Assert.Equal(data.Email, Tenant.Email);
        Assert.Equal(data.IsActive, Tenant.IsActive);
        Assert.Equal(data.License.Id, Tenant.License.Id);
        Assert.Equal(data.License.Name, Tenant.License.Name);
        Assert.Equal(data.License.StartDate.ToString(), Tenant.License.StartDate.ToString());
        Assert.Equal(data.License.EndDate.ToString(), Tenant.License.EndDate.ToString());
        Assert.Equal(data.License.Metadata, Tenant.License.Metadata);
        Assert.Equal(data.Location.Country.Id, Tenant.Location.Country.Id);
        Assert.Equal(data.Location.Country.Name, Tenant.Location.Country.Name);
        Assert.Equal(data.Location.Country.Code, Tenant.Location.Country.Code);
        Assert.Equal(data.Location.Country.Timezone, Tenant.Location.Country.Timezone);
        Assert.Equal(data.Location.Country.Currency.CurrencyId, Tenant.Location.Country.Currency.CurrencyId);
        Assert.Equal(data.Location.Country.Currency.Code, Tenant.Location.Country.Currency.Code);
        Assert.Equal(data.Location.Country.Currency.Name, Tenant.Location.Country.Currency.Name);
        Assert.Equal(data.Location.State.Id, Tenant.Location.State.Id);
        Assert.Equal(data.Location.State.Name, Tenant.Location.State.Name);
        Assert.Equal(data.Location.City.Id, Tenant.Location.City.Id);
        Assert.Equal(data.Location.City.Name, Tenant.Location.City.Name);
        Assert.Equal(data.Location.City.Timezone, Tenant.Location.City.Timezone);
        Assert.Equal(data.Location.Locality.Id, Tenant.Location.Locality.Id);
        Assert.Equal(data.Location.Locality.Name, Tenant.Location.Locality.Name);
        Assert.Equal(data.Location.Neighborhood.Id, Tenant.Location.Neighborhood.Id);
        Assert.Equal(data.Location.Neighborhood.Name, Tenant.Location.Neighborhood.Name);
    }

    [Fact]
    public async Task DeleteTenant_ReturnNoContent()
    {
        var tenantCreated = await this.CreateTenantAsync();

        var response = await this.RequestAsync($"http://localhost/api/Tenant/{tenantCreated.Id}", null, HttpMethod.Delete);

        Assert.NotNull(response);
        Assert.True(response.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<CreateTenantDto> CreateTenantAsync()
    {
        var data = new CreateTenantDto()
        {
            Id = Guid.NewGuid(),
            Name = "Tenant Test",
            TypeDocument = this.typeDocument,
            NumberDocument = NewNumberDocument(),
            Domain = new Uri("http://localhost"),
            Phone = "+573107845123",
            Email = "administracion@tenant-test.com",
            License = this.license,
            Location = this.location,
            IsActive = true
        };

        var json = JsonSerializer.Serialize(data);

        var content = new StringContent(json, Encoding.UTF8, "application/json");

        await this.RequestAsync("http://localhost/api/Tenant", content, HttpMethod.Post);

        return data;
    }

    /// <summary>
    /// Another tenant cannot have the same type and number of document, so each tenant gets its own number.
    /// </summary>
    private static string NewNumberDocument() => Random.Shared.NextInt64(1_000_000_000, 9_999_999_999).ToString();

    private async Task<TenantDto> GetRecordAsync(Guid id)
    {
        var response = await this.RequestAsync($"http://localhost/api/Tenant/{id}", null, HttpMethod.Get);

        var json = await response.Content.ReadAsStringAsync();

        return JsonSerializer.Deserialize<TenantDto>(json)!;
    }

    private async Task<HttpResponseMessage> RequestAsync(string uri, HttpContent? content, HttpMethod method)
    {
        var httpRequestMessage = new HttpRequestMessage()
        {
            RequestUri = new Uri(uri),
            Content = content,
            Method = method
        };
        httpRequestMessage.Headers.Authorization = new AuthenticationHeaderValue("TestAuth");

        var response = await Client.SendAsync(httpRequestMessage);

        if (!response.IsSuccessStatusCode)
        {
            var data = await response.Content.ReadAsStringAsync();
            throw new Exception(data);
        }

        return response;
    }

}
