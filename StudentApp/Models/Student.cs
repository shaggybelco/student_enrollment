namespace StudentApp.Models
{
    public class Student
    {
        public int Id { get; private set; }
        public string Name { get; private set; }
        public string Email { get; private set; }

        protected Student() { }

        public Student(string name, string email)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Name cannot be empty.", nameof(name));

            if (string.IsNullOrWhiteSpace(email))
                throw new ArgumentException("Email cannot be empty.", nameof(email));

            Name = name;
            Email = email;
        }
    }
}
