using lb5_Users;
using lb5_Users.Models;
using lb5_Users.Repository;
using lb5_Users.Service;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Prometheus;
using MessageBroker.Kafka.Lib;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowGateway", policy =>
    {
        policy.WithOrigins("http://api-gateway:8080", "http://localhost:5000")
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

//âñòàâëÿåì íàøè çàâèñèìîñòè
// Add services to the container.
builder.Services.Configure<UsersDatabase>(
    builder.Configuration.GetSection("UUserDatabase"));

builder.Services.AddSingleton<IMongoClient>(sp =>
{
    var settings = sp.GetRequiredService<IOptions<UsersDatabase>>().Value;
    return new MongoClient(settings.ConnectionString);
});

builder.Services.AddSingleton<IMongoDatabase>(sp =>
{
    var client = sp.GetRequiredService<IMongoClient>();
    var settings = sp.GetRequiredService<IOptions<UsersDatabase>>().Value;
    return client.GetDatabase(settings.DatabaseName);
});

builder.Services.AddSingleton<ITodoRepository, TodoRepository>();
builder.Services.AddScoped<ITodoService, TodoService>();

var kafkaHost = builder.Configuration["Kafka:BootstrapServers"] ?? "localhost:9092";
Console.WriteLine($"=== KAFKA HOST: {kafkaHost} ===");
builder.Services.AddSingleton<IMessageBus>(sp => new MessageBus(kafkaHost, "UserService"));
///////оливье
// Ôîíîâûé consumer äëÿ ïîëó÷åíèÿ çàïðîñîâ
builder.Services.AddHostedService<ActivationRequestConsumerService>();
// =========================================
//////give upppp
builder.Services.AddHostedService<MongoMetricsHostedService>();

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Users Service API",
        Version = "v1"
    });

    // Äîáàâëÿåì JWT ïîääåðæêó
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Ââåäèòå òîêåí: Bearer {âàø_òîêåí}"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] { }
        }
    });
});
//using Microsoft.OpenApi.Models;
//ïðàâäà èë íåò?

// äîáàâëåíèå êýøèðîâàíèÿ
builder.Services.AddStackExchangeRedisCache(options => {
    options.Configuration = builder.Configuration["RedisCacheOptions:Configuration"];
    options.InstanceName = builder.Configuration["RedisCacheOptions:InstanceName"];
});
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]))
        };
    });

builder.Services.AddAuthorization();

// changed via GitHub UI
var app = builder.Build();
app.UseCors("AllowGateway");
app.UseHttpMetrics();
app.MapMetrics();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    //app.UseSwagger();
    //app.UseSwaggerUI();
}
app.UseSwagger();
app.UseSwaggerUI();
app.UseAuthentication();
app.UseAuthorization();

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
// demo run $(date)
app.Run();// change for CI/CD demo Thu Dec 17 04:09:25 MSK 2026
