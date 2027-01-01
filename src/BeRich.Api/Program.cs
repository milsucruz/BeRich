using BeRich.Api.Common.Auth;
using BeRich.Api.Common.Commands;
using BeRich.Api.Common.Documentation;
using BeRich.Api.Common.Endpoints;
using BeRich.Api.Common.Errors;
using BeRich.Api.Common.Health;
using BeRich.Api.Common.Idempotency;
using BeRich.Api.Common.Logging;
using BeRich.Application;
using BeRich.Infrastructure;

using Microsoft.AspNetCore.Identity;

if (CommandLine.IsCommand(args))
{
    return await CommandLine.RunAsync(args, CommandConsole.System());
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
// B15: in Development, a body that cannot be read would be thrown and answered as unexpected (500).
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddDatabaseHealth();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddUserIdentity().AddSignInManager();
builder.Services.AddSessionCookie();
builder.Services.AddCsrfValidation();
builder.Services.AddSignInRateLimit();
builder.Services.AddApiDocument();

var app = builder.Build();

app.UseRequestLogging();
app.UseErrorHandling();
app.UseRouting();
app.UseRouteTemplateCapture();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseIdempotencyBuffering();

app.MapDatabaseHealth();

// B19: /openapi/v1.json and its page at /swagger, only in the local environment.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "BeRich v1"));
}

// Everything under /api/v1 requires a session and, when it changes data, a CSRF token.
RouteGroupBuilder api = app.MapGroup("/api/v1").RequireAuthorization().RequireCsrfToken();
api.MapAuthEndpoints();
foreach (IEndpointModule module in app.Services.GetServices<IEndpointModule>())
{
    module.Map(api);
}

await app.RunAsync();

return 0;
