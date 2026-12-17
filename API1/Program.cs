using API1.Configuration;
using API1.Context;
using API1.Filters;
using API1.Helpers;
using API1.Hubs;
using API1.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// 1. Configuración de Logging
builder.Services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddConsole();
    logging.AddDebug();
});

// 2. Controladores con Filtro Global de Excepciones
builder.Services.AddControllers(options =>
{
    options.Filters.Add<GlobalExceptionFilter>();
});

// 2.1 Configuración de CORS (Permite localhost, monsterasp.net y runasp.net)
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
        {
            if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
            {
                return uri.Host == "localhost" ||
                       uri.Host.EndsWith(".monsterasp.net", StringComparison.OrdinalIgnoreCase) ||
                       uri.Host.EndsWith(".runasp.net", StringComparison.OrdinalIgnoreCase) ||
                       uri.Host.EndsWith(".tryasp.net", StringComparison.OrdinalIgnoreCase) ||
                       uri.Host.EndsWith(".dosap.net", StringComparison.OrdinalIgnoreCase) ||
                       uri.Host.EndsWith(".flyasp.net", StringComparison.OrdinalIgnoreCase);
            }
            return false;
        })
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

// 3. Base de Datos con Entity Framework Core (SQL Server en MonsterASP)
var connectionString = configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("No se encontró la cadena de conexión 'Default' en la configuración.");

builder.Services.AddDbContext<NotasDbContext>(options =>
    options.UseSqlServer(connectionString));

// 3.1 Caché en memoria, SignalR y WebAuthn / Fido2 (Huella digital PWA)
builder.Services.AddMemoryCache();
builder.Services.AddSignalR();
builder.Services.AddFido2(options =>
{
    options.ServerDomain = configuration["Fido2:ServerDomain"] ?? "localhost";
    options.ServerName = configuration["Fido2:ServerName"] ?? "Mis Notas";
    options.Origins = configuration.GetSection("Fido2:Origins").Get<HashSet<string>>()
        ?? new HashSet<string> { "https://localhost:7140", "http://localhost:5140" };
});

// 4. Autenticación y Autorización JWT Estándar
var jwtKey = configuration["Jwt:Key"] ?? "TuSuperClaveSecretaDeDesarrolloParaProyectosPersonales123456!";
var jwtIssuer = configuration["Jwt:Issuer"] ?? "ApiNota";
var jwtAudience = configuration["Jwt:Audience"] ?? "ApiNota";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/notas"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization();

// 5. Monitoreo y Health Checks
builder.Services.AddHealthChecks();

// 6. Application Insights Opcional
var appInsightsConnectionString = configuration["ApplicationInsights:ConnectionString"];
bool enableInsights = !string.IsNullOrWhiteSpace(appInsightsConnectionString)
                      && appInsightsConnectionString != "YOUR_CONNECTION_STRING_HERE";

if (enableInsights)
{
    builder.Services.AddApplicationInsightsTelemetry();
    builder.Services.AddTransient<TelemetryDelegatingHandler>();
    builder.Services.ConfigureHttpClientDefaults(b => b.AddHttpMessageHandler<TelemetryDelegatingHandler>());
}

// 7. Registro Automático de Capa de Reglas de Negocio (RN)
builder.Services.AddConfRN();

// 8. AutoMapper
builder.Services.AddAutoMapper(cfg => { }, typeof(Program));

// 9. Documentación OpenAPI y Scalar (con soporte para Bearer JWT en la interfaz)
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        var bearerScheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Ingrese su Token JWT"
        };

        document.Components.SecuritySchemes["Bearer"] = bearerScheme;

        document.Security ??= new List<OpenApiSecurityRequirement>();
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
        });

        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Pipeline HTTP
app.MapOpenApi();
app.MapScalarApiReference(options =>
{
    options.Layout = ScalarLayout.Classic;
    options.Title = "ApiNota · Documentación";
    options.PersistentAuthentication = true;
    options.Theme = ScalarTheme.Kepler;
    options.HideModels = true;
    options.DefaultHttpClient = new KeyValuePair<ScalarTarget, ScalarClient>(
        ScalarTarget.CSharp,
        ScalarClient.HttpClient
    );
    options.DarkMode = true;
    options.ShowSidebar = true;
});

app.MapGet("/", () => Results.Ok(new
{
    app = "ApiNota",
    status = "Online",
    environment = app.Environment.EnvironmentName,
    health = "/health",
    docs = "/scalar/v1",
    version = configuration["App:Version"] ?? "v1.0.0"
}));

app.UseHttpsRedirection();

app.UseCors("AllowFrontend");

if (enableInsights)
{
    app.UseMiddleware<TelemetryMiddleware>();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotasHub>("/hubs/notas");
app.MapHealthChecks("/health");

app.Run();
