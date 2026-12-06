namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Commands.DeleteTenant;

/// <summary>
/// Deletes a tenant. It stops working at once, and its data is purged when the retention period ends.
/// </summary>
/// <param name="Id">The identifier of the tenant. <example>3f6b2c1e-8d4a-4e7b-9a15-6c2d0e9f7b42</example></param>
[DtoGenerator]
public record DeleteTenantCommand(Guid Id) : ICommand;

public class Validator : AbstractValidator<DeleteTenantCommand>
{
    public Validator()
    {
        RuleFor(x => x.Id).NotEmpty().NotNull();
    }
}
