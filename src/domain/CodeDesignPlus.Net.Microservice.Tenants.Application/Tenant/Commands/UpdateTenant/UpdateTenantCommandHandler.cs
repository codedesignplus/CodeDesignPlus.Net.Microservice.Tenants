namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Commands.UpdateTenant;

public class UpdateTenantCommandHandler(ITenantRepository repository, IUserContext user, IPubSub pubsub, ITenantSnapshotPublisher snapshotPublisher, IOptions<TenantDocumentOptions> documentOptions) : ICommandHandler<UpdateTenantCommand>
{
    public async ValueTask<Unit> Handle(UpdateTenantCommand request, CancellationToken cancellationToken)
    {
        ApplicationGuard.IsNull(request, Errors.InvalidRequest);

        var tenant = await repository.FindAsync<TenantAggregate>(request.Id, cancellationToken);

        ApplicationGuard.IsNull(tenant, Errors.TenantNotFound);

        tenant.Update(request.Name, request.TypeDocument, request.NumberDocument, request.Domain, request.Phone, request.Email, request.IsActive, user.IdUser, documentOptions.Value.ToRules());
        tenant.UpdateLocation(request.Location, user.IdUser);
        tenant.UpdateLicense(request.License, user.IdUser);

        await repository.UpdateAsync(tenant, cancellationToken);

        await snapshotPublisher.PublishAsync(tenant, cancellationToken);

        await pubsub.PublishAsync(tenant.GetAndClearEvents(), cancellationToken);

        return Unit.Value;
    }
}