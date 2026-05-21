using System;
using System.Security.Cryptography;
using System.Text;

namespace YP01.Helpers
{
    public static class PasswordHelper
    {
        public static string Hash(string password)
        {
            if (string.IsNullOrEmpty(password))
                return string.Empty;

            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(bytes);
            }
        }

        public static bool Verify(string password, string storedHash)
        {
            if (string.IsNullOrEmpty(storedHash))
                return false;

            var hash = Hash(password);
            if (hash == storedHash)
                return true;

            return password == storedHash;
        }
    }
}
