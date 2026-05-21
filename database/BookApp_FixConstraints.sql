-- Согласование CHECK-ограничений с приложением YP01
USE BookApp;
GO

-- Списки чтения: wishlist, reading, finished, abandoned
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK__ReadingLi__Secti__534D60F1')
    ALTER TABLE dbo.ReadingLists DROP CONSTRAINT CK__ReadingLi__Secti__534D60F1;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_ReadingLists_Section')
    ALTER TABLE dbo.ReadingLists ADD CONSTRAINT CK_ReadingLists_Section
        CHECK (Section IN (N'wishlist', N'reading', N'finished', N'abandoned'));
GO

-- Жалобы: Book, Review, User (User = жалоба на автора/пользователя)
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK__Complaint__Targe__59063A47')
    ALTER TABLE dbo.Complaints DROP CONSTRAINT CK__Complaint__Targe__59063A47;
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Complaints_TargetType')
    ALTER TABLE dbo.Complaints ADD CONSTRAINT CK_Complaints_TargetType
        CHECK (TargetType IN (N'Book', N'Review', N'User'));
GO

PRINT N'Ограничения BookApp обновлены.';
GO
