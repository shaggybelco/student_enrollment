using StudentApp.Data;
using StudentApp.Interfaces;
using StudentApp.Models;

namespace StudentApp.Repositories
{
    public class EfAuthRepository : IAuthRepository
    {
        private readonly AppDbContext _context;

        public EfAuthRepository(AppDbContext context)
        {
            _context = context;
        }

        public void Register(AppUser user)
        {
            _context.AppUsers.Add(user);
            _context.SaveChanges();
        }

        public AppUser? GetUserByUsername(string username)
        {
            return _context.AppUsers.FirstOrDefault(u => u.Username == username);
        }

        public bool UserExists(string username)
        {
            return _context.AppUsers.Any(u => u.Username == username);
        }
    }
}
