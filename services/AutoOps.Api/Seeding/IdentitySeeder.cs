
using AutoOps.Api.Models;
using Microsoft.AspNetCore.Identity;

namespace AutoOps.Api.Seeding;

public static class IdentitySeeder
{
    private static readonly string[] Roles =
    {
        "Administrator",
        "ServiceManager",
        "ServiceAdvisor",
        "Technician",
        "Customer"
    };

    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        using var scope = services.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        // Create roles that do not exist yet.
        foreach (var roleName in Roles)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(
                new IdentityRole<Guid>(roleName));

            EnsureSucceeded(result, $"Creating role {roleName}");
        }

        // Development-only account configuration.
        var email = configuration["Bootstrap:Email"]?.Trim();
        var password = configuration["Bootstrap:Password"];

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Development bootstrap credentials are missing."
            );
        }

        var user = await userManager.FindByEmailAsync(email);

        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                DisplayName = "Development Service Manager",

                // Only for this locally provisioned
                // development account.
                EmailConfirmed = true
            };

            var createResult =
                await userManager.CreateAsync(user, password);

            EnsureSucceeded(
                createResult,
                "Creating development user");

            var roleResult =
                await userManager.AddToRoleAsync(
                    user,
                    "ServiceManager");

            EnsureSucceeded(
                roleResult,
                "Assigning ServiceManager role");
        }
        else if (!await userManager.IsInRoleAsync(
                     user, "ServiceManager"))
        {
            throw new InvalidOperationException(
                "Bootstrap email already belongs to a user " +
                "without the ServiceManager role. " +
                "No privileged role was assigned automatically.");
        }

        Console.WriteLine(
            "Development Identity setup completed.");
    }

    private static void EnsureSucceeded(
        IdentityResult result,
        string operation)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errors = string.Join(
            "; ",
            result.Errors.Select(e => e.Description));

        throw new InvalidOperationException(
            $"{operation} failed: {errors}");
    }
}
