-- ЗнайДе: 02 / Дев'ять таблиць. SQL Server 2019+.
-- Усі дати й час у БД — UTC. Видалення історичних записів не виконуємо каскадно.
USE [ZnaiDeDB];
GO

IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        UserId          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
        DisplayName     NVARCHAR(100) NOT NULL,
        Email           NVARCHAR(255) NOT NULL,
        PasswordHash    NVARCHAR(500) NOT NULL,
        Role            NVARCHAR(10) NOT NULL CONSTRAINT DF_Users_Role DEFAULT N'User',
        IsBlocked       BIT NOT NULL CONSTRAINT DF_Users_IsBlocked DEFAULT (0),
        EmailConfirmed      BIT NOT NULL CONSTRAINT DF_Users_EmailConfirmed DEFAULT (0),
        EmailCodeProtected  NVARCHAR(1024) NULL,
        EmailCodeExpiresAt  DATETIME2(0) NULL,
        EmailCodeSentAt     DATETIME2(0) NULL,
        EmailCodeAttempts   INT NOT NULL CONSTRAINT DF_Users_EmailCodeAttempts DEFAULT (0),
        ResetCodeProtected NVARCHAR(1024) NULL,
        ResetCodeExpiresAt DATETIME2(0) NULL,
        ResetCodeSentAt DATETIME2(0) NULL,
        ResetCodeAttempts INT NOT NULL CONSTRAINT DF_Users_ResetCodeAttempts DEFAULT (0),
        AuthVersion INT NOT NULL CONSTRAINT DF_Users_AuthVersion DEFAULT (1),
        Phone NVARCHAR(25) NULL,
        AvatarData VARBINARY(MAX) NULL,
        AvatarContentType NVARCHAR(20) NULL,
        CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT CK_Users_DisplayName CHECK (LEN(LTRIM(RTRIM(DisplayName))) >= 2),
        CONSTRAINT CK_Users_Role CHECK (Role IN (N'User', N'Admin')),
        CONSTRAINT CK_Users_Email CHECK (LEN(LTRIM(RTRIM(Email))) > 3)
    );
END;
GO

IF OBJECT_ID(N'dbo.Categories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Categories (
        CategoryId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Categories PRIMARY KEY,
        Name         NVARCHAR(100) NOT NULL,
        IsActive     BIT NOT NULL CONSTRAINT DF_Categories_IsActive DEFAULT (1),
        CONSTRAINT CK_Categories_Name CHECK (LEN(LTRIM(RTRIM(Name))) > 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.Locations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Locations (
        LocationId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Locations PRIMARY KEY,
        District     NVARCHAR(100) NOT NULL,
        Name         NVARCHAR(150) NOT NULL,
        IsActive     BIT NOT NULL CONSTRAINT DF_Locations_IsActive DEFAULT (1),
        CONSTRAINT CK_Locations_District CHECK (LEN(LTRIM(RTRIM(District))) > 0),
        CONSTRAINT CK_Locations_Name CHECK (LEN(LTRIM(RTRIM(Name))) > 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.Listings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Listings (
        ListingId       INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Listings PRIMARY KEY,
        AuthorId        INT NOT NULL,
        CategoryId      INT NOT NULL,
        LocationId      INT NOT NULL,
        Type            NVARCHAR(10) NOT NULL,
        Title           NVARCHAR(150) NOT NULL,
        Description     NVARCHAR(2000) NOT NULL,
        PlaceDetails    NVARCHAR(250) NULL,
        EventDate       DATE NOT NULL,
        Latitude        DECIMAL(9,6) NULL,
        Longitude       DECIMAL(9,6) NULL,
        Status          NVARCHAR(12) NOT NULL CONSTRAINT DF_Listings_Status DEFAULT N'Active',
        ClosedReason    NVARCHAR(30) NULL,
        ClosedAt        DATETIME2(0) NULL,
        CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_Listings_CreatedAt DEFAULT SYSUTCDATETIME(),
        UpdatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_Listings_UpdatedAt DEFAULT SYSUTCDATETIME(),
        ReportStatus     NVARCHAR(12) NOT NULL CONSTRAINT DF_Listings_ReportStatus DEFAULT N'None',
        ReportReason     NVARCHAR(24) NULL,
        ReportNote       NVARCHAR(500) NULL,
        ReportedById     INT NULL,
        ReportedAt       DATETIME2(0) NULL,
        ReportReviewedById INT NULL,
        ReportReviewedAt DATETIME2(0) NULL,
        CONSTRAINT FK_Listings_Users FOREIGN KEY (AuthorId) REFERENCES dbo.Users(UserId),
        CONSTRAINT FK_Listings_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories(CategoryId),
        CONSTRAINT FK_Listings_Locations FOREIGN KEY (LocationId) REFERENCES dbo.Locations(LocationId),
        CONSTRAINT FK_Listings_ReportedBy FOREIGN KEY (ReportedById) REFERENCES dbo.Users(UserId),
        CONSTRAINT FK_Listings_ReportReviewedBy FOREIGN KEY (ReportReviewedById) REFERENCES dbo.Users(UserId),
        CONSTRAINT CK_Listings_ReportStatus CHECK (ReportStatus IN (N'None', N'Pending', N'Dismissed', N'Actioned')),
        CONSTRAINT CK_Listings_ReportReason CHECK (ReportReason IS NULL OR ReportReason IN
            (N'Spam', N'Fraud', N'Abuse', N'Other')),
        CONSTRAINT CK_Listings_ReportFields CHECK (
            (ReportStatus = N'None' AND ReportReason IS NULL AND ReportNote IS NULL
                AND ReportedById IS NULL AND ReportedAt IS NULL
                AND ReportReviewedById IS NULL AND ReportReviewedAt IS NULL)
            OR (ReportStatus = N'Pending' AND ReportReason IS NOT NULL
                AND ReportedById IS NOT NULL AND ReportedAt IS NOT NULL
                AND ReportReviewedById IS NULL AND ReportReviewedAt IS NULL)
            OR (ReportStatus IN (N'Dismissed', N'Actioned') AND ReportReason IS NOT NULL
                AND ReportedById IS NOT NULL AND ReportedAt IS NOT NULL
                AND ReportReviewedById IS NOT NULL AND ReportReviewedAt IS NOT NULL)
        ),
        CONSTRAINT CK_Listings_Type CHECK (Type IN (N'Lost', N'Found')),
        CONSTRAINT CK_Listings_Title CHECK (LEN(LTRIM(RTRIM(Title))) > 0),
        CONSTRAINT CK_Listings_Description CHECK (LEN(LTRIM(RTRIM(Description))) > 0),
        CONSTRAINT CK_Listings_Status CHECK (Status IN (N'Active', N'Closed', N'Hidden')),
        CONSTRAINT CK_Listings_ClosedReason CHECK (ClosedReason IS NULL OR ClosedReason IN
            (N'Returned', N'FoundIndependently', N'Withdrawn')),
        CONSTRAINT CK_Listings_Closure CHECK (
            (Status = N'Closed' AND ClosedReason IS NOT NULL AND ClosedAt IS NOT NULL)
            OR (Status IN (N'Active', N'Hidden') AND ClosedReason IS NULL AND ClosedAt IS NULL)
        ),
        CONSTRAINT CK_Listings_Coordinates CHECK (
            (Latitude IS NULL AND Longitude IS NULL)
            OR (Latitude IS NOT NULL AND Longitude IS NOT NULL
                AND Latitude BETWEEN -90 AND 90 AND Longitude BETWEEN -180 AND 180)
        )
    );
END;
GO

IF OBJECT_ID(N'dbo.ListingPhotos', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ListingPhotos (
        PhotoId             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ListingPhotos PRIMARY KEY,
        ListingId           INT NOT NULL,
        StorageKey          NVARCHAR(450) NOT NULL,
        OriginalFileName    NVARCHAR(255) NOT NULL,
        ContentType         NVARCHAR(50) NOT NULL,
        FileSizeBytes       BIGINT NOT NULL,
        IsPrimary           BIT NOT NULL CONSTRAINT DF_ListingPhotos_IsPrimary DEFAULT (0),
        UploadedAt          DATETIME2(0) NOT NULL CONSTRAINT DF_ListingPhotos_UploadedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_ListingPhotos_Listings FOREIGN KEY (ListingId) REFERENCES dbo.Listings(ListingId),
        CONSTRAINT CK_ListingPhotos_FileSize CHECK (FileSizeBytes BETWEEN 1 AND 5242880),
        CONSTRAINT CK_ListingPhotos_ContentType CHECK (ContentType IN
            (N'image/jpeg', N'image/png', N'image/webp'))
    );
END;
GO

IF OBJECT_ID(N'dbo.Applications', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Applications (
        ApplicationId   INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Applications PRIMARY KEY,
        ListingId       INT NOT NULL,
        ApplicantId     INT NOT NULL,
        InitialText     NVARCHAR(1000) NOT NULL,
        Status          NVARCHAR(16) NOT NULL CONSTRAINT DF_Applications_Status DEFAULT N'Pending',
        IsActive        BIT NOT NULL CONSTRAINT DF_Applications_IsActive DEFAULT (1),
        CreatedAt       DATETIME2(0) NOT NULL CONSTRAINT DF_Applications_CreatedAt DEFAULT SYSUTCDATETIME(),
        ReviewedAt      DATETIME2(0) NULL,
        CompletedAt     DATETIME2(0) NULL,
        CONSTRAINT FK_Applications_Listings FOREIGN KEY (ListingId) REFERENCES dbo.Listings(ListingId),
        CONSTRAINT FK_Applications_Users FOREIGN KEY (ApplicantId) REFERENCES dbo.Users(UserId),
        CONSTRAINT UQ_Applications_IdListing UNIQUE (ApplicationId, ListingId),
        CONSTRAINT CK_Applications_InitialText CHECK (LEN(LTRIM(RTRIM(InitialText))) > 0),
        CONSTRAINT CK_Applications_Status CHECK (Status IN
            (N'Pending', N'Accepted', N'Rejected', N'Cancelled', N'Completed')),
        CONSTRAINT CK_Applications_ActiveFlag CHECK (
            (Status IN (N'Pending', N'Accepted') AND IsActive = 1)
            OR (Status IN (N'Rejected', N'Cancelled', N'Completed') AND IsActive = 0)
        )
    );
END;
GO

IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Messages (
        MessageId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Messages PRIMARY KEY,
        ApplicationId  INT NOT NULL,
        SenderId       INT NOT NULL,
        Body           NVARCHAR(2000) NULL,
        SentAt         DATETIME2(0) NOT NULL CONSTRAINT DF_Messages_SentAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_Messages_Applications FOREIGN KEY (ApplicationId) REFERENCES dbo.Applications(ApplicationId),
        CONSTRAINT FK_Messages_Users FOREIGN KEY (SenderId) REFERENCES dbo.Users(UserId),
        CONSTRAINT CK_Messages_Body CHECK (Body IS NULL OR LEN(LTRIM(RTRIM(Body))) > 0)
    );
END;
GO

IF OBJECT_ID(N'dbo.MessageAttachments', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.MessageAttachments (
        AttachmentId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MessageAttachments PRIMARY KEY,
        MessageId         INT NOT NULL,
        StorageKey        NVARCHAR(450) NOT NULL,
        OriginalFileName  NVARCHAR(255) NOT NULL,
        ContentType       NVARCHAR(50) NOT NULL,
        FileSizeBytes     BIGINT NOT NULL,
        UploadedAt        DATETIME2(0) NOT NULL CONSTRAINT DF_MessageAttachments_UploadedAt DEFAULT SYSUTCDATETIME(),
        CONSTRAINT FK_MessageAttachments_Messages FOREIGN KEY (MessageId) REFERENCES dbo.Messages(MessageId),
        CONSTRAINT CK_MessageAttachments_FileSize CHECK (FileSizeBytes BETWEEN 1 AND 5242880),
        CONSTRAINT CK_MessageAttachments_ContentType CHECK (ContentType IN
            (N'image/jpeg', N'image/png', N'image/webp'))
    );
END;
GO

IF OBJECT_ID(N'dbo.[Returns]', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.[Returns] (
        ReturnId             INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Returns PRIMARY KEY,
        ApplicationId        INT NOT NULL,
        ListingId            INT NOT NULL,
        InitiatedByUserId    INT NOT NULL,
        ConfirmedByUserId    INT NULL,
        Status               NVARCHAR(12) NOT NULL CONSTRAINT DF_Returns_Status DEFAULT N'Pending',
        InitiatedAt          DATETIME2(0) NOT NULL CONSTRAINT DF_Returns_InitiatedAt DEFAULT SYSUTCDATETIME(),
        ConfirmedAt          DATETIME2(0) NULL,
        NoticeClaimedAt DATETIME2(0) NULL,
        NoticeSentAt DATETIME2(0) NULL,
        Reminder24ClaimedAt DATETIME2(0) NULL,
        Reminder24SentAt DATETIME2(0) NULL,
        Reminder72ClaimedAt DATETIME2(0) NULL,
        Reminder72SentAt DATETIME2(0) NULL,
        CONSTRAINT UQ_Returns_Application UNIQUE (ApplicationId),
        CONSTRAINT FK_Returns_ApplicationListing FOREIGN KEY (ApplicationId, ListingId)
            REFERENCES dbo.Applications(ApplicationId, ListingId),
        CONSTRAINT FK_Returns_Initiator FOREIGN KEY (InitiatedByUserId) REFERENCES dbo.Users(UserId),
        CONSTRAINT FK_Returns_Confirmer FOREIGN KEY (ConfirmedByUserId) REFERENCES dbo.Users(UserId),
        CONSTRAINT CK_Returns_Status CHECK (Status IN (N'Pending', N'Confirmed', N'Cancelled')),
        CONSTRAINT CK_Returns_Confirmation CHECK (
            (Status = N'Confirmed' AND ConfirmedByUserId IS NOT NULL AND ConfirmedAt IS NOT NULL)
            OR (Status IN (N'Pending', N'Cancelled') AND ConfirmedByUserId IS NULL AND ConfirmedAt IS NULL)
        )
    );
END;
GO

SELECT t.name AS TableName
FROM sys.tables AS t
WHERE t.schema_id = SCHEMA_ID(N'dbo')
ORDER BY t.name;
GO
