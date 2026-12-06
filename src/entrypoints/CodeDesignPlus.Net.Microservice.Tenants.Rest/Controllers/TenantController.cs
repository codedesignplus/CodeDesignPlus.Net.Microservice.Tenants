using System.ComponentModel;
using CodeDesignPlus.Net.Security.Abstractions;
using CodeDesignPlus.Net.Core.Abstractions.Models.Pager;
using CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.DataTransferObjects;

namespace CodeDesignPlus.Net.Microservice.Tenants.Rest.Controllers;

/// <summary>
/// Tenants: the organizations that use the platform, such as residential complexes, with their identity document,
/// contact details, address and license.
/// </summary>
/// <remarks>
/// Every operation needs a token.
/// </remarks>
/// <param name="mediator">Mediator instance for sending commands and queries.</param>
/// <param name="mapper">Mapper instance for mapping between DTOs and commands/queries.</param>
/// <param name="user">User context instance for accessing user information.</param>
[Route("api/[controller]")]
[ApiController]
[Description("Copropiedades")]
public class TenantController(IMediator mediator, IMapper mapper, IUserContext user) : ControllerBase
{
    /// <summary>
    /// Lists the tenants
    /// </summary>
    /// <remarks>
    /// Deleted tenants are not listed. Filter, sort and page with the query parameters. For example, the active
    /// tenants by name: <c>filters=isActive=true&amp;orderBy=name</c>.
    /// </remarks>
    /// <param name="criteria">Filters, order and paging.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A page of tenants.</returns>
    [HttpGet]
    [Description("Consultar las copropiedades")]
    [ProducesResponseType<Pagination<TenantDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenants([FromQuery] C.Criteria criteria, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetAllTenantQuery(criteria), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Lists the deleted tenants
    /// </summary>
    /// <remarks>
    /// The deleted tenants that can still be restored, the ones purged first at the top.
    /// </remarks>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The deleted tenants.</returns>
    [HttpGet("deleted")]
    [Description("Consultar las copropiedades eliminadas")]
    [ProducesResponseType<List<TenantDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDeletedTenants(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetDeletedTenantsQuery(), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Gets a tenant
    /// </summary>
    /// <remarks>
    /// A deleted tenant answers as not found.
    /// </remarks>
    /// <param name="id">The identifier of the tenant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tenant.</returns>
    [HttpGet("{id}")]
    [Description("Consultar una copropiedad por id")]
    [ProducesResponseType<TenantDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetTenantById(Guid id, CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetTenantByIdQuery(id), cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Creates a tenant
    /// </summary>
    /// <remarks>
    /// The client generates the identifier, so the request can be sent again safely after a network failure: a second
    /// request with the same identifier changes nothing. Another tenant cannot have the same document type and number.
    /// </remarks>
    /// <param name="data">The tenant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tenant was created.</returns>
    [HttpPost]
    [Description("Crear una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> CreateTenant([FromBody] CreateTenantDto data, CancellationToken cancellationToken)
    {
        await mediator.Send(mapper.Map<CreateTenantCommand>(data) with { IdUser = user.IdUser }, cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Updates a tenant
    /// </summary>
    /// <remarks>
    /// Send the whole tenant. For the license, send back <c>baseLicense</c> as the tenant returns it, not
    /// <c>license</c>: that one already includes the add-on packages.
    /// </remarks>
    /// <param name="id">The identifier of the tenant.</param>
    /// <param name="data">The new data of the tenant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tenant was updated.</returns>
    [HttpPut("{id}")]
    [Description("Actualizar una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> UpdateTenant(Guid id, [FromBody] UpdateTenantDto data, CancellationToken cancellationToken)
    {
        data.Id = id;

        await mediator.Send(mapper.Map<UpdateTenantCommand>(data), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Deletes a tenant
    /// </summary>
    /// <remarks>
    /// The tenant stops working at once, but its data is kept until the retention period of the deployment ends; until
    /// then it can be restored. The response of the deleted tenants tells when each one is purged.
    /// </remarks>
    /// <param name="id">The identifier of the tenant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tenant was deleted.</returns>
    [HttpDelete("{id}")]
    [Description("Eliminar una copropiedad")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteTenant(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new DeleteTenantCommand(id), cancellationToken);

        return NoContent();
    }

    /// <summary>
    /// Restores a deleted tenant
    /// </summary>
    /// <remarks>
    /// Only before its data is purged. Once purged, the tenant answers as not found.
    /// </remarks>
    /// <param name="id">The identifier of the tenant.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The tenant was restored.</returns>
    [HttpPost("{id}/restore")]
    [Description("Restaurar una copropiedad eliminada")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RestoreTenant(Guid id, CancellationToken cancellationToken)
    {
        await mediator.Send(new RestoreTenantCommand(id), cancellationToken);

        return NoContent();
    }
}