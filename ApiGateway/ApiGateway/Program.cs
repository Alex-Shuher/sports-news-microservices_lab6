using ApiGateway;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using System.Text;

const string TOKENJWT = "Bearer";

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(TOKENJWT, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "sports_news",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "sports_news",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"] ?? "lab-secret-key-32-chars-long-for-jwt-2024"))
        };
    });
builder.Services.AddLogging(logging =>
{
    logging.AddConsole();
    logging.AddDebug();
});

builder.Services.AddTransient<AuthHeaderHandler>();
builder.Services.AddOcelot()
    .AddDelegatingHandler<AuthHeaderHandler>(true);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "API Gateway - Sports News",
        Version = "v1",
        Description = "Единая точка входа для микросервисов"
    });

    c.AddSecurityDefinition(TOKENJWT, new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = TOKENJWT,
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Введите токен: Bearer {ваш_токен}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = TOKENJWT
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "API Gateway v1");
    c.RoutePrefix = "swagger";

    // Добавляем Swagger сервисов через Gateway
    c.SwaggerEndpoint("/auth/swagger/v1/swagger.json", "🔐 Auth Service");
    c.SwaggerEndpoint("/news/swagger/v1/swagger.json", "📰 SportNews Service");
    c.SwaggerEndpoint("/users/swagger/v1/swagger.json", "👥 Users Service");

    // Настройка для сохранения токена между вкладками
    c.OAuthClientId("swagger");
    c.OAuthAppName("API Gateway");
});

app.MapGet("/", () => Results.Redirect("/swagger"));

await app.UseOcelot();

await app.RunAsync();