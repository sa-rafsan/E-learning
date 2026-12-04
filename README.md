# E-Learning Platform

A full-featured, role-based **E-Learning Management System** built with **ASP.NET Core 10.0** (MVC + Web API), **Clean Architecture**, **Entity Framework Core (SQL Server)**, **SignalR**, **ML.NET**, **Microsoft.Extensions.AI**, and **Tailwind CSS**.

The platform provides dedicated portals for **Administrators**, **Teachers**, and **Students** to manage academic master data, courses, batches, class schedules, weekly course workspaces, attendance tracking, real-time messaging & support, notifications, and an AI-powered learning assistant.

---

## Table of Contents

1. [Project Overview](#1-project-overview)
2. [Technology Stack](#2-technology-stack)
3. [Project Architecture](#3-project-architecture)
4. [Project Folder Structure](#4-project-folder-structure)
5. [Features and Modules](#5-features-and-modules)
6. [Database Documentation](#6-database-documentation)
7. [Installation and Setup Guide](#7-installation-and-setup-guide)
8. [Environment Configuration](#8-environment-configuration)
9. [API Documentation](#9-api-documentation)
10. [Authentication and Authorization](#10-authentication-and-authorization)
11. [Application Workflow](#11-application-workflow)
12. [Testing Guide](#12-testing-guide)
13. [Error Handling and Logging](#13-error-handling-and-logging)
14. [Deployment Guide](#14-deployment-guide)
15. [Development Guidelines](#15-development-guidelines)
16. [Troubleshooting](#16-troubleshooting)
17. [Future Improvements](#17-future-improvements)
18. [Project Information](#18-project-information)

---

## 1. Project Overview

### Project Name
**E-Learning Platform** (`ELearning`)

### What the Project Does
The E-Learning Platform is an integrated academic and learning management web application that combines:
- **Academic Administration**: Managing departments, semesters, master batches, sections, countries, courses, batches, teachers, and students.
- **Course Delivery & Workspaces**: Structuring courses into weekly modules containing topics, downloadable materials, interactive activities (quizzes/assignments), and discussion forums.
- **Scheduling & Attendance**: Managing weekly class schedules with automated 15-minute pre-class reminders and teacher-led attendance roster marking.
- **Real-Time Communication**: 1-on-1 direct messaging, course/batch group chats, and a dedicated Admin Support inbox powered by SignalR.
- **AI Learning Assistant**: An integrated AI chat widget backed by ML.NET intent classification and a Python reasoning script (`ai_reasoner.py`).

### Main Purpose and Business Objectives
- Centralize academic operations, course content delivery, and student-teacher-admin communication in a single web platform.
- Provide real-time visibility into student attendance, course progress, and support requests.
- Automate routine academic workflows such as class reminders, enrollment tracking, and initial AI-assisted student/teacher queries.

### Problems This Project Solves
- **Fragmented Academic Tools**: Eliminates the need for separate tools for LMS content, attendance sheets, class schedules, and messaging.
- **Delayed Communication**: Replaces email-only announcements with real-time SignalR notifications, read receipts, and online presence indicators.
- **Manual Reminder Overhead**: Automates upcoming class notifications 15 minutes before scheduled start times via a background hosted service.

### Target Users
- **Administrators**: Manage users (teachers/students), academic master data, courses, batches, enrollments, analytics, and support tickets.
- **Teachers**: Manage assigned course workspaces (weeks, topics, materials, activities), evaluate student submissions, mark attendance, and communicate with students.
- **Students**: Access enrolled courses, complete lessons and activities, view class schedules and attendance summaries, and message teachers or support.

---

## 2. Technology Stack

| Category | Technology | Purpose in This Project |
| :--- | :--- | :--- |
| **Runtime & Language** | .NET 10.0 (`net10.0`), C# | Core backend runtime and primary programming language across all 5 projects. |
| **Web Framework** | ASP.NET Core MVC & Web API | Serves Razor views (`ELearning.Web`) and RESTful JSON endpoints (`ELearning.Api`). |
| **Frontend UI** | Razor Views (`.cshtml`), Tailwind CSS, Vanilla JavaScript | Server-rendered HTML views styled with Tailwind CSS (`tailwind-theme.css`) and interactive client-side scripts (`wwwroot/js/`). |
| **Real-Time Communication** | ASP.NET Core SignalR | Powers `MessagingHub` (`/hubs/messaging`) for live chat, typing/read receipts, user presence, and real-time notifications. |
| **Database** | Microsoft SQL Server | Primary relational database for all academic, identity, messaging, and AI chat data. |
| **ORM & Data Access** | Entity Framework Core 10.0 (`Microsoft.EntityFrameworkCore.SqlServer`, `.Design`) | Code-first data modeling, LINQ querying, and schema migrations via `ApplicationDbContext`. |
| **Authentication & Identity** | ASP.NET Core Identity (`Microsoft.AspNetCore.Identity.EntityFrameworkCore`), JWT Bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`, `System.IdentityModel.Tokens.Jwt`) | User/role management (`ApplicationUser`, `IdentityRole<int>`) and stateless JWT + HttpOnly cookie authentication with refresh token rotation. |
| **Validation** | FluentValidation 12.1.1 (`FluentValidation`, `FluentValidation.DependencyInjectionExtensions`) | Declarative DTO validation in `ELearning.Application/Validators`. |
| **AI & Machine Learning** | `Microsoft.Extensions.AI` (11.0.1), `Microsoft.ML` (6.0.0), Python (`ai_reasoner.py`) | Intent classification via ML.NET (`AiIntentMlService`) and contextual AI reasoning via `PythonAiReasonerService` and `ELearningAiChatClient`. |
| **Background Processing** | `Microsoft.Extensions.Hosting.BackgroundService` | `ClassReminderBackgroundService` polls every minute for classes starting in 14–16 minutes and dispatches reminders. |

---

## 3. Project Architecture

### Architectural Pattern
The solution follows **Clean Architecture** (Onion Architecture) with clear separation of concerns across 5 projects:

1. **`ELearning.Domain`** (Core): Contains domain entities and enums with zero external dependencies.
2. **`ELearning.Application`** (Use Cases): Contains DTOs, service interfaces, repository interfaces, options, FluentValidation validators, and business service implementations. Depends only on `ELearning.Domain`.
3. **`ELearning.Infrastructure`** (Data & Security): Implements `ApplicationDbContext` (EF Core + Identity), repositories, data seeders, and `JwtTokenService`. Depends on `ELearning.Application` and `ELearning.Domain`.
4. **`ELearning.Api`** (REST API & AI): Class library (`Microsoft.AspNetCore.App`) containing all `/api/*` controllers, AI services (`AiIntentMlService`, `PythonAiReasonerService`, `ELearningAiChatClient`), and `Python/ai_reasoner.py`. Registered as an Application Part in `ELearning.Web`.
5. **`ELearning.Web`** (Presentation & Host): ASP.NET Core Web entry point (`Program.cs`) hosting MVC controllers, Razor views, static assets, SignalR `MessagingHub`, and `ClassReminderBackgroundService`.

```mermaid
flowchart TB
    Client["Browser / Client App"]
    
    subgraph Host["ELearning.Web (Host & Presentation)"]
        MVC["MVC Controllers & Razor Views"]
        Hub["SignalR MessagingHub (/hubs/messaging)"]
        BG["ClassReminderBackgroundService"]
        Static["wwwroot (JS, Tailwind CSS, Uploads)"]
    end

    subgraph Api["ELearning.Api (REST API & AI)"]
        ApiCtrl["API Controllers (/api/*)"]
        AI["ELearningAiChatClient & ML.NET"]
        Py["Python (ai_reasoner.py)"]
    end

    subgraph App["ELearning.Application (Business Logic)"]
        Services["Application Services"]
        Validators["FluentValidation Validators"]
        DTOs["DTOs & Interfaces"]
    end

    subgraph Infra["ELearning.Infrastructure (Data & Identity)"]
        DbCtx["ApplicationDbContext (EF Core + Identity)"]
        Repos["Repositories"]
        JWT["JwtTokenService"]
        Seeders["Data Seeders"]
    end

    subgraph Domain["ELearning.Domain (Core)"]
        Entities["Entities & Enums"]
    end

    SQL[("Microsoft SQL Server")]

    Client --> MVC
    Client --> ApiCtrl
    Client <--> Hub
    MVC --> Services
    ApiCtrl --> Services
    ApiCtrl --> AI
    AI --> Py
    BG --> DbCtx
    Services --> Repos
    Repos --> DbCtx
    DbCtx --> SQL
    Services --> Entities
    Repos --> Entities
    JWT --> Entities
```

### Request-Response Lifecycle
1. **HTTP / MVC Request**: Hits `ELearning.Web` (`UseHttpsRedirection` → `UseStaticFiles` → `UseRouting` → `UseAuthentication` → `UseAuthorization`).
2. **Authentication Extraction**: `JwtBearerEvents.OnMessageReceived` checks for a Bearer token in the `Authorization` header, `access_token` query string (for `/hubs/*`), or the `ELearning.AccessToken` HttpOnly cookie.
3. **Challenge / Forbidden Handling**: Unauthenticated requests to `/api/*` return `401 Unauthorized`; browser requests redirect to `/Account/Login`.
4. **Controller → Service → Repository**: Controllers delegate business logic to `ELearning.Application` services, which coordinate with `ELearning.Infrastructure` repositories and `ApplicationDbContext`.

---

## 4. Project Folder Structure

```text
E:\learning\
├── ELearning.sln                          # Visual Studio solution file
├── README.md                              # Project documentation
└── src/
    ├── ELearning.Domain/                  # Core domain layer
    │   ├── Entities/                      # 38 domain entities (Course, Student, Teacher, Message, etc.)
    │   └── Enums/                         # 13 domain enums (UserRole, CourseStatus, AttendanceStatus, etc.)
    │
    ├── ELearning.Application/             # Application business logic layer
    │   ├── Common/                        # ServiceResult<T> wrapper
    │   ├── DTOs/                          # Request/response DTOs (+ Messaging/ subfolder)
    │   ├── Interfaces/
    │   │   ├── Repositories/              # Repository contracts
    │   │   └── Services/                  # Service contracts
    │   ├── Options/                       # AdminSettings, JwtSettings
    │   ├── Services/                      # Service implementations
    │   └── Validators/                    # FluentValidation DTO validators
    │
    ├── ELearning.Infrastructure/          # Data access, Identity, and security layer
    │   ├── Data/                          # ApplicationDbContext & Seeders (Admin, User, Course, Country)
    │   ├── Identity/                      # ApplicationUser (extends IdentityUser<int>)
    │   ├── Migrations/                    # EF Core database migrations
    │   ├── Repositories/                  # EF Core repository implementations
    │   └── Security/                      # JwtTokenService
    │
    ├── ELearning.Api/                     # REST API & AI module (loaded as ApplicationPart)
    │   ├── Controllers/                   # Grouped by domain: Account, Admin, Ai, Attendance, Auth,
    │   │                                  # Courses, Messaging, Notifications, Schedules, Student, Teacher, Uploads
    │   ├── Python/                        # ai_reasoner.py for AI chat reasoning
    │   └── Services/                      # AiIntentMlService, ELearningAiChatClient, PythonAiReasonerService
    │
    └── ELearning.Web/                     # ASP.NET Core Web host, MVC, SignalR, and frontend
        ├── Controllers/                   # MVC page controllers (Account, Admin, Courses, Home, Messages, etc.)
        ├── Hubs/                          # MessagingHub (SignalR)
        ├── Models/                        # ErrorViewModel
        ├── Properties/                    # launchSettings.json
        ├── Services/                      # ClassReminderBackgroundService, SignalRRealtimeNotifier, UserPresenceService
        ├── Views/                         # Razor views (.cshtml) organized by controller + Shared/
        ├── wwwroot/                       # Static assets: css/, js/, lib/, uploads/
        ├── Program.cs                     # Application startup, DI, auth, middleware, and DB seeding
        ├── appsettings.json               # Base configuration
        ├── appsettings.Development.json   # Development overrides
        └── appsettings.Production.json    # Production overrides
```

---

## 5. Features and Modules

| Module | Target Roles | Key Capabilities |
| :--- | :--- | :--- |
| **Authentication & Profile** | All | JWT + HttpOnly cookie login, refresh token rotation, logout, demo credential helper, profile editing, password change, profile photo upload. |
| **Admin User Management** | Admin | Create, list, view, and update Teachers and Students; toggle user status (`Active`/`Inactive`); reset user passwords. |
| **Admin Master Data** | Admin | CRUD management for Countries, Departments, Master Batches, Master Sections, and Semesters. |
| **Courses & Batches** | Admin | Create/update/delete courses, assign teachers, enroll students, manage course batches (`CourseBatch`), batch teachers, and batch-section mappings. |
| **Course Workspace** | Teacher, Student | Weekly structured curriculum (`CourseWeek`), topics (`WeekTopic`), downloadable materials (`WeekMaterial`), activities/quizzes (`WeekActivity`, `ActivityQuestion`), student submissions (`ActivitySubmission`), teacher evaluation, and activity discussion forums (`ForumPost`). |
| **Class Schedules** | Admin, Teacher, Student | Create/update/delete weekly class schedules (`ClassSchedule`) with room, day/time, teacher, and enrolled students (`ClassScheduleStudent`). |
| **Attendance Tracking** | Teacher, Student | Teachers load class rosters and mark attendance (`Present`, `Absent`, `Late`, etc.) per session (`AttendanceSession`, `AttendanceRecord`); students view their attendance summary. |
| **Real-Time Messaging & Support** | All | Direct 1-on-1 chats, course/batch group conversations, and support tickets (`SupportConversationDetail`) with file attachments, read receipts, and live SignalR updates. |
| **Notifications** | All | Real-time bell notifications, notification center, targeted broadcasts, mark-as-read, and automated 15-minute class reminders. |
| **AI Learning Assistant** | All | Context-aware AI chat widget (`_AiChatWidget.cshtml`) with persistent chat history (`AiChatMessage`), ML.NET intent classification, and Python reasoning. |
| **Admin Analytics** | Admin | Platform-wide analytics endpoint (`/api/admin/analytics`) for dashboard metrics. |

---

## 6. Database Documentation

### Database Engine
- **Microsoft SQL Server** via Entity Framework Core 10.0 (`ApplicationDbContext` inheriting `IdentityDbContext<ApplicationUser, IdentityRole<int>, int>`).
- Migrations are automatically applied on application startup via `await dbContext.Database.MigrateAsync();` in `Program.cs`.

### Core Entities & Relationships

```mermaid
erDiagram
    ApplicationUser ||--o| Teacher : "links to"
    ApplicationUser ||--o| Student : "links to"
    ApplicationUser ||--o{ RefreshToken : "owns"
    ApplicationUser ||--o{ AiChatMessage : "sends"

    Department ||--o{ Course : "contains"
    Department ||--o{ Teacher : "employs"
    Department ||--o{ Student : "enrolls"

    Course ||--o{ CourseBatch : "has"
    Course ||--o{ CourseWeek : "structured into"
    Course ||--o{ Lesson : "contains"
    Course ||--o{ CourseEnrollment : "has"
    Course ||--o{ ClassSchedule : "scheduled in"
    Course ||--o{ AttendanceSession : "tracks"

    CourseBatch ||--o{ BatchTeacher : "assigned"
    CourseBatch ||--o{ CourseBatchSection : "mapped to"

    CourseWeek ||--o{ WeekTopic : "includes"
    CourseWeek ||--o{ WeekMaterial : "includes"
    CourseWeek ||--o{ WeekActivity : "includes"

    WeekActivity ||--o{ ActivityQuestion : "contains"
    WeekActivity ||--o{ ActivitySubmission : "receives"
    WeekActivity ||--o{ ForumPost : "has"

    AttendanceSession ||--o{ AttendanceRecord : "records"
    Student ||--o{ AttendanceRecord : "has"

    MessageConversation ||--o{ MessageConversationParticipant : "has"
    MessageConversation ||--o{ Message : "contains"
    MessageConversation ||--o| SupportConversationDetail : "extends"
    Message ||--o{ MessageAttachment : "includes"
    Message ||--o{ MessageReadReceipt : "tracks"

    Notification ||--o{ UserNotification : "delivered to"
```

### Database Initialization & Seeding
On startup, `Program.cs` executes:
1. `dbContext.Database.MigrateAsync()` — applies pending EF Core migrations.
2. `AdminDataSeeder.SeedAsync(...)` — seeds roles and the initial Admin account from `AdminSettings`.
3. `UserDataSeeder.SeedAsync(...)` — seeds sample teachers and students.
4. `CourseDataSeeder.SeedAsync(...)` — seeds sample courses and curriculum data.
5. `CountryDataSeeder.SeedAsync(...)` — seeds country reference data.

---

## 7. Installation and Setup Guide

### 1. Prerequisites
- **.NET 10.0 SDK** (required for `net10.0` target framework)
- **Microsoft SQL Server** (LocalDB, SQL Server Express, or SQL Server instance)
- **Python 3.x** (required if using `PythonAiReasonerService` / `ai_reasoner.py`)
- **EF Core CLI** (optional, for manual migrations): `dotnet tool install --global dotnet-ef`

### 2. Clone the Repository
```bash
git clone <repository-url>
cd learning
```

### 3. Restore Dependencies & Build
```bash
dotnet restore ELearning.sln
dotnet build ELearning.sln
```

### 4. Configure Environment / App Settings
Ensure `DefaultConnection`, `JwtSettings:SecretKey` (minimum 32 characters), and `AdminSettings` are configured in `src/ELearning.Web/appsettings.Development.json` or User Secrets (see [Environment Configuration](#8-environment-configuration)).

### 5. Apply Database Migrations
Migrations run automatically on startup, or you can apply them manually:
```bash
dotnet ef database update --project src/ELearning.Infrastructure --startup-project src/ELearning.Web
```

### 6. Run the Application
```bash
dotnet run --project src/ELearning.Web
```

### 7. Access the Application
Based on `src/ELearning.Web/Properties/launchSettings.json`:
- **HTTP**: `http://localhost:5024`
- **HTTPS**: `https://localhost:7042`

The default route opens `/Account/Login`.

---

## 8. Environment Configuration

Configuration is managed via `appsettings.json`, `appsettings.{Environment}.json`, and environment variables (using standard ASP.NET Core `__` double-underscore nesting).

> [!IMPORTANT]
> Never commit real database passwords, JWT secret keys, or admin credentials to source control. Use `dotnet user-secrets` or environment variables in production.

### Required Configuration Keys

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=ELearningDb;User Id=your_username;Password=your_password;TrustServerCertificate=True;"
  },
  "AdminSettings": {
    "FullName": "Platform Administrator",
    "Email": "admin@example.com",
    "Password": "YourStrongAdminPassword!"
  },
  "JwtSettings": {
    "Issuer": "ELearning.Platform",
    "Audience": "ELearning.Users",
    "SecretKey": "replace-with-a-secure-random-key-at-least-32-chars",
    "AccessTokenExpirationMinutes": 30,
    "RefreshTokenExpirationDays": 1,
    "RememberMeRefreshTokenExpirationDays": 14
  }
}
```

| Key | Description |
| :--- | :--- |
| `ConnectionStrings:DefaultConnection` | SQL Server connection string used by `ApplicationDbContext`. |
| `AdminSettings:FullName` | Display name for the seeded platform administrator. |
| `AdminSettings:Email` | Email address for the seeded platform administrator. |
| `AdminSettings:Password` | Password for the seeded platform administrator. |
| `JwtSettings:Issuer` | Token issuer claim (`iss`). |
| `JwtSettings:Audience` | Token audience claim (`aud`). |
| `JwtSettings:SecretKey` | Symmetric signing key for JWTs (**must be at least 32 characters**; startup throws if missing/short). |
| `JwtSettings:AccessTokenExpirationMinutes` | Lifetime of access tokens in minutes (default: `30`). |
| `JwtSettings:RefreshTokenExpirationDays` | Standard refresh token lifetime in days (default: `1`). |
| `JwtSettings:RememberMeRefreshTokenExpirationDays` | Extended refresh token lifetime when "Remember Me" is checked (default: `14`). |

---

## 9. API Documentation

All API controllers are located in `src/ELearning.Api/Controllers/` and are hosted by `ELearning.Web`.

- **Base URL**: `https://localhost:7042/api` (or `http://localhost:5024/api`)
- **Authentication**: JWT Bearer token via `Authorization: Bearer <token>` header or `ELearning.AccessToken` HttpOnly cookie.

### Endpoints by Module

| Module | Base Route | Endpoints |
| :--- | :--- | :--- |
| **Auth** | `/api/auth` | `GET demo-credentials`, `POST login`, `POST refresh-token`, `POST logout` |
| **Account / Profile** | `/api/account` | `GET profile`, `PUT profile`, `POST change-password`, `POST profile/photo` |
| **Admin Analytics** | `/api/admin/analytics` | `GET /` |
| **Admin Users** | `/api/admin/users` | `GET /`, `GET teachers`, `GET students`, `GET {id}`, `POST teacher`, `POST student`, `PUT teacher/{id}`, `PUT student/{id}`, `PUT {id}/status`, `POST {id}/reset-password` |
| **Admin Courses** | `/api/admin/courses` | `GET /`, `GET options`, `GET {id}`, `POST /`, `PUT {id}`, `PUT {id}/teacher`, `POST {id}/students`, `DELETE {id}` |
| **Admin Batches** | `/api/admin/batches` | `GET /`, `POST /`, `PUT {id}`, `PUT {id}/teachers`, `GET students`, `POST {id}/students`, `PUT {id}/master-refs`, `DELETE {id}` |
| **Admin Master Data** | `/api/admin/master-data` | `GET countries`; CRUD (`GET`, `POST`, `PUT {id}`, `DELETE {id}`) for `departments`, `batches`, `sections`, `semesters` |
| **Admin Support** | `/api/admin/support` | `GET conversations`, `POST conversations/{conversationId}/status` |
| **Admin Uploads** | `/api/admin/uploads` | `POST {folder}` |
| **Course Workspace** | `/api/workspace` | `GET my-courses`, `GET student-activities`, `GET courses/{courseId}`, `PUT weeks/{weekId}`, `POST weeks/{weekId}/topics`, `PUT/DELETE topics/{topicId}`, `POST weeks/{weekId}/materials`, `PUT/DELETE materials/{materialId}`, `POST weeks/{weekId}/activities`, `PUT/DELETE activities/{activityId}`, `GET activities/{activityId}`, `POST activities/{activityId}/submit`, `GET activities/{activityId}/submissions`, `POST submissions/{submissionId}/evaluate`, `POST activities/{activityId}/forum`, `POST upload` |
| **Class Schedules** | `/api/schedules` | `GET /`, `GET options`, `POST /`, `PUT {id}`, `DELETE {id}` |
| **Attendance** | `/api/attendance` | `GET courses`, `GET roster`, `POST roster`, `GET sessions`, `GET my` |
| **Messaging** | `/api/messaging` | `GET contacts`, `GET conversations`, `POST conversations/direct`, `POST conversations/course`, `POST conversations/batch`, `POST conversations/support`, `GET conversations/{conversationId}/messages`, `POST conversations/{conversationId}/messages`, `POST conversations/{conversationId}/read`, `POST upload` |
| **Notifications** | `/api/notifications` | `GET /`, `GET targets`, `GET sent`, `POST send`, `POST {id}/read`, `POST read-all` |
| **Student Progress** | `/api/student/progress` | `GET /`, `POST lessons/{lessonId}/toggle` |
| **Teacher Dashboard** | `/api/teacher/dashboard` | `GET overview` |
| **AI Chat** | `/api/ai` | `GET history`, `DELETE history`, `POST chat` |

---

## 10. Authentication and Authorization

- **Identity & Password Policy**: Managed by ASP.NET Core Identity (`ApplicationUser` with `IdentityRole<int>`). Configured in `Program.cs` with `RequireUniqueEmail = true` and `RequiredLength = 8` (no mandatory digit/uppercase/non-alphanumeric constraints).
- **Login Flow**: `POST /api/auth/login` validates credentials via `IAuthService`, generates a JWT access token and a persisted `RefreshToken`, and sets `ELearning.AccessToken` and `ELearning.RefreshToken` cookies.
- **Token Refresh & Logout**: `POST /api/auth/refresh-token` rotates refresh tokens; `POST /api/auth/logout` revokes the refresh token and clears auth cookies.
- **SignalR Authentication**: `MessagingHub` is decorated with `[Authorize]` and receives the JWT via the `access_token` query parameter on `/hubs/messaging` or via the `ELearning.AccessToken` cookie.
- **Roles**: `Admin`, `Teacher`, and `Student` (`UserRole` enum), enforced via `[Authorize(Roles = "...")]` attributes on controllers and actions.

---

## 11. Application Workflow

### User Login & Role Redirection

```mermaid
flowchart LR
    A[User opens /Account/Login] --> B[Submits Email & Password]
    B --> C[POST /api/auth/login]
    C --> D{Valid Credentials?}
    D -- No --> E[401 Unauthorized / Error Message]
    D -- Yes --> F[Issue JWT + RefreshToken + HttpOnly Cookies]
    F --> G{User Role}
    G -- Admin --> H[/Admin/Dashboard]
    G -- Teacher --> I[/Teacher/Dashboard]
    G -- Student --> J[/Student/Dashboard]
```

### Automated Class Reminder Workflow
1. `ClassReminderBackgroundService` wakes up every 1 minute (`PeriodicTimer`).
2. Queries `ClassSchedules` where `IsActive == true`, `DayOfWeek == today`, and `StartTime` is between 14 and 16 minutes from now.
3. Creates a `Notification` and `UserNotification` records for the assigned teacher and enrolled students, and pushes real-time alerts via `IRealtimeNotifier` (SignalR).

---

## 12. Testing Guide

- **Current Test Status**: No dedicated unit test or integration test projects (`*.Tests.csproj`) were identified in `ELearning.sln` or `src/`.
- **Manual Verification**:
  - Build verification: `dotnet build ELearning.sln`
  - API & UI testing: Run `dotnet run --project src/ELearning.Web` and test endpoints via browser, Postman, or `curl`.

---

## 13. Error Handling and Logging

- **Global Exception Handling**: In non-development environments (`!app.Environment.IsDevelopment()`), `Program.cs` configures `app.UseExceptionHandler("/Home/Error")` and `app.UseHsts()`.
- **Service-Layer Error Handling**: Application services return `ServiceResult<T>` to encapsulate success/failure states and error messages cleanly without throwing exceptions for expected validation/business failures.
- **Validation**: `FluentValidation` validators in `ELearning.Application/Validators/` validate incoming DTOs.
- **Logging**: Uses built-in `Microsoft.Extensions.Logging` (`ILogger<T>`) configured in `appsettings.json` (`Default: Information`, `Microsoft.AspNetCore: Warning`).

---

## 14. Deployment Guide

1. **Publish the Application**:
   ```bash
   dotnet publish src/ELearning.Web/ELearning.Web.csproj -c Release -o ./publish
   ```
2. **Production Configuration**:
   - Set `ASPNETCORE_ENVIRONMENT=Production`.
   - Provide `ConnectionStrings__DefaultConnection`, `JwtSettings__SecretKey` (32+ chars), and `AdminSettings__*` via environment variables or a secure secret store.
   - Ensure Python 3.x is installed on the host if `PythonAiReasonerService` is used.
3. **Database**:
   - Ensure SQL Server is reachable. `Program.cs` automatically runs `dbContext.Database.MigrateAsync()` on startup.
4. **Hosting**:
   - Host behind IIS, Nginx, or Kestrel with HTTPS enabled (`UseHttpsRedirection()` and `UseHsts()` are enabled).

---

## 15. Development Guidelines

- **Layer Boundaries**: Keep `ELearning.Domain` free of external dependencies. Place business logic in `ELearning.Application/Services/`, data access in `ELearning.Infrastructure/Repositories/`, and HTTP endpoints in `ELearning.Api/Controllers/`.
- **Adding a New API Endpoint**:
  1. Create/update DTOs in `ELearning.Application/DTOs/` and validators in `ELearning.Application/Validators/`.
  2. Add service/repository methods and register them in `src/ELearning.Web/Program.cs`.
  3. Add the controller action in `src/ELearning.Api/Controllers/`.
- **Adding a Database Entity**:
  1. Add the entity class in `ELearning.Domain/Entities/`.
  2. Add `DbSet<T>` to `ApplicationDbContext` in `ELearning.Infrastructure/Data/ApplicationDbContext.cs`.
  3. Create a migration:
     ```bash
     dotnet ef migrations add <MigrationName> --project src/ELearning.Infrastructure --startup-project src/ELearning.Web
     ```

---

## 16. Troubleshooting

| Issue | Possible Reason | Solution |
| :--- | :--- | :--- |
| **Startup fails with `JwtSettings:SecretKey must be configured...`** | `JwtSettings:SecretKey` is empty or shorter than 32 characters. | Set a 32+ character secret in `appsettings.Development.json` or User Secrets. |
| **Database connection / migration error on startup** | SQL Server is not running or `DefaultConnection` is invalid. | Verify SQL Server is running and update `ConnectionStrings:DefaultConnection`. |
| **AI Chat returns fallback or fails to run Python** | Python 3.x is not installed or not in system `PATH`. | Install Python 3.x and ensure `python` is accessible from the command line. |
| **SignalR `/hubs/messaging` returns 401** | Missing or expired JWT token in cookie or `access_token` query string. | Re-authenticate via `/Account/Login` or `/api/auth/login`. |

---

## 17. Future Improvements

*(Proposed — not currently implemented in the codebase)*
- **Automated Test Suite**: Add xUnit/NUnit unit tests for `ELearning.Application` services and integration tests for `ELearning.Api` controllers.
- **API Documentation UI**: Add OpenAPI/Swagger (`Swashbuckle` or `Microsoft.AspNetCore.OpenApi`) for interactive API exploration.
- **Containerization**: Add a `Dockerfile` and `docker-compose.yml` for containerized deployment with SQL Server.

---

## 18. Project Information

- **Project Name**: E-Learning Platform (`ELearning`)
- **Solution File**: `ELearning.sln`
- **Target Framework**: .NET 10.0 (`net10.0`)
- **Version / License / Maintainer**: Not identified in the current codebase.
- **Documentation Status**: Generated from full inspection of the existing codebase.
