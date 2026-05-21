-- Два дополнительных автора для BookApp (роль Author, RoleId = 2)
USE BookApp;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Login = N'ivan_poet')
    INSERT INTO dbo.Users (Login, PasswordHash, Email, DisplayName, RoleId, IsFrozen, CreatedAt)
    VALUES (N'ivan_poet', N'hash_poet', N'ivan@book.com', N'Иван Поэтов', 2, 0, GETDATE());
GO

IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE Login = N'olga_stories')
    INSERT INTO dbo.Users (Login, PasswordHash, Email, DisplayName, RoleId, IsFrozen, CreatedAt)
    VALUES (N'olga_stories', N'hash_stories', N'olga@book.com', N'Ольга Сказкина', 2, 0, GETDATE());
GO

PRINT N'Готово. Авторы: ivan_poet / hash_poet, olga_stories / hash_stories';
GO
