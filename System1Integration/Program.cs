using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;
using System1Integration.Controllers;
using System1Integration.Data;
using System1Integration.Messaging;
using System1Integration.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();

builder.Services.AddHttpClient("Middleware", client =>
{
    client.DefaultRequestHeaders.Add("X-System-Id", "System1");
});

builder.Services.AddDbContext<DataContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));


// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddSingleton<RabbitMqConnection>();
builder.Services.AddHostedService<AdtJsonConsumer>();
builder.Services.AddScoped<PatientIntegrationService>();
builder.Services.AddSingleton<JsonMessageRouter>();
builder.Services.AddScoped<JsonMessageDispatcher>();
builder.Services.AddSingleton<IntegrationConfirmationPublisher>();
builder.Services.AddScoped<OrderIntegrationService>();
builder.Services.AddHostedService<OrmJsonConsumer>();
var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
