
# AutoOps Intelligence

### AI-Powered Vehicle Inspection, Rental & Workshop Management Platform

AutoOps Intelligence is a full-stack software engineering project designed to bring vehicle inspection, damage assessment, rental management, and workshop operations into one unified platform.

The project combines modern web technologies, an ASP.NET Core backend, PostgreSQL, agent-assisted workflows, and interactive 3D visualization.

> **Project status:** Active development. The application is being developed and tested locally and is not yet ready.

## Technology Stack

### Frontend
- React 19
- TypeScript
- Tailwind CSS
- Three.js
- React Three Fiber
- Vite

### Backend
- C#
- ASP.NET Core Web API
- Entity Framework Core
- ASP.NET Core Identity

### Database
- PostgreSQL
- Entity Framework Core migrations

### AI Integration
- Google Gemini API
- Agent-assisted damage assessment
- Repair estimation workflows
- Intelligent workshop scheduling suggestions

## Core Features

### Vehicle Management
Manage vehicle records and associated inspection information.

### AI-Assisted Damage Assessment
Analyze submitted vehicle inspection evidence and generate preliminary findings for staff review.

### Repair Estimation
Support repair-cost assessment using catalog data, pricing verification, and human oversight.

### Workshop Scheduling
Generate scheduling recommendations based on workshop availability and technician information.

### Rental Fleet Management
Manage rental vehicles, availability, reservations, and booking conflicts.

### Smart Vehicle Scan
A guided camera-based vehicle inspection experience designed to simplify pickup and return inspections.

The interface includes:
- Live camera guidance
- Automatic evidence-frame capture
- Scan progress tracking
- An interactive 3D vehicle coverage viewer
- Staff inspection and sign-off

**Current limitation:** Automated recognition of every vehicle angle, live damage detection, and reliable pickup-versus-return visual comparison remain under development. The 3D viewer is an inspection guide, not an exact reconstruction of a vehicle.

### Human Review
Staff review AI-generated observations, verify physical vehicle conditions, and make final decisions.

## System Architecture

```text
React + TypeScript Frontend
           |
           v
ASP.NET Core Web API
           |
     +-----+------+
     |            |
     v            v
PostgreSQL     AI Services
     |            |
     +-----+------+
           |
           v
 Staff Review & Approval
```

## Project Structure

```text
autoops-intelligence/
|
+-- apps/
|   +-- admin-web/
|       React and TypeScript application
|
+-- services/
|   +-- AutoOps.Api/
|       ASP.NET Core Web API
|
+-- README.md
+-- .gitignore
```

## Local Development

### Prerequisites
- Node.js and npm
- .NET 10 SDK
- PostgreSQL
- Git

### Frontend

```bash
cd apps/admin-web
npm ci
npm run dev
```

### Backend

```bash
cd services/AutoOps.Api
dotnet restore
dotnet ef database update
dotnet run --no-launch-profile --urls https://localhost:7080
```

Configure the database connection and any optional AI credentials securely in your local development environment before starting the API.

Do not commit passwords, connection strings containing credentials, private inspection photographs, or API keys.

## Development Roadmap

- [x] ASP.NET Core backend foundation
- [x] PostgreSQL integration
- [x] Role-based authentication foundation
- [x] Vehicle and inspection management
- [x] Rental reservation workflows
- [x] Agent-assisted workshop scheduling
- [x] Interactive 3D vehicle coverage component
- [ ] Complete automated scan coverage verification
- [ ] Improve live damage detection accuracy
- [ ] Complete pickup-versus-return comparison
- [ ] Expand customer acknowledgement and dispute handling
- [ ] Production security, testing, and deployment

## Engineering Focus

This project explores:
- Full-stack application development
- RESTful API design
- Database modeling and migrations
- Role-based access control
- AI-assisted decision support
- Human-in-the-loop workflows
- Interactive 3D interfaces

## Disclaimer

AI-generated vehicle findings are preliminary and require human verification. The platform is currently a development prototype and should not be used as the sole basis for vehicle safety decisions or customer damage charges.
