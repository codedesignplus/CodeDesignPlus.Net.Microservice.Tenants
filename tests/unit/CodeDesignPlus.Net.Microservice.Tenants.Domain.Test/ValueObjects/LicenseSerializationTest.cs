using System.Collections.Generic;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ValueObjects;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Tenants.Domain.Test.ValueObjects;

/// <summary>
/// The license of the tenant travels in events and in the cache to other microservices through the serializer of the
/// SDK, which is Newtonsoft: a round trip must rebuild it whole and its JSON must not change (pendings/785).
/// </summary>
public class LicenseSerializationTest
{
    /// <summary>
    /// The JSON that the code in main writes for <see cref="CreateLicense"/>, taken from a git archive of main.
    /// </summary>
    private const string JsonInMain = """{"Id":"7e8f9a0b-1c2d-4e3f-9a4b-5c6d7e8f9a0b","Name":"Estándar","StartDate":"2026-01-01T05:00:00Z","EndDate":"2027-01-01T05:00:00Z","Modules":[{"Id":"b9c0d1e2-f3a4-4b5c-9d6e-7f8a9b0c1d2e","Name":"Reservas"}],"Metadata":{"Seats":"300"}}""";

    [Fact]
    public void RoundTrip_License_KeepsEveryField()
    {
        // Arrange
        var license = CreateLicense();

        // Act
        var copy = JsonSerializer.Deserialize<License>(JsonSerializer.Serialize(license));

        // Assert
        Assert.Equal((license.Id, license.Name, license.StartDate, license.EndDate), (copy.Id, copy.Name, copy.StartDate, copy.EndDate));
        Assert.Equal(license.Modules, copy.Modules);
        Assert.Equal(license.Metadata, copy.Metadata);
    }

    [Fact]
    public void Serialize_License_WritesTheSameJsonAsMain()
    {
        // Act
        var json = JsonSerializer.Serialize(CreateLicense());

        // Assert
        Assert.Equal(JsonInMain, json);
    }

    [Fact]
    public void Deserialize_TheJsonOfMain_RebuildsTheLicense()
    {
        // Act
        var license = JsonSerializer.Deserialize<License>(JsonInMain);

        // Assert
        Assert.Equal(JsonInMain, JsonSerializer.Serialize(license));
    }

    private static License CreateLicense()
    {
        var start = Instant.FromUtc(2026, 1, 1, 5, 0);

        return License.Create(
            Guid.Parse("7e8f9a0b-1c2d-4e3f-9a4b-5c6d7e8f9a0b"),
            "Estándar",
            start,
            start.Plus(Duration.FromDays(365)),
            [new ModuleInfo(Guid.Parse("b9c0d1e2-f3a4-4b5c-9d6e-7f8a9b0c1d2e"), "Reservas")],
            new Dictionary<string, string> { ["Seats"] = "300" });
    }
}
