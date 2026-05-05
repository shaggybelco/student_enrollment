using StudentApp.Data;
using StudentApp.Interfaces;
using StudentApp.Models;

namespace StudentApp.Repositories
{
    public class EfCourseRepository : ICourseRepository
    {
        private readonly AppDbContext _context;

        public EfCourseRepository(AppDbContext context)
        {
            _context = context;
        }

        public void Add(Course course)
        {
            _context.Courses.Add(course);
            _context.SaveChanges();
        }

        public Course? GetById(int id)
        {
            return _context.Courses.FirstOrDefault(c => c.Id == id);
        }

        public IReadOnlyList<Course> GetAll()
        {
            return _context.Courses.ToList();
        }
    }
}
