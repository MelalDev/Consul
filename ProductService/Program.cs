using System.Net;
using Consul;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddConsole();

builder.Services.AddSingleton<IConsulClient>(_ =>
    new ConsulClient(c => c.Address = new Uri(builder.Configuration["ServiceDiscovery:ConsulEndpoint"]!)));

var app = builder.Build();
var logger = app.Logger;
var consulClient = app.Services.GetRequiredService<IConsulClient>();


// Register ProductService in Consul
var myUri = new Uri(builder.Configuration["ServiceDiscovery:MyUrl"] ?? "http://localhost:5001");
logger.LogInformation("myUri : {myUri}", myUri);
var registration = new AgentServiceRegistration
{
    ID = $"{builder.Configuration["ServiceDiscovery:ServiceName"]}-{Guid.NewGuid()}",
    Name = builder.Configuration["ServiceDiscovery:ServiceName"],
    Address = myUri.Host,
    Port = myUri.Port,
    Check = new AgentServiceCheck
    {
        HTTP = $"{myUri.Scheme}://{myUri.Host}:{myUri.Port}/health",
        Interval = TimeSpan.FromSeconds(10),
        Timeout = TimeSpan.FromSeconds(5),
        DeregisterCriticalServiceAfter = TimeSpan.FromMinutes(1)
    }
};

logger.LogInformation("Registering service: {ServiceName} at {Address}:{Port}", 
    registration.Name, registration.Address, registration.Port);

app.Lifetime.ApplicationStarted.Register(() =>
    consulClient.Agent.ServiceRegister(registration).Wait());

app.Lifetime.ApplicationStopping.Register(() =>
    consulClient.Agent.ServiceDeregister(registration.ID).Wait());


app.MapGet("/products/{id:int}", (int id) =>
{
    var product = new
    {
        Id = id,
        Name = $"Product-{id}",
        Price = id * 10
    };
    return Results.Ok(product);
});

app.MapGet("/health", () => Results.Ok("Healthy"));
app.Run();