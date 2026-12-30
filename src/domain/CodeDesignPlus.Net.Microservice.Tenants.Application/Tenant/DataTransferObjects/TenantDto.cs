using CodeDesignPlus.Net.Microservice.Tenants.Domain.ValueObjects;
using CodeDesignPlus.Net.ValueObjects.Location;
using CodeDesignPlus.Net.ValueObjects.Financial;

namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.DataTransferObjects;

/// <summary>
/// A tenant: the organization that uses the platform, such as a residential complex, with its identity document,
/// contact details, address and license.
/// </summary>
public class TenantDto: IDtoBase
{
    /// <summary>
    /// The identifier of the tenant.
    /// </summary>
    /// <example>3f6b2c1e-8d4a-4e7b-9a15-6c2d0e9f7b42</example>
    public required Guid Id { get; set; }

    /// <summary>
    /// The name of the tenant.
    /// </summary>
    /// <example>Conjunto Residencial Los Almendros</example>
    public string Name { get; set; } = null!;

    /// <summary>
    /// The type of the identity document of the tenant: its code in the catalog of document types and its name.
    /// </summary>
    /// <example>{"code":"31","name":"NIT"}</example>
    public TypeDocument TypeDocument { get; set; } = null!;

    /// <summary>
    /// The number of the identity document, with a hyphen before the check digit when its type carries one.
    /// </summary>
    /// <example>901245673-7</example>
    public string NumberDocument { get; set; } = null!;

    /// <summary>
    /// The website of the tenant, if it has one.
    /// </summary>
    /// <example>https://www.conjuntolosalmendros.com.co</example>
    public Uri? Domain { get; set; }

    /// <summary>
    /// The contact phone in international format.
    /// </summary>
    /// <example>+573107845123</example>
    public string Phone { get; set; } = null!;

    /// <summary>
    /// The contact email.
    /// </summary>
    /// <example>administracion@conjuntolosalmendros.com.co</example>
    public string Email { get; set; } = null!;

    /// <summary>
    /// The address of the tenant: country, state, city, locality, neighborhood, street address and postal code.
    /// </summary>
    public Location Location { get; set; } = null!;

    /// <summary>
    /// The license in effect: the license of the tenant combined with the add-on packages that apply today. Read the
    /// modules and limits of the tenant from here.
    /// </summary>
    public License License { get; set; } = null!;

    /// <summary>
    /// The license of the tenant without add-on packages. To update a tenant, send this one back and not
    /// <c>license</c>: that one already includes the packages, and they would be counted twice.
    /// </summary>
    public License? BaseLicense { get; set; }

    /// <summary>
    /// The periods each quota of the license and of its add-on packages is valid for, as text attributes. They are for the
    /// services that count what is used of a quota; screens do not show them.
    /// </summary>
    public Dictionary<string, string> QuotaPeriods { get; set; } = [];

    /// <summary>
    /// Whether the tenant can use the platform.
    /// </summary>
    /// <example>true</example>
    public bool IsActive { get; set; }

    /// <summary>
    /// When the tenant was deleted, in UTC. Empty while it is not deleted.
    /// </summary>
    /// <example>2026-11-20T15:30:00Z</example>
    public Instant? DeletedAt { get; set; }

    /// <summary>
    /// When the data of a deleted tenant is purged, in UTC. Until then the tenant can be restored.
    /// </summary>
    /// <example>2026-12-20T15:30:00Z</example>
    public Instant? PurgeAfter { get; set; }
}
