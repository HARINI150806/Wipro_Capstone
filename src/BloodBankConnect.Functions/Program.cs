using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureServices((context, services) =>
    {
        var gatewayUrl = context.Configuration["GatewayBaseUrl"] ?? "http://localhost:5200/";
        services.AddHttpClient("GatewayClient", client =>
        {
            client.BaseAddress = new Uri(gatewayUrl);
        });
    })
    .Build();

host.Run();
