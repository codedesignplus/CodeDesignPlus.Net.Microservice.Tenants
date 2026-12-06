namespace CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.DomainEvents;

/// <summary>
/// Gemelo de <c>CityUpdatedDomainEvent</c> de ms-locations: se editó una ciudad del catálogo (pendings/791). Solo lo que
/// usa este micro; los nombres de los parámetros son los de las propiedades.
/// </summary>
/// <param name="aggregateId">La ciudad.</param>
/// <param name="timezone">Su zona IANA.</param>
/// <param name="eventId">El identificador del evento.</param>
/// <param name="occurredAt">Cuándo ocurrió.</param>
/// <param name="metadata">Los metadatos.</param>
[EventKey("CityAggregate", 1, "CityUpdatedDomainEvent", "ms-locations")]
public class CityUpdatedDomainEvent(
    Guid aggregateId,
    string timezone,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>La zona IANA de la ciudad.</summary>
    public string Timezone { get; } = timezone;
}

/// <summary>
/// Gemelo de <c>CountryUpdatedDomainEvent</c> de ms-locations: se editó un país del catálogo (pendings/791). Solo lo que
/// usa este micro; los nombres de los parámetros son los de las propiedades.
/// </summary>
/// <param name="aggregateId">El país.</param>
/// <param name="timezone">Su zona IANA.</param>
/// <param name="eventId">El identificador del evento.</param>
/// <param name="occurredAt">Cuándo ocurrió.</param>
/// <param name="metadata">Los metadatos.</param>
[EventKey("CountryAggregate", 1, "CountryUpdatedDomainEvent", "ms-locations")]
public class CountryUpdatedDomainEvent(
    Guid aggregateId,
    string timezone,
    Guid? eventId = null,
    Instant? occurredAt = null,
    Dictionary<string, object>? metadata = null
) : DomainEvent(aggregateId, eventId, occurredAt, metadata)
{
    /// <summary>La zona IANA del país.</summary>
    public string Timezone { get; } = timezone;
}
