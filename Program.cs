using CampusCrew.Persistence;
using Microsoft.EntityFrameworkCore;

// Create the application's configuration, logging, and dependency injection container.
var builder = WebApplication.CreateBuilder(args);

// Register MVC controllers so HTTP requests can be handled by classes like ProjectsController.
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
// These two registrations make the API discoverable and interactive through Swagger in development.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Read the named connection string from appsettings.json (or an environment-specific override).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// Register the database context with SQL Server. ASP.NET Core creates it when a controller needs it.
builder.Services.AddDbContext<CampusCrewDbContext>(options => options.UseSqlServer(connectionString));

// Finish configuring services and create the HTTP request pipeline.
var app = builder.Build();

// Log unexpected failures on the server and return a generic error to the client.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    // Swagger is enabled only during development, so you can explore API endpoints in a browser.
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Redirect plain HTTP requests to HTTPS when HTTPS is configured.
app.UseHttpsRedirection();

// Add the authorization middleware. Endpoints still need authorization policies or attributes to require login.
app.UseAuthorization();

// Connect controller routes (for example, /api/projects) to the request pipeline.
app.MapControllers();

// Start listening for incoming HTTP requests.
app.Run();

