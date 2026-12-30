using BeRich.Api.Common.Commands;
using BeRich.Application;
using BeRich.Infrastructure;

if (CommandLine.IsCommand(args))
{
    return await CommandLine.RunAsync(args);
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

await app.RunAsync();

return 0;
