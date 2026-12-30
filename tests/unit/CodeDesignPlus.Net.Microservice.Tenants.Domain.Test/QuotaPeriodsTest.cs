using System.Collections.Generic;
using System.Linq;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ServiceDomain;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.Test.Helpers;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ValueObjects;
using Xunit;
using Period = CodeDesignPlus.Net.Microservice.Tenants.Domain.ServiceDomain.QuotaPeriods.Period;

namespace CodeDesignPlus.Net.Microservice.Tenants.Domain.Test;

/// <summary>
/// En qué periodo vale cada cupo: el de cada paquete, desde que se compró hasta que vence, y el de la licencia.
/// </summary>
public class QuotaPeriodsTest
{
    private const string Meetings = "assemblies_number_meetings";

    private static readonly DateTimeZone Bogota = DateTimeZoneProviders.Tzdb["America/Bogota"];

    private static Instant Day(int year, int month, int day) => new LocalDate(year, month, day).AtStartOfDayInZone(Bogota).ToInstant();

    private static License LicenseOf(Instant start, Instant end, string? meetings = null) => License.Create(Guid.NewGuid(), "Estándar", start, end, [], meetings is null ? [] : new Dictionary<string, string> { [Meetings] = meetings });

    private static TenantPackage Package(Instant start, Instant end, string meetings, TenantPackage? replaces = null) => new(
        Guid.NewGuid(), Guid.NewGuid(), "Sala virtual a la medida", start, end, replaces?.LineId,
        [new TenantPackageAttribute(Meetings, meetings, "Sum"), new TenantPackageAttribute("assemblies_max_participants", "100", "Max")]);

    /// <summary>
    /// Un paquete vale desde que se compró hasta que vence, aunque en medio cambie el año.
    /// </summary>
    [Fact]
    public void OfPackages_ASinglePackage_IsItsOwnPeriod()
    {
        // Act
        var periods = QuotaPeriods.OfPackages([Package(Day(2026, 11, 27), Day(2027, 11, 27), "6")], Meetings);

        // Assert
        Assert.Equal([new Period(Day(2026, 11, 27), Day(2027, 11, 27), 6)], periods);
    }

    /// <summary>
    /// Ampliar un paquete de 2 a 4 no borra lo ya gastado: sigue siendo el mismo periodo, ahora con 4.
    /// </summary>
    [Fact]
    public void OfPackages_AnExtension_KeepsTheStartOfThePackage()
    {
        // Arrange
        var bought = Package(Day(2026, 12, 1), Day(2027, 11, 28), "2");
        var extended = Package(Day(2026, 12, 30), Day(2027, 11, 28), "4", bought);

        // Act
        var periods = QuotaPeriods.OfPackages([bought, extended], Meetings);

        // Assert
        Assert.Equal([new Period(Day(2026, 12, 1), Day(2027, 11, 28), 4)], periods);
    }

    /// <summary>
    /// Si la línea que reemplaza a mitad de periodo dura más (un cambio de licencia), lo gastado sigue contando hasta la
    /// fecha en que vencía el paquete, y desde ahí empieza otro periodo.
    /// </summary>
    [Fact]
    public void OfPackages_AReplacementThatLastsLonger_StartsAnotherPeriodWhereTheFirstEnded()
    {
        // Arrange
        var bought = Package(Day(2026, 1, 10), Day(2027, 1, 10), "6");
        var changed = Package(Day(2026, 10, 1), Day(2027, 10, 1), "6", bought);

        // Act
        var periods = QuotaPeriods.OfPackages([bought, changed], Meetings);

        // Assert
        Assert.Equal([new Period(Day(2026, 1, 10), Day(2027, 1, 10), 6), new Period(Day(2027, 1, 10), Day(2027, 10, 1), 6)], periods);
    }

    /// <summary>
    /// Renovar, aunque se pague antes, es un periodo nuevo que empieza donde termina el anterior.
    /// </summary>
    [Fact]
    public void OfPackages_ARenewal_IsAnotherPeriod()
    {
        // Arrange
        var bought = Package(Day(2026, 11, 27), Day(2027, 11, 27), "6");
        var renewed = Package(Day(2027, 11, 27), Day(2028, 11, 27), "6", bought);

        // Act
        var periods = QuotaPeriods.OfPackages([bought, renewed], Meetings);

        // Assert
        Assert.Equal([new Period(Day(2026, 11, 27), Day(2027, 11, 27), 6), new Period(Day(2027, 11, 27), Day(2028, 11, 27), 6)], periods);
    }

    /// <summary>
    /// Lo que ven los micros: los periodos de los paquetes con el de la licencia que también trae reuniones, y aparte los de
    /// la licencia. Los atributos que no se suman no llevan periodos.
    /// </summary>
    [Fact]
    public void Publish_LicenseAndPackageWithMeetings_WritesBoth()
    {
        // Arrange
        var license = LicenseOf(Day(2026, 11, 1), Day(2027, 11, 1), "2");

        // Act
        var attributes = QuotaPeriods.Publish(license, [Package(Day(2026, 12, 1), Day(2027, 11, 1), "6")], Bogota, Day(2026, 12, 30));

        // Assert
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["license_terms"] = "2026-11-01T05:00:00Z/2027-11-01T05:00:00Z;2027-11-01T05:00:00Z/2028-11-01T05:00:00Z",
                [Meetings + "_periods"] = "2026-11-01T05:00:00Z/2027-11-01T05:00:00Z=2;2026-12-01T05:00:00Z/2027-11-01T05:00:00Z=6;2027-11-01T05:00:00Z/2028-11-01T05:00:00Z=2",
            },
            attributes);
    }

    /// <summary>
    /// Con licencia mensual lo que trae para doce meses no vuelve a empezar cada mes: la renovación conserva el inicio.
    /// </summary>
    [Fact]
    public void Publish_MonthlyLicenseRenewedSeveralTimes_KeepsTheTwelveMonthTerm()
    {
        // Arrange
        var license = LicenseOf(Day(2026, 3, 15), Day(2027, 5, 15), "2");

        // Act
        var attributes = QuotaPeriods.Publish(license, [], Bogota, Day(2027, 4, 20));

        // Assert
        Assert.Equal("2027-03-15T05:00:00Z/2028-03-15T05:00:00Z;2028-03-15T05:00:00Z/2029-03-15T05:00:00Z", attributes["license_terms"]);
    }

    /// <summary>
    /// Con la licencia vencida los paquetes no cuentan, y sus periodos tampoco se publican.
    /// </summary>
    [Fact]
    public void Publish_LicenseNotPaid_LeavesThePackagesOut()
    {
        // Arrange
        var license = LicenseOf(Day(2026, 11, 1), Day(2026, 12, 1));

        // Act
        var attributes = QuotaPeriods.Publish(license, [Package(Day(2026, 11, 5), Day(2027, 11, 5), "6")], Bogota, Day(2026, 12, 10));

        // Assert
        Assert.Equal(["license_terms"], attributes.Keys);
    }

    /// <summary>
    /// Una zona que falta no se reemplaza por otra ni rompe la foto: vale la vigencia de la licencia.
    /// </summary>
    [Fact]
    public void Publish_WithoutTimeZone_UsesTheWholeLicense()
    {
        // Act
        var attributes = QuotaPeriods.Publish(LicenseOf(Day(2026, 11, 1), Day(2027, 11, 1)), [], null, Day(2026, 12, 10));

        // Assert
        Assert.Equal("2026-11-01T05:00:00Z/2027-11-01T05:00:00Z", attributes["license_terms"]);
    }

    /// <summary>
    /// Un paquete vencido se conserva mientras siga vigente otro con el que coincidió, porque pagó parte de lo gastado en
    /// ese tiempo; cuando ninguno lo necesita se descarta.
    /// </summary>
    [Theory]
    [InlineData(2027, 6, 1, 3)]
    [InlineData(2027, 12, 1, 2)]
    public void ApplyPackages_AnExpiredPackage_StaysOnlyWhileAnotherOverlapsIt(int secondYear, int secondMonth, int secondDay, int expected)
    {
        // Arrange
        var start = Day(2026, 11, 10);
        var tenant = TenantAggregate.Create(Guid.NewGuid(), "Conjunto", Utils.TypeDocument, "900123456", null, "3107845123", "admin@example.com", Utils.Location, LicenseOf(Day(2027, 11, 20), Day(2030, 11, 20)), true, Guid.NewGuid(), DocumentCheckDigitRules.None);
        var second = Day(secondYear, secondMonth, secondDay);
        tenant.ApplyPackages([Package(start, Day(2027, 11, 10), "6"), Package(second, second + Duration.FromDays(365), "6")], Day(2026, 11, 10), Guid.NewGuid());

        // Act
        tenant.ApplyPackages([Package(Day(2027, 12, 20), Day(2028, 12, 20), "2")], Day(2027, 12, 20), Guid.NewGuid());

        // Assert
        Assert.Equal(expected, tenant.Packages!.Count);
    }
}
