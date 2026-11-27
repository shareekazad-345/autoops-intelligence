
using System.ComponentModel.DataAnnotations;
using AutoOps.Api.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace AutoOps.Api.Controllers;

public sealed class LoginRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    public bool RememberMe { get; set; }
}

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly IAntiforgery _antiforgery;

    private static readonly string[] StaffRoles =
    {
        "Administrator",
        "ServiceManager",
        "ServiceAdvisor",
        "Technician"
    };

    public AuthController(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        IAntiforgery antiforgery)
    {
        _users = users;
        _signIn = signIn;
        _antiforgery = antiforgery;
    }

    // GET /api/auth/csrf
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult GetCsrfToken()
    {
        Response.Headers.CacheControl = "no-store";

        var tokens = _antiforgery.GetAndStoreTokens(
            HttpContext);

        return Ok(new
        {
            requestToken = tokens.RequestToken
        });
    }

    // POST /api/auth/login
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request)
    {
        var user = await _users.FindByEmailAsync(
            request.Email.Trim());

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        var result = await _signIn.PasswordSignInAsync(
            user,
            request.Password,
            request.RememberMe,
            lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            return StatusCode(423, new
            {
                message = "Account temporarily locked."
            });
        }

        if (result.RequiresTwoFactor)
        {
            return StatusCode(409, new
            {
                message = "Two-factor verification is required."
            });
        }

        if (!result.Succeeded)
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        var roles = await _users.GetRolesAsync(user);

        // Only authorized staff may enter the web portal.
        if (!roles.Any(role => StaffRoles.Contains(role)))
        {
            await _signIn.SignOutAsync();

            return StatusCode(403, new
            {
                message = "Staff portal access is not permitted."
            });
        }

        return Ok(new
        {
            id = user.Id,
            displayName = user.DisplayName,
            email = user.Email,
            roles
        });
    }

    // GET /api/auth/me
    [HttpGet("me")]
    [Authorize(
        Roles = "Administrator,ServiceManager,ServiceAdvisor,Technician")]
    public async Task<IActionResult> Me()
    {
        var user = await _users.GetUserAsync(User);

        if (user == null)
        {
            return Unauthorized();
        }

        var roles = await _users.GetRolesAsync(user);

        return Ok(new
        {
            id = user.Id,
            displayName = user.DisplayName,
            email = user.Email,
            roles
        });
    }

    // POST /api/auth/logout
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();

        return NoContent();
    }
}
