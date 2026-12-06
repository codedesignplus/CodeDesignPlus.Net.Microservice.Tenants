namespace CodeDesignPlus.Net.Microservice.Tenants.AsyncWorker.Test.Helpers;

/// <summary>
/// Levanta el worker de ms-tenants contra el Mongo y el RabbitMQ del fixture.
/// </summary>
public abstract class ConsumerServerBase : ServerBase<Program>, IClassFixture<Server<Program>>
{
    protected ConsumerServerBase(Server<Program> server) : base(server)
    {
        server.InMemoryCollection = (x) =>
        {
            x.Add("Vault:Enable", "false");
            x.Add("Vault:Address", "http://localhost:8200");
            x.Add("Vault:Token", "root");
            x.Add("Solution", "CodeDesignPlus");
            x.Add("AppName", "my-test");
            x.Add("RabbitMQ:UserName", "guest");
            x.Add("RabbitMQ:Password", "guest");
            x.Add("Security:ValidAudiences:0", Guid.NewGuid().ToString());
            x.Add("Security:ValidIssuer", "https://login.microsoftonline.com/00000000-0000-0000-0000-000000000000/v2.0");
            x.Add("ServiceBus:Enable", "false");
            x.Add("RabbitMQ:Enable", "true");
            x.Add("RabbitMQ:MaxRetry", "10");
            x.Add("RabbitMQ:RetryInterval", "5000");
        };
    }

    /// <summary>
    /// Espera a que cada handler del worker tenga su cola: un evento publicado antes se pierde.
    /// </summary>
    protected async Task WaitForSubscriptionsAsync()
    {
        var tracker = this.Services.GetRequiredService<ISubscriptionTracker>();
        var deadline = DateTime.UtcNow.AddSeconds(60);

        while (!tracker.AllReady && DateTime.UtcNow < deadline)
            await Task.Delay(TimeSpan.FromMilliseconds(250));

        Assert.True(tracker.AllReady, $"Only {tracker.ReadyCount} of {tracker.ExpectedCount} event handlers subscribed. Failed: {string.Join(", ", tracker.FailedHandlers)}.");
    }

    /// <summary>
    /// Repite la condición hasta que se cumple o se acaba el tiempo.
    /// </summary>
    protected static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (DateTime.UtcNow < deadline)
        {
            if (await condition())
                return true;

            await Task.Delay(TimeSpan.FromMilliseconds(500));
        }

        return await condition();
    }
}
