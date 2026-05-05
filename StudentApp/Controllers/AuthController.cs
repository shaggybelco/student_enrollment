using Microsoft.AspNetCore.Mvc;
using StudentApp.DTOs;
using StudentApp.Interfaces;
using StudentApp.Models;

namespace StudentApp.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IAuthRepository _authRepository;
        private readonly ITokenService _tokenService;

        public AuthController(IAuthRepository authRepository, ITokenService tokenService)
        {
            _authRepository = authRepository;
            _tokenService = tokenService;
        }

        [HttpPost("register")]
        public IActionResult Register([FromBody] RegisterDto dto)
        {
            if (_authRepository.UserExists(dto.UserName))
            {
                return BadRequest("Username  already taken");
            }

            var hash = BCrypt.Net.BCrypt.HashPassword(dto.Password);

            var user = new AppUser(dto.UserName, hash);
            _authRepository.Register(user);

            var token = _tokenService.GenerateToken(user);

            return Ok(new { token });
        }

        [HttpPost("login")]
        public IActionResult Login([FromBody] LoginDto dto)
        {
            var user = _authRepository.GetUserByUsername(dto.UserName);
            if (user == null) return Unauthorized("Invalid credentials");

            if (!BCrypt.Net.BCrypt.Verify(dto.Password, user.PasswordHash))
                return Unauthorized("Invalid credentials");

            var token = _tokenService.GenerateToken(user);
            return Ok(new { token });
        }
    }
}
