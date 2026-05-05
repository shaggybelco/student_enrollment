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
    public class StudentsController : ControllerBase
    {
        private readonly IStudentRepository _studentRepository;

        public StudentsController(IStudentRepository studentRepository)
        {
            _studentRepository = studentRepository;
        }

        [HttpGet]
        public IActionResult GetAll()
        {
            return Ok(_studentRepository.GetAll());
        }

        [HttpGet("{id}")]
        public IActionResult GetById(int id)
        {
            var student = _studentRepository.GetById(id);
            if (student == null)
                return NotFound();

            return Ok(student);
        }

        [HttpPost]
        public IActionResult CreateStudent([FromBody] CreateStudentDto dto)
        {
            if (dto == null)
                return BadRequest();

            var student = new Student(dto.Name, dto.Email);

            _studentRepository.Add(student);

            return CreatedAtAction(nameof(GetById), new {id = student.Id}, student);
        }
    }
}
