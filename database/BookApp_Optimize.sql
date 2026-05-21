-- =============================================================================
-- BookApp: оптимизация и согласование схемы с приложением YP01
-- Выполните в SSMS на базе BookApp (один раз от имени администратора).
-- =============================================================================

USE BookApp;
GO

-- Индексы для ускорения каталога, отзывов и списков чтения
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reviews_BookId' AND object_id = OBJECT_ID(N'dbo.Reviews'))
    CREATE NONCLUSTERED INDEX IX_Reviews_BookId ON dbo.Reviews (BookId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Reviews_UserId_BookId' AND object_id = OBJECT_ID(N'dbo.Reviews'))
    CREATE NONCLUSTERED INDEX IX_Reviews_UserId_BookId ON dbo.Reviews (UserId, BookId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ReadingLists_UserId_Section' AND object_id = OBJECT_ID(N'dbo.ReadingLists'))
    CREATE NONCLUSTERED INDEX IX_ReadingLists_UserId_Section ON dbo.ReadingLists (UserId, Section) INCLUDE (BookId);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Books_AuthorId' AND object_id = OBJECT_ID(N'dbo.Books'))
    CREATE NONCLUSTERED INDEX IX_Books_AuthorId ON dbo.Books (AuthorId) INCLUDE (Title, IsFrozen, CreatedAt);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Complaints_CreatedAt' AND object_id = OBJECT_ID(N'dbo.Complaints'))
    CREATE NONCLUSTERED INDEX IX_Complaints_CreatedAt ON dbo.Complaints (CreatedAt DESC);
GO

-- Одна книга — одна строка в списке чтения на пользователя (как в приложении)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_ReadingLists_User_Book' AND object_id = OBJECT_ID(N'dbo.ReadingLists'))
BEGIN
    ;WITH d AS (
        SELECT ReadingListId,
               ROW_NUMBER() OVER (PARTITION BY UserId, BookId ORDER BY AddedAt DESC) AS rn
        FROM dbo.ReadingLists
    )
    DELETE FROM dbo.ReadingLists
    WHERE ReadingListId IN (SELECT ReadingListId FROM d WHERE rn > 1);

    CREATE UNIQUE NONCLUSTERED INDEX UX_ReadingLists_User_Book ON dbo.ReadingLists (UserId, BookId);
END
GO

-- Один отзыв на пару пользователь + книга (как в приложении)
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_Reviews_User_Book' AND object_id = OBJECT_ID(N'dbo.Reviews'))
BEGIN
    ;WITH d AS (
        SELECT ReviewId,
               ROW_NUMBER() OVER (
                   PARTITION BY UserId, BookId
                   ORDER BY CASE WHEN ReviewText LIKE N'[ЗАМОРОЖЕНО] %' THEN 1 ELSE 0 END, CreatedAt DESC
               ) AS rn
        FROM dbo.Reviews
    )
    DELETE FROM dbo.Reviews
    WHERE ReviewId IN (SELECT ReviewId FROM d WHERE rn > 1);

    CREATE UNIQUE NONCLUSTERED INDEX UX_Reviews_User_Book ON dbo.Reviews (UserId, BookId);
END
GO

-- Разделы списка чтения должны совпадать с приложением (русские названия).
-- Если INSERT в ReadingLists падает с CHECK constraint — найдите и удалите старое ограничение:
/*
SELECT name, definition FROM sys.check_constraints
WHERE parent_object_id = OBJECT_ID(N'dbo.ReadingLists');

-- Пример (имя ограничения замените на своё):
-- ALTER TABLE dbo.ReadingLists DROP CONSTRAINT CK_ReadingLists_Section;
*/

-- Рекомендация: не хранить огромный текст книги в БД — только путь к файлу.
-- При необходимости перенесите ContentText в файлы и оставьте в CoverPath путь к обложке.

PRINT N'Готово: индексы BookApp созданы или уже существуют.';
GO
