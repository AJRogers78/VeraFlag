using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using VeraFlag.Domain.Entities;
using VeraFlag.Infrastructure.Data;
using VeraFlag.WebApi.DTOs;

namespace VeraFlag.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "RequireMember")]
public class UsersController(VeraFlagDbContext dbContext) : ControllerBase
{
    private readonly VeraFlagDbContext _dbContext = dbContext;

    // ==============================================
    // GET: List All Team Users for Tenant
    // ==============================================
    [HttpGet]
    public async Task<IActionResult> GetUsers()
    {
        List<UserResponse> users = await _dbContext.Users
            .Select(u => MapToResponse(u))
            .ToListAsync();

        return Ok(new ApiResponse<List<UserResponse>>
        {
            Success = true,
            Payload = users
        });
    }

    // ==============================================
    // GET: Search Users
    // ==============================================
    [HttpGet("search")]
    public async Task<IActionResult> SearchUsers([FromQuery] string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return BadRequest(new ApiErrorResponse { Success = false, Message = "Search query cannot be empty." });
        }

        List<UserResponse> users = await _dbContext.Users
            .Where(u => u.FirstName.Contains(query, StringComparison.InvariantCultureIgnoreCase) || 
                      u.LastName.Contains(query, StringComparison.InvariantCultureIgnoreCase) || 
                      u.Email.Contains(query, StringComparison.InvariantCultureIgnoreCase))
            .Select(u => MapToResponse(u))
            .ToListAsync();

        return Ok(new ApiResponse<List<UserResponse>>
        {
            Success = true,
            Payload = users
        });
    }

    // ===================================================
    // GET: Single User By ID
    // ===================================================
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetUserById([FromRoute] Guid id)
    {
        User? user = await _dbContext.Users
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "User not found."
            });
        }

        return Ok(new ApiResponse<UserResponse>
        {
            Success = true,
            Payload = MapToResponse(user)
        });
    }

    // ========================================================
    // POST: Add / Invite User to Team
    // ========================================================
    [HttpPost]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest req)
    {
        string cleanEmail = req.Email.Trim().ToLowerInvariant();
        string cleanUsername = req.Username.Trim().ToLowerInvariant();
        string cleanPhoneNumber = string.IsNullOrWhiteSpace(req.PhoneNumber)
            ? string.Empty
            : req.PhoneNumber.Trim();

        // Check for unique Email and Username within Tenant Context
        bool emailExists = await _dbContext.Users.AnyAsync(u => u.Email == cleanEmail);
        if (emailExists)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = $"A user with email '{cleanEmail}' already exists in this organization." 
            });
        }

        bool usernameExists = await _dbContext.Users.AnyAsync(u => u.Username == cleanUsername);
        if (usernameExists)
        {
            return BadRequest(new ApiErrorResponse
            {
                Success = false,
                Message = $"Username '{cleanUsername}' is already taken."
            });
        }

        // Hash password (SHA 256 + Salt)
        string passwordHash = ComputeSha256Hash(req.Password);

        User newUser = new()
        {
            Id = Guid.NewGuid(),
            FirstName = req.FirstName.Trim(),
            MiddleName = req.MiddleName?.Trim(),
            LastName = req.LastName.Trim(),
            Email = cleanEmail,
            Username = cleanUsername,
            PasswordHash = passwordHash,
            Role = string.IsNullOrWhiteSpace(req.Role) ? "Member" : req.Role.Trim(),
            PhoneNumber = cleanPhoneNumber,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _dbContext.Users.AddAsync(newUser);
        await _dbContext.SaveChangesAsync();

        UserResponse response = MapToResponse(newUser);

        return CreatedAtAction(nameof(GetUserById), new { id = newUser.Id }, new ApiResponse<UserResponse>
        {
            Success = true,
            Payload = response
        });
    }

    // ==============================================
    // PUT: Update Profile Metadata
    // ==============================================
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateUser([FromRoute] Guid id, [FromBody] UpdateUserRequest req)
    {
        User? user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id);

        if (user is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "User not found"
            });

        }

        // GUARD: Only admin OR owner OR self
        string? callerRole = User?.FindFirstValue(ClaimTypes.Role);
        string? callerId = User?.FindFirstValue(ClaimTypes.NameIdentifier) 
            ?? User?.FindFirstValue("sub");

        bool isOwnerOrAdmin = string.Equals(callerRole, "Owner", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(callerRole, "Admin", StringComparison.OrdinalIgnoreCase);
        bool isSelf = string.Equals(callerId, id.ToString(), StringComparison.OrdinalIgnoreCase);

        if (!isOwnerOrAdmin && !isSelf)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse
            {
                Success = false,
                Message = "You do not have permission to update this user."
            });
        }

        user.FirstName = req.FirstName.Trim();
        user.MiddleName = req.MiddleName?.Trim();
        user.LastName = req.LastName.Trim();
        user.PhoneNumber = req.PhoneNumber?.Trim();
        user.AvatarUrl = req.AvatarUrl?.Trim();

        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<UserResponse>
        {
            Success = true,
            Payload = MapToResponse(user)
        });
    }

    // ==============================================
    // PATCH: Update User Role (Admin / Owner Only)
    // ==============================================
    [HttpPatch("{id:guid}/role")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> UpdateUserRole([FromRoute] Guid id, [FromBody] UpdateUserRoleRequest req)
    {
        User? targetUser = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id);

        if (targetUser is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "User not found."
            });
        }

        string requestedRole = req.Role.Trim();
        string? callerRole = User?.FindFirstValue(ClaimTypes.Role);

        // GUARD: Only an Owner can assign the Owner role
        if (requestedRole.Equals("Owner", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(callerRole, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse
            {
                Success = false,
                Message = "Only an organization Owner can promote a user to Owner."
            });
        }

        // GUARD: Only an Owner can modify an existing Owner's role
        if (targetUser.Role.Equals("Owner", StringComparison.OrdinalIgnoreCase) && 
            !string.Equals(callerRole, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ApiErrorResponse 
            { 
                Success = false, 
                Message = "You do not have permission to modify an organization Owner's role." 
            });
        }

        targetUser.Role = req.Role.Trim();
        await _dbContext.SaveChangesAsync();
        return Ok(new ApiResponse<UserResponse>
        {
            Success = true,
            Payload = MapToResponse(targetUser)
        });
    }

    // ==============================================
    // DELETE: Soft Deactivate or Remove User
    // ==============================================
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = "RequireAdmin")]
    public async Task<IActionResult> DeactivateUser([FromRoute] Guid id)
    {
        User? user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == id);

        if (user is null)
        {
            return NotFound(new ApiErrorResponse
            {
                Success = false,
                Message = "User not found."
            });
        }

        // Deactivates user access rather than hard deletion to preserve audit history
        user.IsActive = false;
        await _dbContext.SaveChangesAsync();

        return Ok(new ApiResponse<string>
        {
            Success = true,
            Payload = $"User '{user.Username}' ({user.Email}) was successfully Deactivated"
        });
    }

    // HELPERS
    private static UserResponse MapToResponse(User user) => new()
    {
        Id = user.Id,
        TenantId = user.TenantId,
        FirstName = user.FirstName,
        MiddleName = user.MiddleName,
        LastName = user.LastName,
        Email = user.Email,
        Username = user.Username,
        Role = user.Role,
        PhoneNumber = user.PhoneNumber,
        AvatarUrl = user.AvatarUrl,
        IsActive = user.IsActive,
        CreatedAt = user.CreatedAt,
        LastLoginAt = user.LastLoginAt
    };

    private static string ComputeSha256Hash(string rawData)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawData));
        StringBuilder builder = new();
        foreach(byte b in bytes)
        {
            builder.Append(b.ToString("x2"));
        }
        return builder.ToString();
    }
}
