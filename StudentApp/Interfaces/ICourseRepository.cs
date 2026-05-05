using StudentApp.Models;

namespace StudentApp.Interfaces
{
    public interface ICourseRepository
    {
        void Add(Course course);
        Course? GetById(int id);
        IReadOnlyList<Course> GetAll();
    }
}
