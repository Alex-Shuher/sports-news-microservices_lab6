using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using AuthService.Models;
using AuthService.Services;

namespace AuthService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IRedisService _redisService;
    private readonly IConfiguration _configuration;

    public AuthController(
        IHttpClientFactory httpClientFactory,
        IRedisService redisService,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _redisService = redisService;
        _configuration = configuration;
    }

    // 1. ЛОГИН
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        // 1. Получаем ВСЕХ пользователей из UserService
        var client = _httpClientFactory.CreateClient("UserService");
        var response = await client.GetAsync("/api/users");

        if (!response.IsSuccessStatusCode)
        {
            return StatusCode(503, new { message = "UserService unavailable" });
        }

        var users = await response.Content.ReadFromJsonAsync<List<UserFromUserService>>();

        // 2. Ищем пользователя по username
        var user = users?.FirstOrDefault(u => u.Username == request.Username);

        if (user == null || user.Password != request.Password)
        {
            return Unauthorized(new { message = "Invalid username or password" });
        }

        // 3. Генерируем токены
        var accessToken = GenerateAccessToken(user.Id, user.Username);
        var refreshToken = GenerateRefreshToken();

        // 4. Сохраняем refresh token в Redis
        await _redisService.SaveRefreshTokenAsync(refreshToken, user.Id, TimeSpan.FromDays(7));

        return Ok(new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresIn = 1800, // 30 минут
            Username = user.Username
        });
    }

    // 2. ОБНОВЛЕНИЕ ТОКЕНА
    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
    {
        // 1. Получаем userId по refresh token
        var userId = await _redisService.GetRefreshTokenUserIdAsync(request.RefreshToken);

        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(new { message = "Invalid refresh token" });
        }

        // 2. Получаем пользователя из UserService
        var client = _httpClientFactory.CreateClient("UserService");
        var response = await client.GetAsync("/api/users");

        if (!response.IsSuccessStatusCode)
        {
            return StatusCode(503, new { message = "UserService unavailable" });
        }

        var users = await response.Content.ReadFromJsonAsync<List<UserFromUserService>>();
        var user = users?.FirstOrDefault(u => u.Id == userId);

        if (user == null)
        {
            return Unauthorized(new { message = "User not found" });
        }

        // 3. Удаляем старый refresh token
        await _redisService.RemoveRefreshTokenAsync(request.RefreshToken);

        // 4. Генерируем новые токены
        var newAccessToken = GenerateAccessToken(user.Id, user.Username);
        var newRefreshToken = GenerateRefreshToken();

        // 5. Сохраняем новый refresh token
        await _redisService.SaveRefreshTokenAsync(newRefreshToken, user.Id, TimeSpan.FromDays(7));

        return Ok(new AuthResponse
        {
            AccessToken = newAccessToken,
            RefreshToken = newRefreshToken,
            ExpiresIn = 1800,
            Username = user.Username
        });
    }


    // 3. ВЫХОД
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, [FromHeader(Name = "Authorization")] string authorization)
    {
        // 1. Добавляем access token в черный список
        var accessToken = authorization?.Replace("Bearer ", "", StringComparison.OrdinalIgnoreCase)?.Trim();
        if (string.IsNullOrEmpty(accessToken))
            return Unauthorized(new { message = "Missing or invalid Authorization header" });
        await _redisService.AddToBlacklistAsync(accessToken, TimeSpan.FromMinutes(30));

        // 2. Удаляем refresh token
        await _redisService.RemoveRefreshTokenAsync(request.RefreshToken);

        return Ok(new { message = "Logged out successfully" });
    }


    // 4. ПРОВЕРКА ТОКЕНА (для других сервисов)
    [HttpPost("verify")]
    [AllowAnonymous]
    public async Task<IActionResult> Verify([FromBody] string token)
    {
        var isBlacklisted = await _redisService.IsBlacklistedAsync(token);

        if (isBlacklisted)
        {
            return Ok(new { valid = false, message = "Token revoked" });
        }

        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var jwtKey = _configuration["Jwt:Key"];
            if (string.IsNullOrEmpty(jwtKey))
            {
                throw new InvalidOperationException("Jwt:Key is not configured");
            }

            var key = Encoding.UTF8.GetBytes(jwtKey);

            tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _configuration["Jwt:Issuer"],
                ValidateAudience = true,
                ValidAudience = _configuration["Jwt:Audience"],
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key)
            }, out _);

            return Ok(new { valid = true });
        }
        catch
        {
            return Ok(new { valid = false, message = "Invalid token" });
        }
    }


    private string GenerateAccessToken(string userId, string username)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, username)
        };

        var jwtKey = _configuration["Jwt:Key"];
        if (string.IsNullOrEmpty(jwtKey))
        {
            throw new InvalidOperationException("Jwt:Key is not configured");
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(30),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string GenerateRefreshToken()
    {
        return Convert.ToBase64String(Guid.NewGuid().ToByteArray());
    }
}