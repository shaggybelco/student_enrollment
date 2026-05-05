namespace StudentApp.Models
{
    public class AppUser
    {
        public int Id { get; private set; }
        public string Username { get; private set; }

        public string PasswordHash { get; private set; }

        protected AppUser() { }

        public AppUser(string username, string passwordHash)
        {
            if (string.IsNullOrWhiteSpace(username))
                throw new ArgumentException("Username cannot be empty.", nameof(username));
            if (string.IsNullOrWhiteSpace(passwordHash))
                throw new ArgumentException("Password cannot be empty.", nameof(passwordHash));

            Username = username;
            PasswordHash = passwordHash;
        }
    }
}
