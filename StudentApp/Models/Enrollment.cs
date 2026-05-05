namespace StudentApp.Models
{
    public class Enrollment
    {
        public int Id { get; private set; }

        public int StudentId { get; private set; }

        public int CourseId { get; private set; }

        public DateTime EnrolledAt { get; private set; }

        protected Enrollment() { }

        public Enrollment(int studentId, int courseId)
        {
            StudentId = studentId;
            CourseId = courseId;
            EnrolledAt = DateTime.UtcNow;
        }
    }
}
