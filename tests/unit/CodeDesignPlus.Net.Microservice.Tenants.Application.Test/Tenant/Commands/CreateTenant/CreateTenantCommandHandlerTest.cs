using System;
using System.Threading;
using System.Threading.Tasks;
using CodeDesignPlus.Net.Microservice.Tenants.Application.Tenant.Commands.CreateTenant;
using CodeDesignPlus.Net.Microservice.Tenants.Application.Test.Helpers;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.DomainEvents;
using CodeDesignPlus.Net.Microservice.Tenants.Domain.ValueObjects;
using Moq;
using Xunit;

namespace CodeDesignPlus.Net.Microservice.Tenants.Application.Test.Tenant.Commands.CreateTenant;

public class CreateTenantCommandHandlerTest
{
    private readonly Mock<ITenantRepository> repositoryMock;
    private readonly Mock<IPubSub> pubSubMock;
    private readonly Mock<ITenantSnapshotPublisher> snapshotPublisherMock;
    private readonly CreateTenantCommandHandler handler;

    public CreateTenantCommandHandlerTest()
    {
        repositoryMock = new Mock<ITenantRepository>();
        pubSubMock = new Mock<IPubSub>();
        snapshotPublisherMock = new Mock<ITenantSnapshotPublisher>();
        handler = new CreateTenantCommandHandler(repositoryMock.Object, pubSubMock.Object, snapshotPublisherMock.Object, Microsoft.Extensions.Options.Options.Create(new Application.Options.TenantDocumentOptions()));
    }

    [Fact]
    public async Task Handle_RequestIsNull_ThrowsCodeDesignPlusException()
    {
        // Arrange
        CreateTenantCommand request = null!;
        var cancellationToken = CancellationToken.None;

        // Act & Assert
        var exception = await Assert.ThrowsAsync<CodeDesignPlusException>(async () => await handler.Handle(request, cancellationToken));

        Assert.Equal(Errors.InvalidRequest.GetMessage(), exception.Message);
        Assert.Equal(Errors.InvalidRequest.GetCode(), exception.Code);
        Assert.Equal(Layer.Application, exception.Layer);
    }

    [Fact]
    public async Task Handle_TenantAlreadyExists_IsTheRetryAndDoesNotCreateItAgain()
    {
        // Arrange
        var request = new CreateTenantCommand(Guid.NewGuid(), "Test Tenant", Utils.TypeDocument, "123456789", new Uri("http://test.com"), "1236456", "fake@fake.com", Utils.Location, Utils.License, Guid.NewGuid(), true);

        var cancellationToken = CancellationToken.None;

        repositoryMock
            .Setup(r => r.ExistsAsync<TenantAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act: el mismo id es el reintento del mismo formulario (pendings/589, regla 66), no un error.
        await handler.Handle(request, cancellationToken);

        // Assert
        repositoryMock.Verify(x => x.CreateIfAbsentAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ValidRequest_CreatesTenantAndPublishesEvents()
    {
        // Arrange
        var request = new CreateTenantCommand(Guid.NewGuid(), "Test Tenant", Utils.TypeDocument, "123456789", new Uri("http://test.com"), "1236456", "fake@fake.com", Utils.Location, Utils.License, Guid.NewGuid(), true);
        var cancellationToken = CancellationToken.None;

        repositoryMock
            .Setup(r => r.ExistsAsync<TenantAggregate>(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        repositoryMock.Setup(r => r.CreateIfAbsentAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        // Act
        await handler.Handle(request, cancellationToken);

        // Assert
        repositoryMock.Verify(r => r.CreateIfAbsentAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        snapshotPublisherMock.Verify(p => p.PublishAsync(It.IsAny<TenantAggregate>(), It.IsAny<CancellationToken>()), Times.Once);
        pubSubMock.Verify(p => p.PublishAsync(It.IsAny<List<TenantCreatedDomainEvent>>(), It.IsAny<CancellationToken>()), Times.AtMostOnce);
    }
}
