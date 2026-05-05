using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentApp.DTOs;
using StudentApp.Interfaces;
using StudentApp.Models;

namespace StudentApp.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class CoursesController : ControllerBase
    {
        private readonly ICourseRepository _courseRepository;
        private readonly IEnrollmentRepository _enrollmentRepository;
        private readonly IStudentRepository _studentRepository;
        public CoursesController(ICourseRepository courseRepository, IEnrollmentRepository enrollmentRepository, IStudentRepository studentRepository)
        {
            _courseRepository = courseRepository;
            _enrollmentRepository = enrollmentRepository;
            _studentRepository = studentRepository;
        }

        [HttpGet]
        public IActionResult GetAll()
        {
            return Ok(_courseRepository.GetAll());
        }

        [HttpGet("{id}")]
        public IActionResult GetById(int id)
        {
            var course = _courseRepository.GetById(id);

            if (course == null)
                return NotFound();

            return Ok(course);
        }

        [HttpPost]
        public IActionResult Create([FromBody] CreateCourseDto dto)
        {
            if (dto == null)
            {
                return BadRequest();
            }

            var course = new Course(dto.Title, dto.MaxStudents);

            _courseRepository.Add(course);

            return CreatedAtAction(nameof(GetById), new { id = course.Id }, course);
        }

        [HttpPost("{id}/enroll")]
        public IActionResult Enroll(int id, [FromBody] EnrollDto dto)
        {
            if (dto == null)
            {
                return BadRequest();
            }

            var course = _courseRepository.GetById(id);
            if (course == null) return NotFound();

            var enrollments = _enrollmentRepository.GetByCourseId(id);

            if (enrollments.Count >= course.MaxStudents)
                return BadRequest("Course is full.");

            var student = _studentRepository.GetById(dto.StudentId);

            if (student == null)
            {
                return NotFound();
            }

            var enrolled = _enrollmentRepository.Exists(dto.StudentId, id);

            if (enrolled)
            {
                return BadRequest();
            }

            var enroll = new Enrollment(student.Id, id);

            _enrollmentRepository.Add(enroll);

            return Created();
        }
    }
}
