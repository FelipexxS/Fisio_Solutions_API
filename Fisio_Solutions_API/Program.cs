using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using OllamaSharp;
using Fisio_Solutions_API.Data;
using Fisio_Solutions_API.Services;

var builder = WebApplication.CreateBuilder(args);

// Add Database Context (SQLite)
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") 
    ?? "Data Source=fisiosolutions.db";
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

// Add Memory Cache
builder.Services.AddMemoryCache();

// Add Custom Services
builder.Services.AddScoped<IPasswordHasher, PasswordHasher>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IListaExerciciosCaretaker, ListaExerciciosCaretaker>();
// Add Local AI Service (Ollama + Gemma 3 via Microsoft.Extensions.AI / OllamaSharp)
var ollamaEndpoint = builder.Configuration["Ollama:Endpoint"] ?? "http://localhost:11434";
var ollamaModel = builder.Configuration["Ollama:Model"] ?? "gemma3:latest";
builder.Services.AddSingleton<IChatClient>(_ =>
    new OllamaApiClient(new Uri(ollamaEndpoint), ollamaModel));
builder.Services.AddScoped<IAiService, OllamaAiService>();

// Add ExercicioService with GoF Decorator Chain (ExercicioService -> CachedExercicioServiceDecorator -> UserSavedExercicioDecorator)
builder.Services.AddScoped<ExercicioService>();
builder.Services.AddScoped<IExercicioService>(sp =>
{
    IExercicioService service = sp.GetRequiredService<ExercicioService>();
    service = new CachedExercicioServiceDecorator(service, sp.GetRequiredService<IMemoryCache>());
    service = new UserSavedExercicioDecorator(service, sp.GetRequiredService<AppDbContext>());
    return service;
});

// Add JWT Authentication
var jwtSettings = builder.Configuration.GetSection("Jwt");
var jwtKey = jwtSettings["Key"] ?? "FisioSolutionsSecretSuperKey2026SecureJWTKeyForAuth!";
var jwtIssuer = jwtSettings["Issuer"] ?? "FisioSolutionsAPI";
var jwtAudience = jwtSettings["Audience"] ?? "FisioSolutionsFrontend";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false; // Permite desenvolvimento local
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero,
        RoleClaimType = ClaimTypes.Role
    };
});

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Ensure SQLite database is created and seeded
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    DbInitializer.Initialize(dbContext, passwordHasher);
}

// Configure HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowAll");

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

