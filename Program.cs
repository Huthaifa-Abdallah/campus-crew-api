using System.Text.Json.Serialization;
using CampusCrew.Persistence;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Use readable enum names in JSON and reject numeric values outside the published contract.
builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "CampusCrew development API",
    Version = "v1",
    Description = "Unauthenticated learning API. IDs are development inputs. Anyone with access can read, change or delete data. Use fictional profiles locally."
}));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<CampusCrewDbContext>(options => options.UseSqlServer(connectionString));

var app = builder.Build();

// The middleware logs failures. Never send SQL messages or stack traces to API clients.
// Two simultaneous writes can pass the same pre-check before a constraint rejects one.
app.UseExceptionHandler(handler => handler.Run(async context =>
{
    var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
    var conflict = error is DbUpdateConcurrencyException ||
        error?.GetBaseException() is SqlException { Number: 2601 or 2627 or 547 or 1205 };

    var problem = conflict
        ? Results.Problem(statusCode: 409, title: "Data conflict. Refresh the affected records and retry.")
        : Results.Problem(statusCode: 500, title: "An unexpected server error occurred.");
    await problem.ExecuteAsync(context);
}));

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();
