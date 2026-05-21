using System;
using System.Threading.Tasks;
using System.Windows;

namespace YP01.Helpers
{
    public static class UiFeedback
    {
        /// <returns>true, если была показана ошибка</returns>
        public static bool ShowIfError(string error)
        {
            if (string.IsNullOrEmpty(error))
                return false;

            MessageBox.Show(error, AppConstants.AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
            return true;
        }

        public static Task<string> RunDbAsync(Func<string> action) => Task.Run(action);
    }
}
