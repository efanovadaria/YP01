namespace YP01.Helpers
{
    public static class RoleHelper
    {
        public static bool IsAdmin(string roleName)
        {
            return Contains(roleName, "админ") || Contains(roleName, "admin");
        }

        public static bool IsAuthor(string roleName)
        {
            return Contains(roleName, "автор") || Contains(roleName, "author");
        }

        private static bool Contains(string roleName, string part)
        {
            return !string.IsNullOrEmpty(roleName)
                && roleName.ToLowerInvariant().Contains(part);
        }
    }
}
