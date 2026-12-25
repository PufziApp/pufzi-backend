using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using Pufzi.Api.Controllers.Messaging;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Pufzi.Api.Swagger;

public sealed class MessagingOperationFilter
    : IOperationFilter
{
    public void Apply(
        OpenApiOperation operation,
        OperationFilterContext context)
    {
        var controllerType =
            context.MethodInfo.DeclaringType;

        if (controllerType is null ||
            !typeof(MessagingControllerBase)
                .IsAssignableFrom(controllerType))
        {
            return;
        }

        operation.Responses ??=
            new OpenApiResponses();

        var errorSchema =
            context.SchemaGenerator.GenerateSchema(
                typeof(ApiErrorResponse),
                context.SchemaRepository);

        var validationSchema =
            context.SchemaGenerator.GenerateSchema(
                typeof(ValidationProblemDetails),
                context.SchemaRepository);

        var problemSchema =
            context.SchemaGenerator.GenerateSchema(
                typeof(ProblemDetails),
                context.SchemaRepository);

        ConfigureErrorResponse(
            operation,
            "400",
            "Date invalide sau operație nepermisă.",
            errorSchema);

        if (operation.Responses["400"]
            is OpenApiResponse badRequestResponse)
        {
            badRequestResponse.Content![
                "application/problem+json"] =
                new OpenApiMediaType
                {
                    Schema = validationSchema
                };
        }

        ConfigureErrorResponse(
            operation,
            "401",
            "Autentificare necesară sau sesiune invalidă. " +
            "Răspunsul poate să nu conțină un body.",
            errorSchema);

        if (operation.Responses.ContainsKey("403"))
        {
            ConfigureErrorResponse(
                operation,
                "403",
                "Acces interzis în contextul solicitat. " +
                "Răspunsul poate să nu conțină un body.",
                errorSchema);
        }

        if (operation.Responses.ContainsKey("404"))
        {
            ConfigureErrorResponse(
                operation,
                "404",
                "Resursa nu există sau nu este accesibilă.",
                errorSchema);
        }

        ConfigureErrorResponse(
            operation,
            "429",
            "Limita de cereri a fost depășită.",
            errorSchema);

        if (operation.Responses["429"]
            is OpenApiResponse rateLimitResponse)
        {
            rateLimitResponse.Headers =
                new Dictionary<string, IOpenApiHeader>
                {
                    ["Retry-After"] = new OpenApiHeader
                    {
                        Description =
                            "Numărul de secunde până la " +
                            "reîncercarea recomandată, dacă este disponibil.",

                        Schema = new OpenApiSchema
                        {
                            Type = JsonSchemaType.Integer,
                            Format = "int32"
                        }
                    }
                };
        }

        ConfigureErrorResponse(
            operation,
            "500",
            "Eroare internă a serverului.",
            errorSchema);

        if (operation.Responses.ContainsKey("413"))
        {
            ConfigureErrorResponse(
                operation,
                "413",
                "Dimensiunea maximă a cererii a fost depășită. " +
                "Răspunsul infrastructurii poate fi fără body.",
                errorSchema);
        }

        if (controllerType ==
            typeof(ChatAttachmentsController))
        {
            ConfigureAttachments(
                operation,
                context,
                errorSchema,
                problemSchema);
        }
    }

    private static void ConfigureAttachments(
        OpenApiOperation operation,
        OperationFilterContext context,
        IOpenApiSchema errorSchema,
        IOpenApiSchema problemSchema)
    {
        if (context.MethodInfo.Name ==
            nameof(ChatAttachmentsController
                .UploadAttachmentAsync))
        {
            operation.RequestBody =
                new OpenApiRequestBody
                {
                    Required = true,

                    Description =
                        "Conținutul binar al fișierului. " +
                        "Dimensiunea maximă este de 20 MiB.",

                    Content =
                        new Dictionary<string, OpenApiMediaType>
                        {
                            ["application/octet-stream"] =
                                CreateBinaryMediaType()
                        }
                };

            ConfigureErrorResponse(
                operation,
                "411",
                "Headerul Content-Length este necesar.",
                errorSchema);

            ConfigureErrorResponse(
                operation,
                "415",
                "Tipul de conținut nu este acceptat.",
                errorSchema);

            if (operation.Responses!["415"]
                is OpenApiResponse unsupportedMediaResponse)
            {
                unsupportedMediaResponse.Content![
                    "application/problem+json"] =
                    new OpenApiMediaType
                    {
                        Schema = problemSchema
                    };
            }
        }

        if (context.MethodInfo.Name ==
            nameof(ChatAttachmentsController
                .DownloadAttachmentAsync))
        {
            operation.Responses!["200"] =
                new OpenApiResponse
                {
                    Description =
                        "Conținutul binar al atașamentului privat.",

                    Content =
                        new Dictionary<string, OpenApiMediaType>
                        {
                            ["image/jpeg"] =
                                CreateBinaryMediaType(),

                            ["image/png"] =
                                CreateBinaryMediaType(),

                            ["image/webp"] =
                                CreateBinaryMediaType(),

                            ["image/heic"] =
                                CreateBinaryMediaType(),

                            ["application/pdf"] =
                                CreateBinaryMediaType(),

                            ["application/vnd.openxmlformats-officedocument.wordprocessingml.document"] =
                                CreateBinaryMediaType(),

                            ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"] =
                                CreateBinaryMediaType()
                        },

                    Headers =
                        new Dictionary<string, IOpenApiHeader>
                        {
                            ["Content-Disposition"] =
                                new OpenApiHeader
                                {
                                    Description =
                                        "Numele fișierului descărcat.",

                                    Schema = new OpenApiSchema
                                    {
                                        Type = JsonSchemaType.String
                                    }
                                }
                        }
                };
        }
    }

    private static OpenApiMediaType
        CreateBinaryMediaType()
    {
        return new OpenApiMediaType
        {
            Schema = new OpenApiSchema
            {
                Type = JsonSchemaType.String,
                Format = "binary"
            }
        };
    }

    private static void ConfigureErrorResponse(
        OpenApiOperation operation,
        string statusCode,
        string description,
        IOpenApiSchema schema)
    {
        operation.Responses![statusCode] =
            new OpenApiResponse
            {
                Description = description,

                Content =
                    new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/json"] =
                            new OpenApiMediaType
                            {
                                Schema = schema
                            }
                    }
            };
    }
}