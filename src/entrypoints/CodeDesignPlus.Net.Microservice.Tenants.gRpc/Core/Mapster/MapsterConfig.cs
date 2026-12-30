using CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Commands.CreateTenant;
using CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Commands.UpdateTenant;
using NodaTime;
using NodaTime.Serialization.Protobuf;
using NodaTime.Text;

namespace CodeDesignPlus.Net.Microservice.Tenants.gRpc.Core.Mapster;

public static class MapsterConfig
{
    public static void Configure()
    {
        TypeAdapterConfig.GlobalSettings
            .NewConfig<CreateTenantRequest, CreateTenantCommand>()
            .ConstructUsing(src => new CreateTenantCommand(
                Guid.Parse(src.Id),
                src.Name,
                Domain.ValueObjects.TypeDocument.Create(src.TypeDocument.Code, src.TypeDocument.Name),
                src.NumbreDocument,
                string.IsNullOrEmpty(src.Domain) ? null : new Uri(src.Domain),
                src.Phone,
                src.Email,
                CodeDesignPlus.Net.ValueObjects.Location.Location.Create(
                    CodeDesignPlus.Net.ValueObjects.Location.Country.Create(
                        Guid.Parse(src.Location.Country.Id),
                        src.Location.Country.Name,
                        src.Location.Country.Alpha2,
                        src.Location.Country.Alpha3,
                        (ushort)src.Location.Country.Code,
                        src.Location.Country.PhoneCode,
                        src.Location.Country.Timezone,
                        CodeDesignPlus.Net.ValueObjects.Financial.Currency.Create(
                            Guid.Parse(src.Location.Country.Currency.Id),
                            src.Location.Country.Currency.Name,
                            src.Location.Country.Currency.Code,
                            src.Location.Country.Currency.Symbol,
                            (short)src.Location.Country.Currency.DecimalDigits,
                            (short)src.Location.Country.Currency.NumericCode
                        )
                    ),
                    CodeDesignPlus.Net.ValueObjects.Location.State.Create(Guid.Parse(src.Location.State.Id), src.Location.State.Name, src.Location.State.Code),
                    CodeDesignPlus.Net.ValueObjects.Location.City.Create(Guid.Parse(src.Location.City.Id), src.Location.City.Name, src.Location.City.Timezone),
                    // Localidad y barrio son opcionales: la mayoría de los municipios no tiene (pendings/130).
                    src.Location.Locality == null || string.IsNullOrEmpty(src.Location.Locality.Id)
                        ? null
                        : CodeDesignPlus.Net.ValueObjects.Location.Locality.Create(Guid.Parse(src.Location.Locality.Id), src.Location.Locality.Name),
                    src.Location.Neighborhood == null || string.IsNullOrEmpty(src.Location.Neighborhood.Id)
                        ? null
                        : CodeDesignPlus.Net.ValueObjects.Location.Neighborhood.Create(Guid.Parse(src.Location.Neighborhood.Id), src.Location.Neighborhood.Name),
                    src.Location.Address,
                    src.Location.PostalCode
                ),
                Domain.ValueObjects.License.Create(
                    Guid.Parse(src.License.Id),
                    src.License.Name,
                    InstantPattern.General.Parse(src.License.StartDate).Value,
                    InstantPattern.General.Parse(src.License.EndDate).Value,
                    ToModuleInfo(src.License.Modules),
                    src.License.Metadata.ToDictionary()
                ),
                Guid.Empty,
                src.IsActive
            ));

        TypeAdapterConfig.GlobalSettings
            .NewConfig<UpdateTenantRequest, UpdateTenantCommand>()
            .ConstructUsing(src => new UpdateTenantCommand(
                Guid.Parse(src.Id),
                src.Name,
                Domain.ValueObjects.TypeDocument.Create(src.TypeDocument.Code, src.TypeDocument.Name),
                src.NumbreDocument,
                string.IsNullOrEmpty(src.Domain) ? null : new Uri(src.Domain),
                src.Phone,
                src.Email,
                CodeDesignPlus.Net.ValueObjects.Location.Location.Create(
                    CodeDesignPlus.Net.ValueObjects.Location.Country.Create(
                        Guid.Parse(src.Location.Country.Id),
                        src.Location.Country.Name,
                        src.Location.Country.Alpha2,
                        src.Location.Country.Alpha3,
                        (ushort)src.Location.Country.Code,
                        src.Location.Country.PhoneCode,
                        src.Location.Country.Timezone,
                        CodeDesignPlus.Net.ValueObjects.Financial.Currency.Create(
                            Guid.Parse(src.Location.Country.Currency.Id),
                            src.Location.Country.Currency.Name,
                            src.Location.Country.Currency.Code,
                            src.Location.Country.Currency.Symbol,
                            (short)src.Location.Country.Currency.DecimalDigits,
                            (short)src.Location.Country.Currency.NumericCode
                        )
                    ),
                    CodeDesignPlus.Net.ValueObjects.Location.State.Create(Guid.Parse(src.Location.State.Id), src.Location.State.Name, src.Location.State.Code),
                    CodeDesignPlus.Net.ValueObjects.Location.City.Create(Guid.Parse(src.Location.City.Id), src.Location.City.Name, src.Location.City.Timezone),
                    // Localidad y barrio son opcionales: la mayoría de los municipios no tiene (pendings/130).
                    src.Location.Locality == null || string.IsNullOrEmpty(src.Location.Locality.Id)
                        ? null
                        : CodeDesignPlus.Net.ValueObjects.Location.Locality.Create(Guid.Parse(src.Location.Locality.Id), src.Location.Locality.Name),
                    src.Location.Neighborhood == null || string.IsNullOrEmpty(src.Location.Neighborhood.Id)
                        ? null
                        : CodeDesignPlus.Net.ValueObjects.Location.Neighborhood.Create(Guid.Parse(src.Location.Neighborhood.Id), src.Location.Neighborhood.Name),
                    src.Location.Address,
                    src.Location.PostalCode
                ),
                Domain.ValueObjects.License.Create(
                    Guid.Parse(src.License.Id),
                    src.License.Name,
                    InstantPattern.General.Parse(src.License.StartDate).Value,
                    InstantPattern.General.Parse(src.License.EndDate).Value,
                    ToModuleInfo(src.License.Modules),
                    src.License.Metadata.ToDictionary()
                ),
                src.IsActive
            ));

        // The value object calls its id CurrencyId and the message calls it id: by convention the id went out empty, and
        // whoever read the tenant over gRPC could not rebuild its currency (Kappali pendings/744).
        TypeAdapterConfig.GlobalSettings
            .NewConfig<CodeDesignPlus.Net.ValueObjects.Financial.Currency, Currency>()
            .Map(dest => dest.Id, src => src.CurrencyId.ToString());

        TypeAdapterConfig.GlobalSettings
            .NewConfig<TenantDto, GetTenantResponse>()
            .Map(dest => dest.Domain, src => src.Domain != null ? src.Domain.ToString() : string.Empty)
            // RepeatedField<T> y MapField<K,V> no tienen setter, asi que la convencion de Mapster no los llena.
            .AfterMapping((src, dest) =>
            {
                if (src.License is null || dest.License is null)
                    return;

                // Lo mismo que lleva la foto: los atributos y en que periodo vale cada cupo.
                dest.License.Metadata.Clear();

                foreach (var (key, value) in (src.License.Metadata ?? []).Concat(src.QuotaPeriods ?? []))
                    dest.License.Metadata[key] = value;

                if (src.License.Modules is null)
                    return;

                dest.License.Modules.Clear();
                dest.License.Modules.AddRange(src.License.Modules.Select(module => new LicenseModule
                {
                    Id = module.Id.ToString(),
                    Name = module.Name
                }));
            });
    }

    private static List<Domain.ValueObjects.ModuleInfo> ToModuleInfo(Google.Protobuf.Collections.RepeatedField<LicenseModule> modules)
    {
        if (modules is null)
            return [];

        return [.. modules.Select(module => new Domain.ValueObjects.ModuleInfo(Guid.Parse(module.Id), module.Name))];
    }
}