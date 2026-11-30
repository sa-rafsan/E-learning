# E-Learning Platform

A full-featured ASP.NET Core MVC & Web API e-learning management system built with Clean Architecture (`Domain`, `Application`, `Infrastructure`, `Web`), Entity Framework Core, SignalR, and Tailwind CSS.

## Features

- **Role-Based Access Control**: Admin, Teacher, and Student portals with dedicated dashboards.
- **Course & Batch Management**: Create and manage courses, batches, enrollments, and course workspaces.
- **Class Schedules**: Schedule classes by day/time, assign teachers, rooms, sections, and enrolled students.
- **Real-Time Messaging & Support**: 1-on-1 / group messaging and support conversations powered by SignalR (`MessagingHub`), with file attachments and read receipts.
- **Notifications**: Real-time bell notifications and notification center for announcements, support replies, and course/batch updates.
- **Attendance Tracking**: Teacher attendance marking and student attendance views.

## Project Structure

- `src/ELearning.Domain` — Entities and enums
- `src/ELearning.Application` — DTOs, service interfaces, repository interfaces, and business logic
- `src/ELearning.Infrastructure` — EF Core `ApplicationDbContext`, migrations, and repositories
- `src/ELearning.Web` — MVC controllers, API controllers, SignalR hubs, Razor views, and frontend assets

## Getting Started

1. Update the database connection string in `src/ELearning.Web/appsettings.json` if needed.
2. Apply EF Core migrations:
   ```bash
   dotnet ef database update --project src/ELearning.Infrastructure --startup-project src/ELearning.Web
   ```
3. Run the application:
   ```bash
   dotnet run --project src/ELearning.Web
   ```
