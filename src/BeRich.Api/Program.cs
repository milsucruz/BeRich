using BeRich.Api.Common.Commands;
using BeRich.Api.Common.Errors;
using BeRich.Api.Common.Health;
using BeRich.Api.Common.Logging;
using BeRich.Application;
using BeRich.Infrastructure;

if (CommandLine.IsCommand(args))
{
    return await CommandLine.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

// One JSON object per line (B18).
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.UseUtcTimestamp = true;
    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
});

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddErrorHandling();
builder.Services.AddDatabaseHealth();

var app = builder.Build();

app.UseRequestLogging();
app.UseErrorHandling();
app.UseRouting();
app.UseRouteTemplateCapture();

app.MapDatabaseHealth();

await app.RunAsync();

return 0;
