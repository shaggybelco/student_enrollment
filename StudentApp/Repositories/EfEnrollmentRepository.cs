using StudentApp.Data;
using StudentApp.Interfaces;
using StudentApp.Models;

namespace StudentApp.Repositories
{
    public class EfEnrollmentRepository : IEnrollmentRepository
    {
        private readonly AppDbContext _context;

        public EfEnrollmentRepository(AppDbContext context)
        {
            _context = context;
        }

        public void Add(Enrollment enrollment)
        {
            _context.Enrollments.Add(enrollment);
            _context.SaveChanges();
        }

        public bool Exists(int studentId, int courseId)
        {
            return _context.Enrollments.Any(s => s.StudentId == studentId && s.CourseId == courseId);
        }

        public IReadOnlyList<Enrollment> GetByCourseId(int courseId)
        {
            return _context.Enrollments.Where(e => e.CourseId == courseId).ToList();
        }
    }
}
