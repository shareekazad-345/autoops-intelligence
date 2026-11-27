
using AutoOps.Api.Data;
using AutoOps.Api.Models;
using AutoOps.Api.Seeding;
using AutoOps.Api.Services;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// ============================================
// AUTOOPS INTELLIGENCE
// PROGRAM.CS — MULTI-AGENT ARCHITECTURE
// ============================================

var builder = WebApplication.CreateBuilder(args);


// ========================================
// 1. API SERVICES & CSRF VALIDATION
// ========================================

// Register controllers.
//
// Automatically enforce antiforgery
// validation on unsafe HTTP requests.

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(
        new AutoValidateAntiforgeryTokenAttribute());
});

// Development API documentation.

builder.Services.AddOpenApi();


// ========================================
// 2. AGENT 1 — DAMAGE VISION
// ========================================

// Real Gemini multimodal analysis.
//
// Reads inspection photographs and
// produces structured visual findings.

builder.Services.AddHttpClient<DamageVisionService>(
    client =>
    {
        client.Timeout =
            TimeSpan.FromSeconds(90);
    });


// ========================================
// AGENT 1 — REUSABLE EXECUTION SERVICE
// ========================================

// Handles:
// - Inspection retrieval
// - Photograph selection
// - Gemini execution
// - AI audit records
// - Structured result persistence
//
// Shared between the existing controller
// and the initial workflow execution service.

builder.Services.AddScoped<
    DamageVisionExecutionService>();


// ========================================
// 3. AGENT 2 — DAMAGE TRIAGE
// ========================================

// Evaluates Agent 1 findings.
//
// Responsibilities:
// - Evidence sufficiency
// - Vehicle identity concerns
// - Damage risk assessment
// - Repair estimation blockers
// - Additional evidence recommendations

builder.Services.AddHttpClient<DamageTriageService>(
    client =>
    {
        client.Timeout =
            TimeSpan.FromSeconds(90);
    });


// ========================================
// AGENT 2 — REUSABLE EXECUTION SERVICE
// ========================================

// Reads the latest valid Agent 1 result,
// validates source evidence, executes Gemini,
// and saves the Triage assessment.
//
// Can be called by:
// - DamageTriageController
// - InitialInspectionWorkflowService

builder.Services.AddScoped<
    DamageTriageExecutionService>();


// ========================================
// 4. AGENT 3 — REPAIR ESTIMATOR
// ========================================

// Gemini-powered repair recommendations.
//
// Uses inspection findings and verified
// repair catalog items.
//
// Gemini does not:
// - Invent monetary prices
// - Approve inspections
// - Authorize repairs
// - Override eligibility rules
//
// Final monetary calculations are performed
// by the ASP.NET Core backend.

builder.Services.AddHttpClient<RepairEstimatorAiService>(
    client =>
    {
        client.Timeout =
            TimeSpan.FromSeconds(90);
    });


// ========================================
// 5. AGENT 4 — WORKSHOP COORDINATOR
// ========================================

// PLANNED — NOT YET IMPLEMENTED.
//
// Future responsibilities:
// - Read confirmed repair requirements
// - Check technician qualifications
// - Check workshop availability
// - Recommend repair scheduling
// - Detect resource conflicts
//
// Agent 4 will be registered once its
// actual implementation has been built.


// ========================================
// 6. REPAIR ESTIMATE ELIGIBILITY SERVICE
// ========================================

// Centralizes backend rules for formal
// repair estimation.
//
// Validates:
// - Inspection status
// - Vision and Triage results
// - Human approval
// - Evidence freshness
// - Vehicle identity concerns
// - Existing estimates
//
// AI recommendations cannot bypass
// this service.

builder.Services.AddScoped<
    RepairEstimateEligibilityService>();


// ========================================
// 7. MULTI-AGENT WORKFLOW ORCHESTRATOR
// ========================================

// READ-ONLY WORKFLOW STATUS SERVICE.
//
// Retrieves current state from PostgreSQL:
// - Inspection reports
// - Photographs
// - Agent execution history
// - Human review decisions
// - Repair estimate records
//
// Determines:
// - Current workflow stage
// - Agent statuses
// - Next required action
// - Eligibility blockers
//
// Used by:
//
// GET /api/inspections/{id}/workflow
//
// This service does not execute Gemini.

builder.Services.AddScoped<
    AutoOpsWorkflowOrchestrator>();


// ========================================
// 8. INITIAL MULTI-AGENT EXECUTION
// ========================================

// NEW SERVICE REGISTRATION.
//
// Coordinates:
//
// Agent 1 — Damage Vision
//            |
//            v
// Agent 2 — Damage Triage
//            |
//            v
// Human Review / Evidence Gate
//
// It checks prerequisites before calling
// either agent.
//
// It stops when:
// - Photographs are missing
// - Evidence is insufficient
// - A review gate blocks progress
// - An agent fails
//
// This service NEVER:
// - Automatically approve inspections
// - Run Agent 3
// - Create formal estimates
// - Schedule repairs
//
// Used by:
//
// POST /api/inspections/{id}/workflow/run-initial-analysis

builder.Services.AddScoped<
    InitialInspectionWorkflowService>();


// ========================================
// 9. POSTGRESQL DATABASE
// ========================================

// Read the connection string from
// ASP.NET Core configuration.
//
// During development it is stored
// using .NET User Secrets.

var connectionString =
    builder.Configuration.GetConnectionString(
        "AutoOpsDb")
    ?? throw new InvalidOperationException(
        "Database connection string 'AutoOpsDb' was not found."
    );

// Register EF Core with PostgreSQL.

builder.Services.AddDbContext<AutoOpsDbContext>(
    options =>
    {
        options.UseNpgsql(connectionString);
    });


// ========================================
// 10. ASP.NET CORE IDENTITY
// ========================================

// Identity manages:
// - User accounts
// - Password hashing
// - Authentication
// - User roles
// - Account lockout

builder.Services
    .AddIdentity<
        ApplicationUser,
        IdentityRole<Guid>>(options =>
    {
        // Unique email addresses.

        options.User.RequireUniqueEmail = true;

        // Password requirements.

        options.Password.RequiredLength = 12;

        options.Password.RequireDigit = true;

        options.Password.RequireUppercase = true;

        options.Password.RequireLowercase = true;

        options.Password.RequireNonAlphanumeric = true;

        // Account lockout.

        options.Lockout.DefaultLockoutTimeSpan =
            TimeSpan.FromMinutes(15);

        options.Lockout.MaxFailedAccessAttempts = 5;

        options.Lockout.AllowedForNewUsers = true;

        // Email confirmation.

        options.SignIn.RequireConfirmedEmail = true;
    })
    .AddEntityFrameworkStores<AutoOpsDbContext>()
    .AddDefaultTokenProviders();


// ========================================
// 11. SECURE AUTHENTICATION COOKIES
// ========================================

builder.Services.ConfigureApplicationCookie(options =>
{
    // Application session cookie.

    options.Cookie.Name = "AutoOps.Auth";

    // Prevent JavaScript from reading it.

    options.Cookie.HttpOnly = true;

    // HTTPS-only authentication.

    options.Cookie.SecurePolicy =
        CookieSecurePolicy.Always;

    // SameSite protection.

    options.Cookie.SameSite =
        SameSiteMode.Lax;

    // Session lifetime.

    options.ExpireTimeSpan =
        TimeSpan.FromHours(8);

    // Renew active sessions when appropriate.

    options.SlidingExpiration = true;
});


// ========================================
// 12. ROLE-BASED AUTHORIZATION
// ========================================

// Existing application roles:
//
// Administrator
// ServiceManager
// ServiceAdvisor
// Technician
// Customer
//
// Individual controllers specify
// their allowed roles.

builder.Services.AddAuthorization();


// ========================================
// 13. CSRF PROTECTION
// ========================================

// Protect cookie-authenticated requests
// against cross-site request forgery.

builder.Services.AddAntiforgery(options =>
{
    // Header expected from React.

    options.HeaderName = "X-CSRF-TOKEN";

    // Antiforgery cookie.

    options.Cookie.Name = "AutoOps.Csrf";

    options.Cookie.HttpOnly = true;

    options.Cookie.SecurePolicy =
        CookieSecurePolicy.Always;

    options.Cookie.SameSite =
        SameSiteMode.Lax;
});


// ========================================
// 14. CORS CONFIGURATION
// ========================================

// Development origins for React.
//
// Normal requests are forwarded through
// the Vite HTTPS /api proxy.
//
// Production origins must be configured
// separately during deployment.

builder.Services.AddCors(options =>
{
    options.AddPolicy(
        "AutoOpsReactDev",
        policy =>
        {
            policy
                .WithOrigins(
                    "http://localhost:5173",
                    "https://localhost:5173")
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials();
        });
});


// ========================================
// 15. BUILD APPLICATION
// ========================================

var app = builder.Build();


// ========================================
// 16. DEVELOPMENT CONFIGURATION
// ========================================

if (app.Environment.IsDevelopment())
{
    // Enable OpenAPI for local development.

    app.MapOpenApi();
}


// ========================================
// 17. HTTPS REDIRECTION
// ========================================

app.UseHttpsRedirection();


// ========================================
// 18. ENDPOINT ROUTING
// ========================================

app.UseRouting();


// ========================================
// 19. DEVELOPMENT CORS
// ========================================

if (app.Environment.IsDevelopment())
{
    app.UseCors("AutoOpsReactDev");
}


// ========================================
// 20. AUTHENTICATION
// ========================================

// Identify the current authenticated user.

app.UseAuthentication();


// ========================================
// 21. AUTHORIZATION
// ========================================

// Enforce role-based permissions.

app.UseAuthorization();


// ========================================
// 22. MAP API CONTROLLERS
// ========================================

// Automatically register routes defined
// through controller attributes.

app.MapControllers();


// ========================================
// EXISTING API ROUTES
// ========================================

// AUTHENTICATION:
//
// GET  /api/auth/csrf
// POST /api/auth/login
// GET  /api/auth/me
// POST /api/auth/logout
//
// VEHICLES:
//
// GET  /api/vehicles
// POST /api/vehicles
//
// INSPECTIONS:
//
// GET  /api/inspections
// POST /api/inspections
//
// AGENT 1 — VISION:
//
// POST /api/inspections/{id}/ai/vision/run
// GET  /api/inspections/{id}/ai/vision/runs
//
// AGENT 2 — TRIAGE:
//
// POST /api/inspections/{id}/ai/triage/run
// GET  /api/inspections/{id}/ai/triage/runs
//
// HUMAN REVIEW:
//
// /api/inspections/{id}/reviews
//
// REPAIR CATALOG:
//
// /api/repair-catalog
//
// AGENT 3 — REPAIR ESTIMATOR:
//
// /api/repair-estimates/demo-preview
// /api/repair-estimates/ai-demo-preview
//
// POST /api/inspections/{id}/ai/estimator/run
// GET  /api/inspections/{id}/ai/estimator/runs
//
// ELIGIBILITY:
//
// GET /api/inspections/{id}/estimates/eligibility
//
// FORMAL ESTIMATES:
//
// POST /api/inspections/{id}/estimates
//
// WORKFLOW STATUS:
//
// GET /api/inspections/{id}/workflow
//
// ========================================
// NEW INITIAL WORKFLOW EXECUTION
// ========================================

// POST /api/inspections/{id}/workflow/run-initial-analysis
//
// Executes Agent 1 and Agent 2 sequentially,
// subject to backend safety checks.
//
// Requires authentication and CSRF token.
//
// Stops at evidence or human-review gates.


// ========================================
// 23. DEVELOPMENT IDENTITY SEEDING
// ========================================

// Development-only account provisioning.
//
// Never enable Bootstrap:Enabled
// in a production environment.

if (app.Environment.IsDevelopment() &&
    app.Configuration.GetValue<bool>(
        "Bootstrap:Enabled"))
{
    await IdentitySeeder.SeedAsync(
        app.Services,
        app.Configuration);
}


// ========================================
// 24. START AUTOOPS INTELLIGENCE
// ========================================

app.Run();
