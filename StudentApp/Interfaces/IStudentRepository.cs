using StudentApp.Models;

namespace StudentApp.Interfaces
{
    public interface IStudentRepository
    {
        void Add(Student student);
        Student? GetById(int id);
        IReadOnlyList<Student> GetAll();
    }
}
