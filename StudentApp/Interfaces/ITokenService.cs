using StudentApp.Models;

namespace StudentApp.Interfaces
{
    public interface ITokenService
    {
        string GenerateToken(AppUser user);
    }
}
