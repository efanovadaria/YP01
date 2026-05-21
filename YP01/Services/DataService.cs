using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using YP01.Helpers;

namespace YP01.Services
{
    public class BookViewModel
    {
        public Books Book { get; set; }
        public string AuthorName { get; set; }
        public double AverageRating { get; set; }
        public string GenreNames { get; set; }
        public List<int> GenreIds { get; set; } = new List<int>();
    }

    public class BookReviewItem
    {
        public int ReviewId { get; set; }
        public string UserDisplayName { get; set; }
        public int Rating { get; set; }
        public string ReviewText { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class UserReviewItem
    {
        public string BookTitle { get; set; }
        public int Rating { get; set; }
        public string ReviewText { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public static class DataService
    {
        private static string FrozenPattern => AppConstants.FrozenReviewPrefix + "%";

        public static BookAppEntities CreateContext() => DbHelper.CreateContext();

        private static Users CloneUser(Users source)
        {
            if (source == null) return null;
            return new Users
            {
                UserId = source.UserId,
                Login = source.Login,
                PasswordHash = source.PasswordHash,
                Email = source.Email,
                DisplayName = source.DisplayName,
                RoleId = source.RoleId,
                IsFrozen = source.IsFrozen,
                CreatedAt = source.CreatedAt
            };
        }

        #region Auth

        public static string TestDatabaseConnection() => DbHelper.TestConnection();

        public static Users Authenticate(string login, string password)
        {
            return DbHelper.Read(db =>
            {
                var user = db.Users.AsNoTracking().FirstOrDefault(u => u.Login == login);
                if (user == null || !PasswordHelper.Verify(password, user.PasswordHash))
                    return null;
                return CloneUser(user);
            });
        }

        public static string GetRoleName(int roleId)
        {
            return DbHelper.Read(db => db.Roles.AsNoTracking()
                .Where(r => r.RoleId == roleId)
                .Select(r => r.RoleName)
                .FirstOrDefault());
        }

        /// <summary>null — успех, иначе текст ошибки</summary>
        public static string Register(string login, string password, string email, string displayName)
        {
            login = (login ?? string.Empty).Trim();
            email = (email ?? string.Empty).Trim();
            displayName = string.IsNullOrWhiteSpace(displayName) ? login : displayName.Trim();

            if (string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
                return "Заполните логин и пароль.";

            return DbHelper.TryExecute("Регистрация", db =>
            {
                if (db.Database.SqlQuery<int>(
                    "SELECT COUNT(1) FROM dbo.Users WHERE Login = @p0", login).First() > 0)
                    return "Логин уже занят.";

                if (!string.IsNullOrEmpty(email) && db.Database.SqlQuery<int>(
                    "SELECT COUNT(1) FROM dbo.Users WHERE Email = @p0", email).First() > 0)
                    return "Email уже занят.";

                var roleId = db.Roles.AsNoTracking().ToList()
                    .Select(r => new { r.RoleId, Name = (r.RoleName ?? "").ToLowerInvariant() })
                    .FirstOrDefault(r => r.Name.Contains("чит") || r.Name.Contains("reader") || r.Name.Contains("пользов"))
                    ?.RoleId
                    ?? db.Roles.AsNoTracking().OrderBy(r => r.RoleId).Select(r => r.RoleId).FirstOrDefault();

                if (roleId == 0)
                    return "В базе нет ролей. Добавьте роль читателя.";

                db.Database.ExecuteSqlCommand(
                    @"INSERT INTO dbo.Users (Login, PasswordHash, Email, DisplayName, RoleId, IsFrozen, CreatedAt)
                      VALUES (@p0, @p1, @p2, @p3, @p4, 0, @p5)",
                    login, PasswordHelper.Hash(password),
                    string.IsNullOrEmpty(email) ? login + "@local" : email,
                    displayName, roleId, DateTime.Now);

                return null;
            });
        }

        #endregion

        #region Books (read)

        private static List<Genres> _genresCache;

        public static List<BookViewModel> GetBooks(
            string search = null,
            int? genreId = null,
            string sortBy = "title",
            bool hideFrozen = false,
            IEnumerable<int> bookIds = null)
        {
            return DbHelper.Read(db =>
            {
                var query = db.Books.AsNoTracking().AsQueryable();

                if (hideFrozen)
                    query = query.Where(b => !b.IsFrozen);

                if (bookIds != null)
                {
                    var ids = bookIds.ToList();
                    if (ids.Count == 0)
                        return new List<BookViewModel>();
                    query = query.Where(b => ids.Contains(b.BookId));
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var s = search.Trim();
                    query = query.Where(b =>
                        b.Title.Contains(s)
                        || db.Users.Any(u => u.UserId == b.AuthorId
                            && (u.DisplayName.Contains(s) || u.Login.Contains(s))));
                }

                if (genreId.HasValue && genreId.Value > 0)
                {
                    var gid = genreId.Value;
                    query = query.Where(b => b.Genres.Any(g => g.GenreId == gid));
                }

                var rows = query.Select(b => new
                {
                    b.BookId,
                    b.Title,
                    b.Description,
                    b.CoverPath,
                    b.AuthorId,
                    b.IsFrozen,
                    b.CreatedAt,
                    AuthorName = b.Users.DisplayName
                }).ToList();

                var ratings = GetAverageRatings(db, rows.Select(r => r.BookId));
                var list = rows.Select(r =>
                {
                    ratings.TryGetValue(r.BookId, out var avg);
                    return new BookViewModel
                    {
                        Book = new Books
                        {
                            BookId = r.BookId,
                            Title = r.Title,
                            Description = r.Description,
                            CoverPath = r.CoverPath,
                            AuthorId = r.AuthorId,
                            IsFrozen = r.IsFrozen,
                            CreatedAt = r.CreatedAt
                        },
                        AuthorName = r.AuthorName ?? "—",
                        AverageRating = avg,
                        GenreNames = string.Empty
                    };
                }).ToList();

                switch (sortBy)
                {
                    case "rating":
                        return list.OrderByDescending(x => x.AverageRating).ThenBy(x => x.Book.Title).ToList();
                    default:
                        return list.OrderBy(x => x.Book.Title).ToList();
                }
            });
        }

        public static BookViewModel GetBookHeader(int bookId)
        {
            return DbHelper.Read(db =>
            {
                var row = db.Books.AsNoTracking()
                    .Where(b => b.BookId == bookId)
                    .Select(b => new
                    {
                        b.BookId,
                        b.Title,
                        b.Description,
                        b.CoverPath,
                        b.AuthorId,
                        b.IsFrozen,
                        b.CreatedAt,
                        AuthorName = b.Users.DisplayName,
                        GenreNames = b.Genres.Select(g => g.GenreName),
                        GenreIds = b.Genres.Select(g => g.GenreId)
                    })
                    .FirstOrDefault();

                if (row == null) return null;

                var ratings = GetAverageRatings(db, new[] { bookId });
                ratings.TryGetValue(bookId, out var avg);

                return new BookViewModel
                {
                    Book = new Books
                    {
                        BookId = row.BookId,
                        Title = row.Title,
                        Description = row.Description,
                        CoverPath = row.CoverPath,
                        AuthorId = row.AuthorId,
                        IsFrozen = row.IsFrozen,
                        CreatedAt = row.CreatedAt
                    },
                    AuthorName = row.AuthorName ?? "—",
                    AverageRating = avg,
                    GenreNames = string.Join(", ", row.GenreNames),
                    GenreIds = row.GenreIds.ToList()
                };
            });
        }

        public static string GetBookContent(int bookId)
        {
            return DbHelper.Read(db => db.Books.AsNoTracking()
                .Where(b => b.BookId == bookId)
                .Select(b => b.ContentText)
                .FirstOrDefault());
        }

        public static BookViewModel GetBook(int bookId)
        {
            var header = GetBookHeader(bookId);
            if (header == null) return null;
            header.Book.ContentText = GetBookContent(bookId);
            return header;
        }

        public static List<Books> GetFrozenBookSummaries()
        {
            return DbHelper.Read(db => db.Books.AsNoTracking()
                .Where(b => b.IsFrozen)
                .OrderBy(b => b.Title)
                .Select(b => new { b.BookId, b.Title })
                .AsEnumerable()
                .Select(b => new Books { BookId = b.BookId, Title = b.Title })
                .ToList());
        }

        public static List<Books> GetAuthorBooks(int authorId, bool includeFrozen)
        {
            return DbHelper.Read(db =>
            {
                var q = db.Books.AsNoTracking()
                    .Where(b => b.AuthorId == authorId);
                if (!includeFrozen)
                    q = q.Where(b => !b.IsFrozen);

                return q.OrderByDescending(b => b.CreatedAt)
                    .Select(b => new
                    {
                        b.BookId,
                        b.Title,
                        b.Description,
                        b.CoverPath,
                        b.AuthorId,
                        b.IsFrozen,
                        b.CreatedAt
                    })
                    .AsEnumerable()
                    .Select(b => new Books
                    {
                        BookId = b.BookId,
                        Title = b.Title,
                        Description = b.Description,
                        CoverPath = b.CoverPath,
                        AuthorId = b.AuthorId,
                        IsFrozen = b.IsFrozen,
                        CreatedAt = b.CreatedAt
                    })
                    .ToList();
            });
        }

        public static List<Genres> GetGenres()
        {
            if (_genresCache != null)
                return _genresCache;

            _genresCache = DbHelper.Read(db => db.Genres.AsNoTracking().OrderBy(g => g.GenreName).ToList());
            return _genresCache;
        }

        /// <summary>Книга для редактирования автором. null — не найдена или чужая.</summary>
        public static BookViewModel GetAuthorBookForEdit(int bookId, int authorId)
        {
            if (bookId <= 0 || authorId <= 0)
                return null;

            return DbHelper.Read(db =>
            {
                var row = db.Books.AsNoTracking()
                    .Where(b => b.BookId == bookId && b.AuthorId == authorId)
                    .Select(b => new
                    {
                        b.BookId,
                        b.Title,
                        b.Description,
                        b.CoverPath,
                        b.AuthorId,
                        b.IsFrozen,
                        b.CreatedAt,
                        GenreIds = b.Genres.Select(g => g.GenreId)
                    })
                    .FirstOrDefault();

                if (row == null)
                    return null;

                return new BookViewModel
                {
                    Book = new Books
                    {
                        BookId = row.BookId,
                        Title = row.Title,
                        Description = row.Description,
                        CoverPath = row.CoverPath,
                        AuthorId = row.AuthorId,
                        IsFrozen = row.IsFrozen,
                        CreatedAt = row.CreatedAt
                    },
                    GenreIds = row.GenreIds.ToList()
                };
            });
        }

        #endregion

        #region Reviews

        public static List<BookReviewItem> GetBookReviewItems(int bookId)
        {
            return DbHelper.Read(db =>
            {
                var prefix = AppConstants.FrozenReviewPrefix;
                return db.Reviews.AsNoTracking()
                    .Where(r => r.BookId == bookId
                        && (r.ReviewText == null || !r.ReviewText.StartsWith(prefix)))
                    .OrderByDescending(r => r.CreatedAt)
                    .Select(r => new BookReviewItem
                    {
                        ReviewId = r.ReviewId,
                        UserDisplayName = r.Users.DisplayName,
                        Rating = r.Rating,
                        ReviewText = r.ReviewText,
                        CreatedAt = r.CreatedAt
                    })
                    .ToList();
            });
        }

        public static List<UserReviewItem> GetUserReviewItems(int userId)
        {
            return DbHelper.Read(db =>
            {
                var prefix = AppConstants.FrozenReviewPrefix;
                return db.Reviews.AsNoTracking()
                    .Where(r => r.UserId == userId
                        && (r.ReviewText == null || !r.ReviewText.StartsWith(prefix)))
                    .OrderByDescending(r => r.CreatedAt)
                    .Select(r => new UserReviewItem
                    {
                        BookTitle = r.Books.Title,
                        Rating = r.Rating,
                        ReviewText = r.ReviewText,
                        CreatedAt = r.CreatedAt
                    })
                    .ToList();
            });
        }

        public static bool IsFrozenReview(Reviews r)
        {
            return r.ReviewText != null && r.ReviewText.StartsWith(AppConstants.FrozenReviewPrefix, StringComparison.Ordinal);
        }

        public static string AddReview(int bookId, int userId, int rating, string text)
        {
            if (rating < 1 || rating > 5)
                return "Выберите оценку от 1 до 5.";

            text = string.IsNullOrWhiteSpace(text) ? "—" : text.Trim();
            if (text.Length > 8000)
                text = text.Substring(0, 8000);

            return DbHelper.TryExecute("Сохранение отзыва", db =>
            {
                var now = DateTime.Now;
                var updated = db.Database.ExecuteSqlCommand(
                    @"UPDATE dbo.Reviews
                      SET Rating = @p2, ReviewText = @p3, CreatedAt = @p4
                      WHERE BookId = @p0 AND UserId = @p1
                        AND (ReviewText IS NULL OR ReviewText NOT LIKE @p5)",
                    bookId, userId, rating, text, now, FrozenPattern);

                if (updated == 0)
                {
                    if (db.Database.SqlQuery<int>(
                        @"SELECT COUNT(1) FROM dbo.Reviews
                          WHERE BookId = @p0 AND UserId = @p1 AND ReviewText LIKE @p2",
                        bookId, userId, FrozenPattern).First() > 0)
                        return "Ваш отзыв заморожен и не может быть изменён.";

                    db.Database.ExecuteSqlCommand(
                        @"INSERT INTO dbo.Reviews (BookId, UserId, Rating, ReviewText, CreatedAt)
                          VALUES (@p0, @p1, @p2, @p3, @p4)",
                        bookId, userId, rating, text, now);
                }

                return null;
            });
        }

        public static double GetBookAverageRating(int bookId)
        {
            return DbHelper.Read(db =>
            {
                var ratings = GetAverageRatings(db, new[] { bookId });
                return ratings.TryGetValue(bookId, out var avg) ? avg : 0;
            });
        }

        public static string FreezeReview(int reviewId)
        {
            var prefix = AppConstants.FrozenReviewPrefix;
            return DbHelper.TryExecute("Заморозка отзыва", db =>
            {
                var updated = db.Database.ExecuteSqlCommand(
                    @"UPDATE dbo.Reviews
                      SET ReviewText = @p1 + ReviewText
                      WHERE ReviewId = @p0
                        AND (ReviewText IS NULL OR ReviewText NOT LIKE @p2)",
                    reviewId, prefix, FrozenPattern);
                return updated == 0 ? "Отзыв не найден или уже заморожен." : null;
            });
        }

        public static string UnfreezeReview(int reviewId)
        {
            var prefix = AppConstants.FrozenReviewPrefix;
            return DbHelper.TryExecute("Разморозка отзыва", db =>
            {
                var updated = db.Database.ExecuteSqlCommand(
                    @"UPDATE dbo.Reviews
                      SET ReviewText = SUBSTRING(ReviewText, @p1 + 1, LEN(ReviewText))
                      WHERE ReviewId = @p0 AND ReviewText LIKE @p2",
                    reviewId, prefix.Length, FrozenPattern);
                return updated == 0 ? "Отзыв не найден." : null;
            });
        }

        private static Dictionary<int, double> GetAverageRatings(BookAppEntities db, IEnumerable<int> bookIds)
        {
            var ids = bookIds.Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<int, double>();

            var prefix = AppConstants.FrozenReviewPrefix;
            return db.Reviews.AsNoTracking()
                .Where(r => ids.Contains(r.BookId)
                    && (r.ReviewText == null || !r.ReviewText.StartsWith(prefix)))
                .GroupBy(r => r.BookId)
                .Select(g => new { BookId = g.Key, Avg = g.Average(r => (double)r.Rating) })
                .ToDictionary(x => x.BookId, x => x.Avg);
        }

        #endregion

        #region Reading lists

        public static string AddToReadingList(int userId, int bookId, string section)
        {
            section = AppConstants.NormalizeReadingSection(section);
            if (section == null)
                return "Выберите раздел: " + string.Join(", ", AppConstants.ReadingSections.Select(s => s.Label)) + ".";

            if (userId <= 0 || bookId <= 0)
                return "Некорректные данные.";

            return DbHelper.TryExecute("Добавление в список", db =>
            {
                if (db.Database.SqlQuery<int>(
                    "SELECT COUNT(1) FROM dbo.Books WHERE BookId = @p0 AND IsFrozen = 1", bookId).First() > 0)
                    return "Эта книга заморожена и недоступна для чтения.";

                var now = DateTime.Now;
                var updated = db.Database.ExecuteSqlCommand(
                    @"UPDATE dbo.ReadingLists SET Section = @p2, AddedAt = @p3
                      WHERE UserId = @p0 AND BookId = @p1",
                    userId, bookId, section, now);

                if (updated == 0)
                {
                    db.Database.ExecuteSqlCommand(
                        @"INSERT INTO dbo.ReadingLists (UserId, BookId, Section, AddedAt)
                          VALUES (@p0, @p1, @p2, @p3)",
                        userId, bookId, section, now);
                }

                return null;
            });
        }

        public static string MoveReadingListItem(int readingListId, string section)
        {
            section = AppConstants.NormalizeReadingSection(section);
            if (section == null)
                return "Выберите раздел списка.";

            return DbHelper.TryExecute("Перемещение в списке", db =>
            {
                var updated = db.Database.ExecuteSqlCommand(
                    @"UPDATE dbo.ReadingLists SET Section = @p1, AddedAt = @p2
                      WHERE ReadingListId = @p0",
                    readingListId, section, DateTime.Now);
                return updated == 0 ? "Запись не найдена." : null;
            });
        }

        public static List<int> GetReadingListBookIds(int userId, string section)
        {
            section = AppConstants.NormalizeReadingSection(section) ?? section;
            return DbHelper.Read(db => db.ReadingLists.AsNoTracking()
                .Where(r => r.UserId == userId && r.Section == section)
                .Select(r => r.BookId)
                .ToList());
        }

        public static Dictionary<int, int> GetReadingListEntries(int userId, string section)
        {
            section = AppConstants.NormalizeReadingSection(section) ?? section;
            return DbHelper.Read(db => db.ReadingLists.AsNoTracking()
                .Where(r => r.UserId == userId && r.Section == section)
                .ToDictionary(r => r.BookId, r => r.ReadingListId));
        }

        #endregion

        #region Complaints & requests

        public static string AddComplaint(int userId, string targetType, int targetId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return "Укажите причину жалобы.";

            var dbTargetType = AppConstants.NormalizeComplaintTargetType(targetType);

            return DbHelper.TryExecute("Отправка жалобы", db =>
            {
                db.Database.ExecuteSqlCommand(
                    @"INSERT INTO dbo.Complaints (UserId, TargetType, TargetId, Reason, CreatedAt)
                      VALUES (@p0, @p1, @p2, @p3, @p4)",
                    userId, dbTargetType, targetId, reason.Trim(), DateTime.Now);
                return null;
            });
        }

        public static RoleRequests GetLatestRoleRequest(int userId)
        {
            if (userId <= 0)
                return null;

            return DbHelper.Read(db => db.RoleRequests.AsNoTracking()
                .Where(r => r.UserId == userId)
                .OrderByDescending(r => r.RequestedAt)
                .FirstOrDefault());
        }

        public static string FormatRoleRequestStatus(string status)
        {
            if (string.IsNullOrEmpty(status))
                return "—";

            switch (status)
            {
                case AppConstants.StatusPending:
                    return "На рассмотрении";
                case AppConstants.StatusApproved:
                    return "Одобрена";
                case AppConstants.StatusRejected:
                    return "Отклонена";
                default:
                    return status;
            }
        }

        public static string RequestAuthorRole(int userId)
        {
            return DbHelper.TryExecute("Заявка на роль автора", db =>
            {
                if (db.Database.SqlQuery<int>(
                    @"SELECT COUNT(1) FROM dbo.RoleRequests
                      WHERE UserId = @p0 AND RequestStatus = @p1",
                    userId, AppConstants.StatusPending).First() > 0)
                    return null;

                db.Database.ExecuteSqlCommand(
                    @"INSERT INTO dbo.RoleRequests (UserId, RequestStatus, RequestedAt)
                      VALUES (@p0, @p1, @p2)",
                    userId, AppConstants.StatusPending, DateTime.Now);
                return null;
            });
        }

        public static string SubmitUnfreezeRequest(int userId, string targetType, int targetId, string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return "Укажите причину.";

            return DbHelper.TryExecute("Заявка на разморозку", db =>
            {
                if (db.Database.SqlQuery<int>(
                    @"SELECT COUNT(1) FROM dbo.UnfreezeRequests
                      WHERE UserId = @p0 AND TargetType = @p1 AND TargetId = @p2 AND RequestStatus = @p3",
                    userId, targetType, targetId, AppConstants.StatusPending).First() > 0)
                    return null;

                db.Database.ExecuteSqlCommand(
                    @"INSERT INTO dbo.UnfreezeRequests
                      (UserId, TargetType, TargetId, Reason, RequestStatus, CreatedAt)
                      VALUES (@p0, @p1, @p2, @p3, @p4, @p5)",
                    userId, targetType, targetId, reason.Trim(),
                    AppConstants.StatusPending, DateTime.Now);
                return null;
            });
        }

        public static string GetFreezeReasonForUser(int userId)
        {
            return DbHelper.Read(db => db.UnfreezeRequests.AsNoTracking()
                .Where(u => u.TargetType == AppConstants.TargetUser && u.TargetId == userId)
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => u.Reason)
                .FirstOrDefault()) ?? "Аккаунт заморожен администратором.";
        }

        #endregion

        #region Books (write)

        public static string SaveBook(Books book, IEnumerable<int> genreIds)
        {
            if (book == null || string.IsNullOrWhiteSpace(book.Title))
                return "Укажите название книги.";
            if (string.IsNullOrWhiteSpace(book.ContentText))
                return "Укажите текст книги.";
            if (book.AuthorId <= 0)
                return "Не удалось определить автора. Выйдите из аккаунта и войдите снова.";

            var ids = (genreIds ?? Enumerable.Empty<int>()).Distinct().Where(id => id > 0).ToList();

            var coverInput = book.CoverPath ?? "";
            if (!string.IsNullOrWhiteSpace(coverInput) && CoverHelper.ResolveCoverPath(coverInput) == null)
            {
                return "Файл обложки не найден. Нажмите «Обзор…» и выберите изображение с компьютера.";
            }

            return DbHelper.TryExecute("Сохранение книги", db =>
            {
                using (var tx = db.Database.BeginTransaction())
                {
                    try
                    {
                        var now = DateTime.Now;
                        var title = book.Title.Trim();
                        var desc = book.Description ?? "";
                        var cover = string.IsNullOrWhiteSpace(coverInput)
                            ? ""
                            : (CoverHelper.ResolveCoverPath(coverInput) ?? coverInput.Trim());
                        var content = book.ContentText ?? "";
                        int bookId;

                        if (book.BookId == 0)
                        {
                            var newId = db.Database.SqlQuery<int?>(
                                @"INSERT INTO dbo.Books (Title, Description, CoverPath, ContentText, AuthorId, IsFrozen, CreatedAt)
                                  OUTPUT INSERTED.BookId
                                  VALUES (@p0, @p1, @p2, @p3, @p4, @p5, @p6)",
                                title, desc, cover, content, book.AuthorId, book.IsFrozen, now)
                                .FirstOrDefault();

                            if (!newId.HasValue || newId.Value <= 0)
                            {
                                tx.Rollback();
                                return "Не удалось сохранить книгу в базе данных.";
                            }

                            bookId = newId.Value;
                        }
                        else
                        {
                            bookId = book.BookId;
                            var updated = db.Database.ExecuteSqlCommand(
                                @"UPDATE dbo.Books
                                  SET Title = @p1, Description = @p2, CoverPath = @p3, ContentText = @p4, IsFrozen = @p5
                                  WHERE BookId = @p0 AND AuthorId = @p6",
                                bookId, title, desc, cover, content, book.IsFrozen, book.AuthorId);

                            if (updated == 0)
                            {
                                tx.Rollback();
                                return "Книга не найдена или вы не являетесь её автором.";
                            }
                        }

                        db.Database.ExecuteSqlCommand(
                            "DELETE FROM dbo.BookGenres WHERE BookId = @p0", bookId);

                        foreach (var gid in ids)
                        {
                            db.Database.ExecuteSqlCommand(
                                "INSERT INTO dbo.BookGenres (BookId, GenreId) VALUES (@p0, @p1)",
                                bookId, gid);
                        }

                        if (!string.IsNullOrWhiteSpace(cover))
                        {
                            try
                            {
                                var stored = CoverHelper.ImportToAppStorage(cover, bookId);
                                if (stored != null)
                                {
                                    db.Database.ExecuteSqlCommand(
                                        "UPDATE dbo.Books SET CoverPath = @p1 WHERE BookId = @p0",
                                        bookId, stored);
                                    book.CoverPath = stored;
                                }
                            }
                            catch
                            {
                                // Обложка не скопировалась — книга всё равно сохраняется с исходным путём.
                            }
                        }

                        book.BookId = bookId;
                        tx.Commit();
                        return null;
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            });
        }

        public static string SetBookFrozen(int bookId, bool frozen)
        {
            return DbHelper.TryExecute("Изменение статуса книги", db =>
            {
                var n = db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.Books SET IsFrozen = @p1 WHERE BookId = @p0", bookId, frozen);
                return n == 0 ? "Книга не найдена." : null;
            });
        }

        public static string SetAuthorBookFrozen(int bookId, int authorId, bool frozen)
        {
            if (bookId <= 0 || authorId <= 0)
                return "Книга не найдена.";

            return DbHelper.TryExecute("Изменение статуса книги", db =>
            {
                var n = db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.Books SET IsFrozen = @p2 WHERE BookId = @p0 AND AuthorId = @p1",
                    bookId, authorId, frozen);
                return n == 0 ? "Книга не найдена или вы не являетесь её автором." : null;
            });
        }

        public static string DeleteAuthorBook(int bookId, int authorId)
        {
            if (bookId <= 0 || authorId <= 0)
                return "Книга не найдена.";

            return DbHelper.TryExecute("Удаление книги", db =>
            {
                using (var tx = db.Database.BeginTransaction())
                {
                    try
                    {
                        var owned = db.Database.SqlQuery<int>(
                            "SELECT COUNT(1) FROM dbo.Books WHERE BookId = @p0 AND AuthorId = @p1",
                            bookId, authorId).First();
                        if (owned == 0)
                        {
                            tx.Rollback();
                            return "Книга не найдена или вы не являетесь её автором.";
                        }

                        db.Database.ExecuteSqlCommand("DELETE FROM dbo.BookGenres WHERE BookId = @p0", bookId);
                        db.Database.ExecuteSqlCommand("DELETE FROM dbo.ReadingLists WHERE BookId = @p0", bookId);
                        db.Database.ExecuteSqlCommand("DELETE FROM dbo.Reviews WHERE BookId = @p0", bookId);
                        db.Database.ExecuteSqlCommand("DELETE FROM dbo.Targets WHERE BookId = @p0", bookId);
                        db.Database.ExecuteSqlCommand(
                            "DELETE FROM dbo.Complaints WHERE TargetType = @p0 AND TargetId = @p1",
                            AppConstants.TargetBook, bookId);
                        db.Database.ExecuteSqlCommand(
                            "DELETE FROM dbo.UnfreezeRequests WHERE TargetType = @p0 AND TargetId = @p1",
                            AppConstants.TargetBook, bookId);
                        db.Database.ExecuteSqlCommand(
                            "DELETE FROM dbo.Books WHERE BookId = @p0 AND AuthorId = @p1", bookId, authorId);

                        tx.Commit();
                        return null;
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            });
        }

        #endregion

        #region Admin

        public static List<Complaints> GetComplaints()
        {
            return DbHelper.Read(db => db.Complaints.AsNoTracking()
                .Select(c => new
                {
                    c.ComplaintId,
                    c.TargetType,
                    c.TargetId,
                    c.Reason,
                    c.CreatedAt,
                    UserName = c.Users.DisplayName
                })
                .OrderByDescending(c => c.CreatedAt)
                .AsEnumerable()
                .Select(c => new Complaints
                {
                    ComplaintId = c.ComplaintId,
                    TargetType = c.TargetType,
                    TargetId = c.TargetId,
                    Reason = c.Reason,
                    CreatedAt = c.CreatedAt,
                    Users = new Users { DisplayName = c.UserName }
                })
                .ToList());
        }

        public static string ProcessComplaint(int complaintId, bool accept)
        {
            return DbHelper.TryExecute("Обработка жалобы", db =>
            {
                var row = db.Database.SqlQuery<ComplaintRow>(
                    @"SELECT ComplaintId, TargetType, TargetId FROM dbo.Complaints WHERE ComplaintId = @p0",
                    complaintId).FirstOrDefault();

                if (row == null)
                    return "Жалоба не найдена.";

                if (accept)
                {
                    var prefix = AppConstants.FrozenReviewPrefix;
                    switch (row.TargetType)
                    {
                        case AppConstants.TargetBook:
                            db.Database.ExecuteSqlCommand(
                                "UPDATE dbo.Books SET IsFrozen = 1 WHERE BookId = @p0", row.TargetId);
                            break;
                        case AppConstants.TargetUser:
                        case AppConstants.TargetAuthor:
                            db.Database.ExecuteSqlCommand(
                                "UPDATE dbo.Users SET IsFrozen = 1 WHERE UserId = @p0", row.TargetId);
                            break;
                        case AppConstants.TargetReview:
                            db.Database.ExecuteSqlCommand(
                                @"UPDATE dbo.Reviews SET ReviewText = @p1 + ReviewText
                                  WHERE ReviewId = @p0 AND (ReviewText IS NULL OR ReviewText NOT LIKE @p2)",
                                row.TargetId, prefix, FrozenPattern);
                            break;
                    }
                }

                db.Database.ExecuteSqlCommand(
                    "DELETE FROM dbo.Complaints WHERE ComplaintId = @p0", complaintId);
                return null;
            });
        }

        private class ComplaintRow
        {
            public int ComplaintId { get; set; }
            public string TargetType { get; set; }
            public int TargetId { get; set; }
        }

        public static List<UnfreezeRequests> GetUnfreezeRequests(string status = null)
        {
            return DbHelper.Read(db =>
            {
                var q = db.UnfreezeRequests.AsNoTracking().AsQueryable();
                if (!string.IsNullOrEmpty(status))
                    q = q.Where(u => u.RequestStatus == status);

                return q.OrderByDescending(u => u.CreatedAt)
                    .Select(u => new
                    {
                        u.UnfreezeId,
                        u.TargetType,
                        u.TargetId,
                        u.Reason,
                        UserName = u.Users.DisplayName
                    })
                    .AsEnumerable()
                    .Select(u => new UnfreezeRequests
                    {
                        UnfreezeId = u.UnfreezeId,
                        TargetType = u.TargetType,
                        TargetId = u.TargetId,
                        Reason = u.Reason,
                        Users = new Users { DisplayName = u.UserName }
                    })
                    .ToList();
            });
        }

        public static string ProcessUnfreezeRequest(int id, bool accept)
        {
            return DbHelper.TryExecute("Обработка заявки на разморозку", db =>
            {
                var row = db.Database.SqlQuery<UnfreezeRow>(
                    @"SELECT UnfreezeId, TargetType, TargetId FROM dbo.UnfreezeRequests WHERE UnfreezeId = @p0",
                    id).FirstOrDefault();

                if (row == null)
                    return "Заявка не найдена.";

                var status = accept ? AppConstants.StatusApproved : AppConstants.StatusRejected;
                db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.UnfreezeRequests SET RequestStatus = @p1 WHERE UnfreezeId = @p0",
                    id, status);

                if (accept)
                {
                    switch (row.TargetType)
                    {
                        case AppConstants.TargetBook:
                            db.Database.ExecuteSqlCommand(
                                "UPDATE dbo.Books SET IsFrozen = 0 WHERE BookId = @p0", row.TargetId);
                            break;
                        case AppConstants.TargetUser:
                            db.Database.ExecuteSqlCommand(
                                "UPDATE dbo.Users SET IsFrozen = 0 WHERE UserId = @p0", row.TargetId);
                            break;
                    }
                }

                return null;
            });
        }

        private class UnfreezeRow
        {
            public int UnfreezeId { get; set; }
            public string TargetType { get; set; }
            public int TargetId { get; set; }
        }

        public static List<RoleRequests> GetRoleRequests(string status = null)
        {
            return DbHelper.Read(db =>
            {
                var q = db.RoleRequests.AsNoTracking().AsQueryable();
                if (!string.IsNullOrEmpty(status))
                    q = q.Where(r => r.RequestStatus == status);

                return q.OrderByDescending(r => r.RequestedAt)
                    .Select(r => new
                    {
                        r.RequestId,
                        r.RequestStatus,
                        r.RequestedAt,
                        UserName = r.Users.DisplayName
                    })
                    .AsEnumerable()
                    .Select(r => new RoleRequests
                    {
                        RequestId = r.RequestId,
                        RequestStatus = r.RequestStatus,
                        RequestedAt = r.RequestedAt,
                        Users = new Users { DisplayName = r.UserName }
                    })
                    .ToList();
            });
        }

        public static string ProcessRoleRequest(int requestId, bool accept)
        {
            return DbHelper.TryExecute("Обработка заявки на роль", db =>
            {
                var userId = db.Database.SqlQuery<int?>(
                    "SELECT UserId FROM dbo.RoleRequests WHERE RequestId = @p0", requestId).FirstOrDefault();

                if (!userId.HasValue)
                    return "Заявка не найдена.";

                var status = accept ? AppConstants.StatusApproved : AppConstants.StatusRejected;
                db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.RoleRequests SET RequestStatus = @p1 WHERE RequestId = @p0",
                    requestId, status);

                if (accept)
                {
                    var authorRoleId = db.Roles.AsNoTracking().ToList()
                        .Where(r =>
                        {
                            var name = (r.RoleName ?? "").ToLowerInvariant();
                            return name.Contains("автор") || name.Contains("author");
                        })
                        .Select(r => r.RoleId)
                        .FirstOrDefault();

                    if (authorRoleId > 0)
                    {
                        db.Database.ExecuteSqlCommand(
                            "UPDATE dbo.Users SET RoleId = @p1 WHERE UserId = @p0",
                            userId.Value, authorRoleId);
                    }
                }

                return null;
            });
        }

        public static List<Users> GetUsers()
        {
            return DbHelper.Read(db => db.Users.AsNoTracking()
                .Select(u => new
                {
                    u.UserId,
                    u.DisplayName,
                    u.Login,
                    u.IsFrozen,
                    RoleName = u.Roles.RoleName
                })
                .OrderBy(u => u.DisplayName)
                .AsEnumerable()
                .Select(u => new Users
                {
                    UserId = u.UserId,
                    DisplayName = u.DisplayName,
                    Login = u.Login,
                    IsFrozen = u.IsFrozen,
                    Roles = new Roles { RoleName = u.RoleName }
                })
                .ToList());
        }

        public static List<Roles> GetRoles()
        {
            return DbHelper.Read(db => db.Roles.AsNoTracking().OrderBy(r => r.RoleName).ToList());
        }

        public static string SetUserRole(int userId, int roleId)
        {
            return DbHelper.TryExecute("Смена роли", db =>
            {
                var n = db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.Users SET RoleId = @p1 WHERE UserId = @p0", userId, roleId);
                return n == 0 ? "Пользователь не найден." : null;
            });
        }

        public static string SetUserPassword(int userId, string password)
        {
            if (string.IsNullOrEmpty(password))
                return "Пароль не может быть пустым.";

            return DbHelper.TryExecute("Смена пароля", db =>
            {
                var n = db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.Users SET PasswordHash = @p1 WHERE UserId = @p0",
                    userId, PasswordHelper.Hash(password));
                return n == 0 ? "Пользователь не найден." : null;
            });
        }

        public static string SetUserFrozen(int userId, bool frozen)
        {
            return DbHelper.TryExecute("Изменение статуса пользователя", db =>
            {
                var n = db.Database.ExecuteSqlCommand(
                    "UPDATE dbo.Users SET IsFrozen = @p1 WHERE UserId = @p0", userId, frozen);
                return n == 0 ? "Пользователь не найден." : null;
            });
        }

        public static Users RefreshUser(int userId)
        {
            return DbHelper.Read(db =>
            {
                var user = db.Users.AsNoTracking().FirstOrDefault(u => u.UserId == userId);
                return CloneUser(user);
            });
        }

        public static List<Reviews> GetFrozenReviews()
        {
            return DbHelper.Read(db =>
            {
                var prefix = AppConstants.FrozenReviewPrefix;
                return db.Reviews.AsNoTracking()
                    .Where(r => r.ReviewText != null && r.ReviewText.StartsWith(prefix))
                    .Select(r => new
                    {
                        r.ReviewId,
                        BookTitle = r.Books.Title,
                        UserName = r.Users.DisplayName
                    })
                    .AsEnumerable()
                    .Select(r => new Reviews
                    {
                        ReviewId = r.ReviewId,
                        Books = new Books { Title = r.BookTitle },
                        Users = new Users { DisplayName = r.UserName }
                    })
                    .ToList();
            });
        }

        #endregion
    }
}
