using StudentApp.Models;

namespace StudentApp.Interfaces
{
    public interface IEnrollmentRepository
    {
        void Add(Enrollment enrollment);
        IReadOnlyList<Enrollment> GetByCourseId(int courseId);
        bool Exists(int studentId, int courseId);
    }
}
