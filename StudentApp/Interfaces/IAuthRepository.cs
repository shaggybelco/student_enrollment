using StudentApp.Models;

namespace StudentApp.Interfaces
{
    public interface IAuthRepository
    {
        void Register(AppUser user);
        AppUser? GetUserByUsername(string username);
        bool UserExists(string username);
    }
}
