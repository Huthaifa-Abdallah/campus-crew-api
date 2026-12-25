# CampusCrew backend | Developer guide

CampusCrew lets students publish project ideas, search by skill, join a team and track shared work. The backend is one ASP.NET Core 9 project using EF Core and SQL Server. Run it locally and use fictional data. All routes are open, including profile reads, owner decisions and deletes. A supplied student ID selects a row. It proves nothing about the caller.

## Run the API

Open **Desktop → Campus Crew → Backend → CampusCrew** in Visual Studio. Run the **http** profile and open [Swagger UI](http://localhost:5070/swagger). The terminal equivalent, from that folder, is

```powershell
dotnet run --launch-profile http
```

The HTTPS profile uses [port 7025](https://localhost:7025/swagger). Swagger is enabled in Development. Download the current contract at [swagger/v1/swagger.json](http://localhost:5070/swagger/v1/swagger.json). The local development database already has the three migrations. For another development installation, check the configured SQL Server and database first, then run the following from the project directory.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet ef migrations list
dotnet ef database update
```

## Start with one request

Set breakpoints in `ProjectsController.CreateProject` at `db.Projects.Add(project)` and just after `SaveChangesAsync`. In Swagger, select **POST /api/projects → Try it out** and use the example in the walkthrough below.

1. ASP.NET Core reads JSON into `CreateProjectDTO`. Its title setter trims padding. Data Annotations validate the result. With `[ApiController]`, invalid data can return 400 before your first breakpoint.
2. Constructor injection gives the controller the request's `CampusCrewDbContext`. The action checks the owner and constructs a project with a new team and owner membership.
3. `Add` marks the related objects Added. Inspect `db.ChangeTracker.DebugView.LongView`. The database insert happens on save. EF propagates generated IDs through the relationships and commits the three inserts together.
4. The mapping extension selects public fields. `CreatedAtAction` sends 201 with a Location header for GET by ID. The response contains both `id` and `teamId`. They identify different tables.
5. Compare that with GET. `AsNoTracking` avoids storing read-only entities for updates. An SQL projection into scalar DTO fields also avoids tracking entity instances. PUT loads tracked rows and assigns only editable properties. EF detects changed properties at save time.

## Project layout

```text
CampusCrew/
  CampusCrew.sln, CampusCrew.csproj, CampusCrew.http, README.md
  Program.cs, appsettings.json, appsettings.Development.json
  Controllers/
    StudentsController.cs, SkillsController.cs, ProjectsController.cs
    TeamsController.cs, TeamRequestsController.cs, TasksController.cs
  DTOs/
    StudentDtos.cs, SkillDtos.cs, ProjectDtos.cs, PagedResultDto.cs
    CreateProjectDTO.cs, UpdateProjectDto.cs, ProjectResponseDto.cs
    ToProjectResponseDTO.cs, TeamDtos.cs, TeamRequestDtos.cs, TaskDtos.cs
  Models/
    Student.cs, Skill.cs, StudentSkill.cs, Project.cs, ProjectSkill.cs
    Team.cs, TeamMember.cs, TeamRequest.cs, TeamTask.cs, Enums.cs
  Persistence/CampusCrewDbContext.cs
  Migrations/
    InitialCreate, ExpandProjectTextLengths, AddCampusCollaboration
    Designer files and CampusCrewDbContextModelSnapshot.cs
  Properties/launchSettings.json
```

Each controller contains its application logic and uses the context directly. The student and project skill PUTs reconcile existing links so unchanged rows keep their original creation dates. `Team.WithOwner` and `Team.EnrollmentConflict` share the same team rules across endpoints. `LockTeamAsync` is specific to SQL Server.

## How the tables fit together

```mermaid
erDiagram
    Student ||--o{ Project : owns
    Student ||--o{ StudentSkill : has
    Skill ||--o{ StudentSkill : describes
    Project ||--o{ ProjectSkill : lists
    Skill ||--o{ ProjectSkill : describes
    Project ||--o| Team : forms
    Team ||--o{ TeamMember : contains
    Student ||--o{ TeamMember : joins
    Team ||--o{ TeamRequest : receives
    Student ||--o{ TeamRequest : applies
    Team ||--o{ TeamTask : manages
    Student o|--o{ TeamTask : assigned
    TeamMember o|--o{ TeamTask : qualifies
```

| Entity | Keys and responsibilities |
|---|---|
| Student | Integer ID. Unique case-insensitive email. Required full name. University, major and bio are optional. |
| Skill | Integer ID and unique case-insensitive name. Catalog entries are shared. |
| StudentSkill | Composite key (StudentId, SkillId). Holds optional proficiency text and date added. |
| Project | Integer ID and required student owner. Title 3–100 after trimming, description up to 2,000, team size 2–10. Picture URL is optional. |
| ProjectSkill | Composite key (ProjectId, SkillId). Category is Recommended or NiceToHave. Changing category edits the existing link. |
| Team | Integer ID and unique project ID. Publishing creates the team. A project can temporarily have no team after team deletion. |
| TeamMember | Composite key (TeamId, StudentId). A filtered unique index allows at most one Owner per team. The creation code supplies that owner. |
| TeamRequest | Integer ID. Filtered unique index permits one Pending or Accepted row per team/student pair. Rejected rows can coexist. A check constraint ties ReviewedAt to the decision. |
| TeamTask | Stored in Tasks. A team is required. Nullable student ID permits unassigned work. A composite FK also checks (TeamId, AssignedToStudentId) against TeamMembers. |

### Migration and deletion decisions

The first two migrations remain intact. `20261224180601_AddCampusCollaboration` adds eight tables, 13 foreign keys, keys/indexes and check constraints, plus nullable PictureUrl. Project status now fits in 20 characters. A guard stops migration for incompatible old statuses. The existing uppercase OPEN value is preserved. The API uses Open, InProgress, Completed and Cancelled. Other enums are also stored as strings. No existing table is dropped by the forward migration.

For each distinct legacy owner ID, the migration creates one editable placeholder such as **Legacy owner 1** with a reserved `.invalid` address. It then builds the matching team and owner membership. An empty database starts without profiles. The rollback drops the new tables and their data, so do not use rollback as a routine reset.

| Delete target | Result |
|---|---|
| Student | Blocked by owned projects, memberships or request history. Student-skill links alone disappear with the profile. |
| Skill | Blocked while either kind of skill link exists. |
| Project | Hard delete. Removes its skill links, team, requests, memberships and tasks. Students and the catalog survive. |
| Team | Hard delete. Removes its requests, memberships and tasks. The project survives. Recreating the team starts with its owner only. |
| Member | The owner cannot be removed directly. Other members' tasks are unassigned in the same transaction. Accepted history remains. |
| Request | Pending and rejected requests can be deleted. Remove a current member before deleting their accepted request. |
| Task | Only that work item is deleted. |

### Why a transaction matters

Imagine two pending applications and one remaining seat. Both students can apply because pending rows do not consume capacity. During acceptance the controller starts a serializable transaction, takes a SQL Server update lock on that team's row and then reads the project and members. A second reviewer waits, then sees the committed member count. The winner gets a membership and a review timestamp. The losing request stays pending with a 409 response.

The same locking rule covers direct additions. A size reduction checks membership under serializable isolation. SQL also enforces unique membership, request uniqueness, status constraints and valid task assignment. The 2–10 size constraint alone cannot compare membership counts across tables. Any future code that inserts members must use the same enrollment procedure. Direct SQL writes could bypass this capacity rule.

Early returns dispose uncommitted transactions. The request status is an EF concurrency token, so stale review/delete operations cannot silently overwrite a decision. A SQL deadlock or conflicting constraint can produce 409. Refresh before retrying. The development connection leaves Multiple Active Result Sets disabled to allow transaction savepoints.

## Route reference

All paths start with `/api`. IDs are integers. GET returns 200. POST returns 201. DELETE and skill-list PUT return 204 with an empty body. Other successful PUT calls return 200 with the updated DTO. A missing resource gives 404, invalid input gives 400, and a conflict with current data gives 409. Unexpected errors are logged on the server with generic 500 responses.

| Controller | Method | Path | Purpose |
|---|---|---|---|
| Students | GET, POST | /students | List or create profiles |
| Students | GET, PUT, DELETE | /students/{id} | Read, replace or delete a profile |
| Students | GET, PUT | /students/{id}/skills | Read or replace all profile skills |
| Skills | GET, POST | /skills | List or create catalog entries |
| Skills | GET, PUT, DELETE | /skills/{id} | Read, edit or remove a catalog entry |
| Projects | GET, POST | /projects | Browse or publish |
| Projects | GET, PUT, DELETE | /projects/{id} | Read, replace editable fields or delete |
| Projects | GET, PUT | /projects/{id}/skills | Read or replace all categorized skills |
| Projects | PUT | /projects/{id}/status | Change project state separately |
| Teams | GET, POST | /teams | List or recreate a missing team |
| Teams | GET, DELETE | /teams/{id} | Read summary or remove a team |
| Teams | GET, POST | /teams/{id}/members | List members or add directly |
| Teams | DELETE | /teams/{id}/members/{studentId} | Remove a non-owner |
| TeamRequests | GET | /team-requests | All applications |
| TeamRequests | GET, DELETE | /team-requests/{id} | Read or remove one application |
| TeamRequests | GET | /students/{studentId}/team-requests | Application history for a student |
| TeamRequests | GET, POST | /teams/{teamId}/requests | Team inbox or submit application |
| TeamRequests | PUT | /team-requests/{id}/accept | Approve and create membership |
| TeamRequests | PUT | /team-requests/{id}/reject | Decline without membership |
| Tasks | GET, POST | /teams/{teamId}/tasks | List or create work |
| Tasks | GET, PUT, DELETE | /tasks/{id} | Read, edit details or delete |
| Tasks | PUT | /tasks/{id}/status | Set Todo, InProgress or Completed |
| Tasks | PUT | /tasks/{id}/assignee | Assign a team member or clear with null |

### Data transfer objects

Request classes use validation attributes. Response records list the public fields explicitly and avoid circular navigation properties. The class/record choice is a convention for this project. EF tracks the database entities, not the response records.

| DTOs | What they carry |
|---|---|
| CreateStudentDto, UpdateStudentDto | FullName, Email, University, Major and Bio |
| StudentResponseDto | Profile fields plus ID and UTC timestamps |
| UpdateStudentSkillsDto, StudentSkillInputDto | Complete skills array of skillId and optional proficiencyLevel |
| StudentSkillDto | Skill ID, name and proficiency |
| CreateSkillDto, UpdateSkillDto | Catalog name and optional description |
| SkillResponseDto | ID, name, description and creation time |
| CreateProjectDTO | Existing projectName, projectDescription, teamSize plus ownerId and pictureUrl |
| UpdateProjectDto | Title, description, teamSize and pictureUrl. The route chooses the ID. |
| UpdateProjectStatusDto | One project status |
| ProjectQueryDto | Search, status, skillId, page and pageSize from query parameters |
| ProjectResponseDto | Project details including owner ID, nullable team ID, picture, status and timestamps. Used for detail and list items. |
| PagedResultDto<T> | Items, page, pageSize and totalCount |
| UpdateProjectSkillsDto, ProjectSkillInputDto | Complete skills array of skillId and skillCategory |
| ProjectSkillDto | Skill ID, name and category |
| CreateTeamDto, AddTeamMemberDto | Project ID for team creation or student ID for membership |
| TeamResponseDto, TeamMemberResponseDto | Team and project summary with count and capacity, or a member with role and join date |
| CreateTeamRequestDto, TeamRequestResponseDto | Student ID and optional message on input. Response adds team, request ID, status and timestamps. |
| CreateTaskDto, UpdateTaskDto | Title, description and optional dueDate. Creation can also assign a student. |
| UpdateTaskStatusDto, AssignTaskDto | New status or an explicit nullable assignedToStudentId |
| TaskResponseDto | Work item, team, assignment, progress, due date and timestamps |

### Client behavior to plan for

- Read `response.items` from GET /projects. Previously this endpoint returned a bare array. The API defaults to page 1 and 20 items, permits 1–100 per page and sorts by newest ID first. Other lists are unpaged. Search matches title or description and follows SQL Server collation.
- POST keeps the old field names. Omitted ownerId falls back to 1 for the old development client only if profile 1 exists. Always send the actual owner ID in new code. The status in JSON is now Open instead of OPEN.
- PUT replaces the editable fields for that route. Include optional values you want to keep, such as pictureUrl, bio and dueDate. Both skills endpoints accept `{"skills":[]}` to clear the set. A missing list is invalid.
- Open and InProgress accept new requests while space remains. Completed and Cancelled block new requests, acceptance and direct additions. Closing a project leaves pending requests available for rejection or later review if reopened. Status changes can reopen a project.
- Direct addition is available when no pending request exists. After removal, an accepted request stays as history. A returning student can be added directly, or the old accepted request can be deleted before reapplying. A rejected student can apply again.
- A new task starts Todo. The details endpoint leaves progress and assignee alone. Send due dates with an explicit time zone. Server timestamps and due dates use UTC.
- The browser frontend is separate. If it runs on a different origin, configure a development proxy or a specific permitted origin when connecting it. Authentication, ownership checks and production access controls are still outstanding. Currently anyone with access can read email addresses, impersonate an applicant or change someone else's projects.

## Swagger practice session

Use **Try it out → Execute**. Run each POST separately. The numbers below are examples. **Replace every ID with one returned in this exercise.** Avoid changing or deleting the original project. Use fresh fictional emails and skill names on repeat runs.

### 1. Create two students and a skill

POST `/api/students` twice. Save the returned IDs as A and B. This walkthrough uses A = 21 and B = 22.

```json
{"fullName":"Maya Demo","email":"maya.demo@example.invalid","university":"Demo University","major":"CS"}
```

```json
{"fullName":"Sam Demo","email":"sam.demo@example.invalid","bio":"I like building APIs."}
```

POST `/api/skills` and save the ID as K, shown as 31.

```json
{"name":"Demo SQL","description":"Query design"}
```

PUT `/api/students/22/skills` then GET the same URL. Expect 204 followed by the skill and its proficiency.

```json
{"skills":[{"skillId":31,"proficiencyLevel":"Intermediate"}]}
```

### 2. Publish and find a project

POST `/api/projects`. Record its ID P (shown as 41) and teamId T (shown as 51).

```json
{
  "ownerId": 21,
  "projectName": "Study Room Finder",
  "projectDescription": "Find an available room on campus.",
  "teamSize": 2
}
```

PUT `/api/projects/41/skills` and then GET `/api/projects?search=Room&status=Open&skillId=31&page=1&pageSize=10`. Look in items.

```json
{"skills":[{"skillId":31,"skillCategory":"Recommended"}]}
```

PUT `/api/projects/41` to practice a normal edit.

```json
{"title":"Study Room Finder","description":"Find and reserve a room.","teamSize":2}
```

GET `/api/teams/51/members` should show only Maya with role Owner. POST `/api/teams` with `{"projectId":41}` should return 409 because publishing created the team.

### 3. Apply and review

POST `/api/teams/51/requests`. Save the returned request ID R (shown as 61).

```json
{"studentId":22,"message":"I can work on room search."}
```

Repeat the POST and expect 409. GET `/api/students/22/team-requests`. Then PUT `/api/team-requests/61/accept` with no body. Expect Accepted with reviewedAt. GET the members again. There should be exactly two. PUT `/api/team-requests/61/reject` should now return 409.

For the rejection path on a new project, use reject first. Confirm that the member count stays at one. Submit again and use the new request ID for acceptance.

### 4. Assign and complete a task

POST `/api/teams/51/tasks`. Save its ID W (shown as 71).

```json
{"title":"Design room search","description":"Filter by seat count.","assignedToStudentId":22,"dueDate":"2027-09-15T10:00:00Z"}
```

| Operation | JSON body | What to check |
|---|---|---|
| PUT /api/tasks/71 | `{"title":"Design search","description":"Filter by capacity."}` | The assignee is unchanged. Omitting dueDate clears it. |
| PUT /api/tasks/71/status | `{"status":"InProgress"}` | UpdatedAt changes. |
| PUT /api/tasks/71/assignee | `{"assignedToStudentId":null}` | The task stays on the team without an assignee. |
| PUT /api/tasks/71/assignee | `{"assignedToStudentId":22}` | Sam is assigned again. |
| PUT /api/tasks/71/status | `{"status":"Completed"}` | GET /api/teams/51/tasks shows Completed. |
| PUT /api/projects/41/status | `{"status":"Completed"}` | The project now appears in the Completed filter. |

Optional cleanup for this exercise only. Delete the disposable project first. Then delete the two disposable students and finally the skill. Deleting the project also removes its team, task and request. Deleting a student clears their profile skill links.

## Verification and next study session

The solution built with zero warnings and errors. The solution contains one web project and no test project. A temporary HTTP integration run against local SQL Server exercised all 42 Swagger operations, with 140 checked API responses. The run included invalid lengths, duplicate data, closed projects, rejections, membership cleanup, non-member assignment prevention, project and team cascades, and four concurrent scenarios. The concurrency checks covered two approvals for the last seat, approval versus direct addition, duplicate applications and opposing review decisions. These are local observations, not a load test.

The original project's field checksum matched before and after migration and testing. Cleanup left one project, one placeholder student, one team and one owner membership. All 13 foreign keys were enabled and trusted. EF reported no pending model changes. The temporary server used loopback HTTP, so HTTPS redirection and browser integration were not tested.

| Study order | Open these files | Explain this in your own words |
|---|---|---|
| 1 | Program.cs and CreateProjectDTO.cs | How can an invalid title return 400 before the controller runs? |
| 2 | ProjectsController.cs and ToProjectResponseDTO.cs | Where does SQL execute? Why does the client never receive an EF navigation graph? |
| 3 | CampusCrewDbContext.cs and AddCampusCollaboration | Why are some keys composite? How do links, cascades and indexes differ? |
| 4 | TeamRequestsController.cs and Team.cs | What could happen if two reviewers counted members before acquiring a lock? |
| 5 | TeamsController.cs and TasksController.cs | Why does removing a member update tasks before deleting the membership? |
| 6 | StudentsController.cs and SkillsController.cs | How do validation, uniqueness checks and SQL constraints work together? |

For a useful first independent change, add a filter for projects with available seats. Predict the SQL and decide how to treat a project whose team has been removed. Test a full team, an empty seat and a closed project before committing.
