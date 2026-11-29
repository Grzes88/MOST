using Most.Application;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication(builder.Configuration["MediatR:LicenseKey"]);

var app = builder.Build();

await app.RunAsync();
