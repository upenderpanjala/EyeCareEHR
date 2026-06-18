# 👁️ EyeCare EHR — Enterprise Ophthalmology Platform

![.NET 8](https://img.shields.io/badge/.NET-8.0-purple)
![HIPAA](https://img.shields.io/badge/HIPAA-Compliant-green)
![Colors](https://img.shields.io/badge/Brand-004B8E%20%7C%20F68026-blue)

Enterprise Eye Care EHR/EMR SaaS — ASP.NET Core 8, EF Core, SQL Server, SignalR, AI clinical notes.

## Quick Start

### Prerequisites
- .NET 8 SDK — https://dotnet.microsoft.com/download
- SQL Server 2022 (or Docker)
- Redis 7+

### 1. Clone & Configure

```bash
git clone https://github.com/your-org/eyecare-ehr.git
cd eyecare-ehr
cp .env.example .env        # fill in secrets
```

Edit `src/EyeCareEHR.Web/appsettings.json`:
- Set `ConnectionStrings:DefaultConnection` → your SQL Server
- Set `Jwt:SecretKey` → random 32+ char string
- Optionally set `AI:Anthropic:ApiKey` for AI note generation

### 2. Run with Docker (easiest)

```bash
cd docker
docker-compose up -d
# First run — seed the database:
docker exec -it $(docker ps -q -f name=web) dotnet EyeCareEHR.Web.dll --seed
# Open: http://localhost:5000
```

### 3. Run locally

```bash
dotnet restore EyeCareEHR.sln

# Apply EF migrations (creates all tables)
dotnet ef database update \
  --project src/EyeCareEHR.Infrastructure \
  --startup-project src/EyeCareEHR.Web

# Seed data
dotnet run --project src/EyeCareEHR.Web -- --seed

# Start
dotnet run --project src/EyeCareEHR.Web
# Open: https://localhost:5001
```

### 4. Run Tests

```bash
dotnet test src/EyeCareEHR.Tests/EyeCareEHR.Tests.csproj
```

---

## Default Login Credentials

| Role               | Email                          | Password       |
|--------------------|--------------------------------|----------------|
| Super Admin        | admin@visioncareehr.com        | EyeCare@2024!  |
| Ophthalmologist    | dr.johnson@visioncareehr.com   | EyeCare@2024!  |
| Retina Specialist  | dr.chen@visioncareehr.com      | EyeCare@2024!  |
| Pediatric Spec.    | dr.patel@visioncareehr.com     | EyeCare@2024!  |
| Optometrist        | dr.kim@visioncareehr.com       | EyeCare@2024!  |
| Technician         | tech@visioncareehr.com         | EyeCare@2024!  |
| Front Desk         | frontdesk@visioncareehr.com    | EyeCare@2024!  |
| Billing Staff      | billing@visioncareehr.com      | EyeCare@2024!  |

> ⚠️ Change all passwords before production deployment.

---

## Project Structure

```
EyeCareEHR2/
├── src/
│   ├── EyeCareEHR.Core/
│   │   └── Entities/Entities.cs        ← ALL domain entities (single namespace)
│   ├── EyeCareEHR.Infrastructure/
│   │   ├── Data/EyeCareDbContext.cs     ← EF Core DbContext + indexes
│   │   ├── Data/Seed/DatabaseSeeder.cs  ← Seed data
│   │   └── Services/ApplicationServices.cs  ← All service implementations
│   ├── EyeCareEHR.Web/
│   │   ├── Controllers/Controllers.cs   ← All MVC controllers + ViewModels
│   │   ├── Hubs/Hubs.cs                 ← SignalR hubs
│   │   ├── Middleware/HipaaMiddleware.cs ← HIPAA audit + tenant middleware
│   │   ├── Program.cs                   ← DI setup + startup
│   │   ├── Views/                       ← Razor views
│   │   └── wwwroot/css/eyecare.css      ← Brand theme (#004B8E + #F68026)
│   └── EyeCareEHR.Tests/
│       └── Unit/ServiceTests.cs         ← 9 xUnit tests
├── docker/
│   ├── Dockerfile
│   └── docker-compose.yml
├── k8s/deployment.yaml
├── scripts/sql/001_schema.sql
├── .github/workflows/ci.yml
└── README.md
```

---

## EF Core Migrations

```bash
# Add a new migration (after changing entities)
dotnet ef migrations add MigrationName \
  --project src/EyeCareEHR.Infrastructure \
  --startup-project src/EyeCareEHR.Web

# Apply migrations
dotnet ef database update \
  --project src/EyeCareEHR.Infrastructure \
  --startup-project src/EyeCareEHR.Web

# Script migration SQL (for DBA review)
dotnet ef migrations script \
  --project src/EyeCareEHR.Infrastructure \
  --startup-project src/EyeCareEHR.Web \
  --output scripts/sql/migration.sql
```

---

## Brand Colors

| Swatch | Hex       | Usage                          |
|--------|-----------|--------------------------------|
| Navy   | `#004B8E` | Sidebar, primary buttons, headers |
| Orange | `#F68026` | Accent, CTAs, injection badges    |
| White  | `#FFFFFF` | Backgrounds, text on dark        |

---

## Authorization Policies

| Policy           | Roles                                                     |
|------------------|-----------------------------------------------------------|
| SuperAdminOnly   | SuperAdmin                                                |
| AdminAndAbove    | SuperAdmin, PracticeAdmin                                 |
| ClinicalStaff    | All providers + Technician                                |
| BillingAccess    | BillingStaff, PracticeAdmin, SuperAdmin                   |
| RetinaAccess     | RetinaSpecialist, Ophthalmologist, Technician, Admin      |
| PediatricAccess  | PediatricSpecialist, Ophthalmologist, Technician, Admin   |

---

## AI Features (requires API keys)

- **Clinical note generation** → Anthropic Claude
- **Voice-to-chart transcription** → OpenAI Whisper
- **ICD-10 code suggestions** → Claude
- **CPT code recommendations** → Claude
- **Prior auth detection** → Claude

Configure keys in `appsettings.json` under `AI:Anthropic:ApiKey` and `AI:OpenAI:ApiKey`.

---

© 2024 VisionCare Ophthalmology Group. HIPAA Compliant.
