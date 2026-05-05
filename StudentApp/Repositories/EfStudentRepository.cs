using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Interfaces;
using StudentApp.Models;

namespace StudentApp.Repositories
{
    public class EfStudentRepository : IStudentRepository
    {
        private readonly AppDbContext _context;

        public EfStudentRepository(AppDbContext context)
        {
            _context = context;
        }

        public void Add(Student student)
        {
            _context.Students.Add(student);
            _context.SaveChanges();
        }

        public Student? GetById(int id)
        {
            return _context.Students.SingleOrDefault(x => x.Id == id);
        }

        public IReadOnlyList<Student> GetAll()
        {
            return _context.Students.ToList();
        }
    }
}
