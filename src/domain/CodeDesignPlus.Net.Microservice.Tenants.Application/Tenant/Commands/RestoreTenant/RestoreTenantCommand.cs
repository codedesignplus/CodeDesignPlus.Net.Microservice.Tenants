namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Commands.RestoreTenant;

/// <summary>
/// Restores a deleted tenant before its data is purged.
/// </summary>
/// <param name="Id">The identifier of the tenant. <example>3f6b2c1e-8d4a-4e7b-9a15-6c2d0e9f7b42</example></param>
[DtoGenerator]
public record RestoreTenantCommand(Guid Id) : ICommand;

public class Validator : AbstractValidator<RestoreTenantCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
    }
}
