using System;
using System.Configuration;
using System.Data.Entity.Core.EntityClient;
using System.Data.SqlClient;
using System.Linq;
using System.Threading;

namespace YP01.Helpers
{
    /// <summary>Общие настройки и обработка ошибок SQL/EF для всего приложения.</summary>
    public static class DbHelper
    {
        public const int CommandTimeoutSec = 30;
        private const int ConnectionRetryCount = 2;
        private const int ConnectionRetryDelayMs = 150;

        public static void Configure(BookAppEntities db)
        {
            db.Configuration.LazyLoadingEnabled = false;
            db.Configuration.ProxyCreationEnabled = false;
            db.Database.CommandTimeout = CommandTimeoutSec;
        }

        public static BookAppEntities CreateContext()
        {
            var db = new BookAppEntities();
            Configure(db);
            return db;
        }

        /// <summary>Проверка подключения к SQL Server. null — всё в порядке.</summary>
        public static string TestConnection()
        {
            var entityCs = ConfigurationManager.ConnectionStrings["BookAppEntities"]?.ConnectionString;
            if (string.IsNullOrEmpty(entityCs))
                return "В App.config не найдена строка подключения BookAppEntities.";

            try
            {
                return ExecuteWithConnectionRetry(() =>
                {
                    using (var db = CreateContext())
                    {
                        var bookAppExists = db.Database.SqlQuery<int>(
                            "SELECT COUNT(1) FROM sys.databases WHERE name = N'BookApp'").First() == 1;
                        if (!bookAppExists)
                        {
                            return "SQL Server доступен, но база данных BookApp не найдена. " +
                                   "Создайте её в SSMS или восстановите из резервной копии.";
                        }

                        db.Database.SqlQuery<int>("SELECT 1").First();
                    }

                    return null;
                });
            }
            catch (Exception ex)
            {
                return FormatConnectionError(ex);
            }
        }

        private static T ExecuteWithConnectionRetry<T>(Func<T> action)
        {
            Exception last = null;
            for (var attempt = 1; attempt <= ConnectionRetryCount; attempt++)
            {
                try
                {
                    return action();
                }
                catch (Exception ex)
                {
                    last = ex;
                    if (!IsTransientConnectionError(ex) || attempt >= ConnectionRetryCount)
                        throw;
                    Thread.Sleep(ConnectionRetryDelayMs * attempt);
                }
            }

            throw last ?? new InvalidOperationException("Не удалось подключиться к базе данных.");
        }

        private static bool IsTransientConnectionError(Exception ex)
        {
            for (var current = ex; current != null; current = current.InnerException)
            {
                if (current is SqlException sql
                    && (sql.Number == -2 || sql.Number == 2 || sql.Number == 53 || sql.Number == 121))
                {
                    return true;
                }

                var message = current.Message ?? string.Empty;
                if (message.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("истекло", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("network-related", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("provider failed on Open", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("подключения", StringComparison.OrdinalIgnoreCase) >= 0
                    || message.IndexOf("connection", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        public static string TryExecute(string actionDescription, Action<BookAppEntities> action)
        {
            try
            {
                ExecuteWithConnectionRetry(() =>
                {
                    using (var db = CreateContext())
                        action(db);
                    return 0;
                });
                return null;
            }
            catch (Exception ex)
            {
                return FormatError(ex, actionDescription);
            }
        }

        public static string TryExecute(string actionDescription, Func<BookAppEntities, string> action)
        {
            try
            {
                return ExecuteWithConnectionRetry(() =>
                {
                    using (var db = CreateContext())
                        return action(db);
                });
            }
            catch (Exception ex)
            {
                return FormatError(ex, actionDescription);
            }
        }

        public static T Read<T>(Func<BookAppEntities, T> query)
        {
            try
            {
                using (var db = CreateContext())
                    return query(db);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(FormatError(ex, "Ошибка базы данных"), ex);
            }
        }

        public static string FormatConnectionError(Exception ex)
        {
            var technical = ex.GetBaseException().Message;
            return "Не удалось подключиться к базе данных BookApp.\n\n" +
                   "Проверьте:\n" +
                   "1. Запущена ли служба «SQL Server (MSSQLSERVER)» (services.msc).\n" +
                   "2. Файл YP01.exe.config рядом с программой: data source=(local) (или .\\SQLEXPRESS).\n" +
                   "   Если ошибка повторяется — нажмите «Войти» ещё раз.\n" +
                   "3. Существует ли база BookApp в SQL Server Management Studio.\n\n" +
                   "Подробности: " + technical;
        }

        public static string FormatError(Exception ex, string action)
        {
            var message = ex.GetBaseException().Message;

            if (message.IndexOf("provider failed on Open", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("network-related", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("подключения", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("connection", StringComparison.OrdinalIgnoreCase) >= 0
                    && message.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return FormatConnectionError(ex);
            }

            if (message.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("истекло", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return action + ": сервер базы данных не отвечает вовремя. " +
                       "Проверьте, что SQL Server запущен.";
            }

            if (message.IndexOf("FOREIGN KEY", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("REFERENCE", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("ссылки", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return action + ": связанная запись не найдена в базе данных.";
            }

            if (message.IndexOf("UNIQUE", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("duplicate", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("повторяющ", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return action + ": такая запись уже существует.";
            }

            if (message.IndexOf("CHECK", StringComparison.OrdinalIgnoreCase) >= 0
                || message.IndexOf("ограничен", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return action + ": данные не проходят ограничение в базе.";
            }

            return action + ": " + message;
        }
    }
}
