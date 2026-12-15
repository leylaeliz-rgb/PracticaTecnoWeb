using Microsoft.AspNetCore.HttpOverrides;
using BackofficeApi.Configuracion;
using IPNetwork = System.Net.IPNetwork;
using BackofficeApi.Data;
using BackofficeApi.Services;
using BackofficeApi.Models;
using BackofficeApi.Middleware;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((contexto, configuracion) => configuracion
    .ReadFrom.Configuration(contexto.Configuration)
    .Enrich.FromLogContext());

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Falta la cadena de conexión DefaultConnection");

// Versión del servidor MySQL: se configura en "MySql:Version" (debe coincidir con la que tengan instalada)
var versionMySql = Version.Parse(builder.Configuration["MySql:Version"] ?? "8.4.0");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(
        connectionString,
        new MySqlServerVersion(versionMySql),
        mySqlOptions => mySqlOptions.EnableRetryOnFailure()));

builder.Services.AddControllers();
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        var components = document.Components ??= new OpenApiComponents();
        var securitySchemes = components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        securitySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Ingrese el token JWT. No incluya el prefijo Bearer."
        };

        return Task.CompletedTask;
    });
});
builder.Services.AddScoped<ICategoriaService, CategoriaService>();
builder.Services.AddScoped<IProductoService, ProductoService>();
builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<IUsuarioService, UsuarioService>();
builder.Services.AddSingleton<ICifradoService, CifradoService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
    {
        var cliente = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

        return RateLimitPartition.GetFixedWindowLimiter(cliente, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });

    options.AddPolicy("login", contexto =>
    {
        var cliente = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

        return RateLimitPartition.GetFixedWindowLimiter(cliente, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
    options.AddPolicy("Escritura", contexto =>
    {
        var cliente = contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocido";
        return RateLimitPartition.GetFixedWindowLimiter(cliente, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

builder.Services.AddSingleton<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();

var jwtSeccion = builder.Configuration.GetSection(JwtOpciones.Seccion);
builder.Services.Configure<JwtOpciones>(jwtSeccion);
var jwtOpciones = jwtSeccion.Get<JwtOpciones>() ?? new JwtOpciones();
var jwtClave = jwtOpciones.ObtenerBytesClave(); // falla al arrancar si la clave no es válida

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOpciones.Emisor,
            ValidateAudience = true,
            ValidAudience = jwtOpciones.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtClave),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = "role",
            NameClaimType = "name"
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorGlobalExcepciones>();

builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Solo se confía en X-Forwarded-For si la petición viene de un proxy en estas redes.
    // Por defecto solo el loopback: así nadie puede falsificar su IP para saltarse el rate limit.
    // Detrás de un proxy real (Nginx, nube) se configura, p. ej.: ProxyConfiable__Redes__0=10.0.0.0/8
    var redes = builder.Configuration.GetSection("ProxyConfiable:Redes").Get<string[]>() ?? [];
    foreach (var red in redes)
    {
        opciones.KnownIPNetworks.Add(IPNetwork.Parse(red));
    }
});

builder.Services.AddHealthChecks();

var origenesPermitidos = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? [];
builder.Services.AddCors(opciones =>
{
    opciones.AddPolicy("Backoffice", politica => politica
        .WithOrigins(origenesPermitidos)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

// Aplica migraciones pendientes y crea el primer administrador si la tabla de usuarios está vacía
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    if (!await db.Usuarios.AnyAsync())
    {
        var adminEmail = app.Configuration["Admin:Email"];
        var adminPassword = app.Configuration["Admin:Password"];

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
            var admin = new Usuario
            {
                Nombre = "Administrador",
                Email = adminEmail.Trim().ToLowerInvariant(),
                Rol = "Administrador"
            };
            admin.PasswordHash = hasher.HashPassword(admin, adminPassword);
            db.Usuarios.Add(admin);
            await db.SaveChangesAsync();
            app.Logger.LogInformation("Se creó el usuario administrador inicial");
        }
        else
        {
            app.Logger.LogWarning("No hay usuarios y faltan Admin:Email / Admin:Password para crear el primer administrador");
        }
    }
}

app.UseForwardedHeaders();
app.UseMiddleware<ContextoPeticionMiddleware>();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "v1");
        options.EnablePersistAuthorization();
    });
}

// En el contenedor solo hay HTTP (el HTTPS lo pone el proxy); redirigimos solo si hay puerto HTTPS configurado
if (app.Environment.IsDevelopment() || !string.IsNullOrEmpty(app.Configuration["https_port"]))
{
    app.UseHttpsRedirection();
}
app.UseCors("Backoffice");
app.UseRateLimiter();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").DisableRateLimiting(); // Para tener un endpoint de healthcheck que no esté limitado por rate limiting, para que los servicios de monitoreo puedan usarlo sin problemas.

// TEMPORAL: muestra qué IP ve la API. Solo en Development; bórralo al terminar la clase.
if (app.Environment.IsDevelopment())
{
    app.MapGet("/diagnostico/ip", (HttpContext ctx) => Results.Ok(new
    {
        ipVista = ctx.Connection.RemoteIpAddress?.ToString(),
        esquema = ctx.Request.Scheme,
        xForwardedFor = ctx.Request.Headers["X-Forwarded-For"].ToString(),
        xOriginalFor = ctx.Request.Headers["X-Original-For"].ToString()
    }));
}

app.Run();
