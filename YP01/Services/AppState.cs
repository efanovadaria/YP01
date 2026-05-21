using System;
using YP01.Helpers;

namespace YP01.Services
{
    public static class AppState
    {
        public static Users CurrentUser { get; private set; }

        public static string CurrentRoleName { get; private set; }

        public static bool IsLoggedIn => CurrentUser != null;

        public static bool IsAdmin => RoleHelper.IsAdmin(CurrentRoleName);

        public static bool IsAuthor => RoleHelper.IsAuthor(CurrentRoleName);

        public static bool IsFrozen => CurrentUser != null && CurrentUser.IsFrozen;

        public static event Action NavigationChanged;

        public static void SetUser(Users user, string roleName)
        {
            CurrentUser = user;
            CurrentRoleName = roleName ?? string.Empty;
        }

        public static void Clear()
        {
            CurrentUser = null;
            CurrentRoleName = string.Empty;
        }

        public static void NotifyNavigation()
        {
            NavigationChanged?.Invoke();
        }
    }
}
