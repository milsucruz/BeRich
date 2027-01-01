using BeRich.Api.Common.Auth;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

namespace BeRich.Api.Common.Documentation;

/// <summary>
/// B19: the OpenAPI document, generated from the endpoints and served only in the local environment.
/// What the session, CSRF and idempotency rules ask of a request is read from the endpoint metadata,
/// so a new endpoint is described without extra work.
/// </summary>
public static class ApiDocument
{
    private const string _sessionScheme = "session";

    public static IServiceCollection AddApiDocument(this IServiceCollection services)
    {
        return services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes[_sessionScheme] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Cookie,
                    Name = Session.CookieName,
                };
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                IList<object> metadata = context.Description.ActionDescriptor.EndpointMetadata;

                if (metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any())
                {
                    operation.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(_sessionScheme, context.Document)] = [] }];
                }

                if (metadata.OfType<CsrfValidation.Protected>().Any() && CsrfValidation.ChangesData(context.Description.HttpMethod!))
                {
                    AddRequiredHeader(operation, CsrfValidation.HeaderName, format: null);
                }

                if (metadata.OfType<Idempotency.Idempotency.Required>().Any())
                {
                    AddRequiredHeader(operation, Idempotency.Idempotency.HeaderName, format: "uuid");
                }

                return Task.CompletedTask;
            });
            options.AddSchemaTransformer((schema, context, _) =>
            {
                // B15: the two fields every error adds to the standard ones.
                if (context.JsonTypeInfo.Type == typeof(ProblemDetails))
                {
                    schema.Properties ??= new Dictionary<string, IOpenApiSchema>();
                    schema.Properties["code"] = new OpenApiSchema { Type = JsonSchemaType.String };
                    schema.Properties["traceId"] = new OpenApiSchema { Type = JsonSchemaType.String };
                }

                return Task.CompletedTask;
            });
        });
    }

    private static void AddRequiredHeader(OpenApiOperation operation, string name, string? format)
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = name,
            In = ParameterLocation.Header,
            Required = true,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = format },
        });
    }
}
