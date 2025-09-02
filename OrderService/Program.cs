using System.Net;
using Consul;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(Microsoft.Extensions.Logging.LogLevel.Information);

builder.Services.AddSingleton<IConsulClient>(_ =>
    new ConsulClient(c => c.Address = new Uri(builder.Configuration["ServiceDiscovery:ConsulEndpoint"]!)));

builder.Services.AddHttpClient();

var app = builder.Build();
//var logger = app.Logger;
var logger = app.Services.GetRequiredService<ILogger<Program>>();
var consulClient = app.Services.GetRequiredService<IConsulClient>();

// Register OrderService in Consul
var myUri = new Uri(builder.Configuration["ServiceDiscovery:MyUrl"] ?? "http://localhost:5002");
logger.LogInformation("my URI : {myUri}", myUri);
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

// API Endpoint
app.MapGet("/orders/{id:int}", async (int id, IHttpClientFactory httpFactory) =>
{
    // Discover ProductService
    var query = await consulClient.Health.Service("ProductService", "", true);
    var productServices = query.Response.Select(s => s.Service).ToList();

    if (!productServices.Any())
        return Results.Problem("Product service not available");

    // Random load-balancing
    var random = new Random();
    var productService = productServices[random.Next(productServices.Count)];

    var http = httpFactory.CreateClient();

    var destinationAddress = $"http://{productService.Address}:{productService.Port}/products/{id}";
    logger.LogInformation("invoking : {destinationAddress}",destinationAddress);
    var product = await http.GetStringAsync(destinationAddress);

    return Results.Ok(new
    {
        OrderId = id,
        Product = product,
        Status = "Created"
    });
});

app.MapGet("/health", () => Results.Ok("Healthy"));

app.Run();
