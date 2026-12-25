# Campus Crew API

A learning project for managing student collaboration projects. This repository currently implements the project-management portion of the backend with ASP.NET Core and SQL Server.

## What it does

- Create, list, view, update, and delete projects.
- Validate incoming project details and return response DTOs.
- Store projects using Entity Framework Core migrations.
- Explore the API with Swagger in the development environment.

New projects currently receive a temporary owner ID and an `OPEN` status. Authentication and team collaboration endpoints are future work in this repository.

## Stack

C# · ASP.NET Core 9 · EF Core 9 · SQL Server · Swagger

## Getting started

Install the .NET 9 SDK, SQL Server, and a compatible EF Core command-line tool.

```sh
git clone https://github.com/Huthaifa-Abdallah/campus-crew-api.git
cd campus-crew-api
dotnet restore
```

Set `ConnectionStrings:DefaultConnection` for your local SQL Server through your environment or development configuration. Avoid committing credentials.

```sh
dotnet ef database update
dotnet run --launch-profile http
```

Open [Swagger UI](http://localhost:5070/swagger). HTTPS is available through the `https` launch profile.

## Endpoints

| Method | Path | Purpose |
| --- | --- | --- |
| GET | `/api/projects` | List projects |
| GET | `/api/projects/{id}` | Get a project |
| POST | `/api/projects` | Create a project |
| PUT | `/api/projects/{id}` | Update a project |
| DELETE | `/api/projects/{id}` | Delete a project |

Example request for `POST /api/projects`:

```json
{
  "projectName": "Campus study group",
  "projectDescription": "A place for students to collaborate.",
  "teamSize": 4
}
```

The create request accepts a project name of 3–100 characters, a description of up to 2,000 characters, and a team size from 2 to 10. A successful creation returns `201 Created`.

## Repository layout

`Controllers/` contains the HTTP endpoints, `DTOs/` defines request and response models, `Models/` contains entities, `Persistence/` contains the EF Core context, and `Migrations/` tracks database schema changes.
