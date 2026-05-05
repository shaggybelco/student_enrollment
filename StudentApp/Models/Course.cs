namespace StudentApp.Models
{
    public class Course
    {
        public int Id { get; private set; }
        public string Title { get; private set; }

        public int MaxStudents { get; private set; }

        protected Course() { }

        public Course(string title, int maxStudents)
        {
            if (string.IsNullOrWhiteSpace(title))
                throw new ArgumentException("Title must not be empty", nameof(title));

            if (maxStudents <= 0)
                throw new ArgumentException("MaxStudents must be greater than 0.", nameof(maxStudents));

            Title = title;
            MaxStudents = maxStudents;
        }
    }
}
