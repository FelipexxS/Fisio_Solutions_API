using System;

namespace Fisio_Solutions_API.Models
{
    public static class UserRoles
    {
        public const string Cliente = "cliente";
        public const string Admin = "admin";

        public static string NormalizeOrDefault(string? role)
        {
            if (!string.IsNullOrWhiteSpace(role) &&
                role.Trim().Equals(Admin, StringComparison.OrdinalIgnoreCase))
            {
                return Admin;
            }

            return Cliente;
        }
    }

    public class User
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string BirthDate { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Profession { get; set; } = string.Empty;
        public string Role { get; set; } = UserRoles.Cliente;
        public string PasswordHash { get; set; } = string.Empty;
        public string PasswordSalt { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? ResetToken { get; set; }
        public DateTime? ResetTokenExpires { get; set; }
        public string? GoogleId { get; set; }
    }
}

