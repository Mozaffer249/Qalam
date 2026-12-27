BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN
    ALTER TABLE [Teachers] ADD [InterviewUnlockCourseScheduleId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN
    ALTER TABLE [Teachers] ADD [InterviewUnlockEnrollmentId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN
    ALTER TABLE [Teachers] ADD [InterviewUnlockSource] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN
    ALTER TABLE [Teachers] ADD [InterviewUnlockedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN
    CREATE INDEX [IX_Teachers_InterviewUnlockCourseScheduleId] ON [Teachers] ([InterviewUnlockCourseScheduleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN

    UPDATE t
    SET t.HasCompletedInterviewSession = 1,
        t.InterviewUnlockSource = p.InterviewUnlockSource,
        t.InterviewUnlockEnrollmentId = p.InterviewUnlockEnrollmentId,
        t.InterviewUnlockCourseScheduleId = p.InterviewUnlockCourseScheduleId,
        t.InterviewUnlockedAt = p.InterviewUnlockedAt
    FROM [Teachers] t
    CROSS APPLY (
        SELECT TOP 1 dp.InterviewUnlockSource, dp.InterviewUnlockEnrollmentId,
                     dp.InterviewUnlockCourseScheduleId, dp.InterviewUnlockedAt
        FROM [teacher].[TeacherDomainPricings] dp
        WHERE dp.TeacherId = t.Id AND dp.HasCompletedInterviewSession = 1
        ORDER BY CASE WHEN dp.InterviewUnlockedAt IS NULL THEN 1 ELSE 0 END, dp.InterviewUnlockedAt, dp.Id
    ) p;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260927162317_GlobalTeacherInterview'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260927162317_GlobalTeacherInterview', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    ALTER TABLE [Refunds] ADD [Destination] int NOT NULL DEFAULT 1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    CREATE TABLE [StudentWallets] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Balance] decimal(18,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [CreatedBy] int NULL,
        [UpdatedBy] int NULL,
        CONSTRAINT [PK_StudentWallets] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_StudentWallets_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [security].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    CREATE TABLE [WalletTransactions] (
        [Id] int NOT NULL IDENTITY,
        [WalletId] int NOT NULL,
        [Type] int NOT NULL,
        [Amount] decimal(18,2) NOT NULL,
        [BalanceAfter] decimal(18,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [PaymentId] int NULL,
        [RefundId] int NULL,
        [EnrollmentId] int NULL,
        [CourseScheduleId] int NULL,
        [ComplaintId] int NULL,
        [Description] nvarchar(300) NULL,
        [ReasonCode] nvarchar(64) NULL,
        [CreatedByUserId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_WalletTransactions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_WalletTransactions_Enrollments_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [course].[Enrollments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WalletTransactions_Payments_PaymentId] FOREIGN KEY ([PaymentId]) REFERENCES [Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WalletTransactions_Refunds_RefundId] FOREIGN KEY ([RefundId]) REFERENCES [Refunds] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_WalletTransactions_StudentWallets_WalletId] FOREIGN KEY ([WalletId]) REFERENCES [StudentWallets] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StudentWallets_UserId] ON [StudentWallets] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    CREATE INDEX [IX_WalletTransactions_EnrollmentId] ON [WalletTransactions] ([EnrollmentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    CREATE INDEX [IX_WalletTransactions_PaymentId] ON [WalletTransactions] ([PaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_WalletTransactions_RefundId] ON [WalletTransactions] ([RefundId]) WHERE [RefundId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_WalletTransactions_Type_PaymentId] ON [WalletTransactions] ([Type], [PaymentId]) WHERE [PaymentId] IS NOT NULL AND [Type] IN (1, 2, 6)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    CREATE INDEX [IX_WalletTransactions_WalletId_CreatedAt] ON [WalletTransactions] ([WalletId], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002010240_AddStudentWallet'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002010240_AddStudentWallet', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    IF SCHEMA_ID(N'finance') IS NULL EXEC(N'CREATE SCHEMA [finance];');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [WalletTransactions] ADD [BalanceBefore] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [WalletTransactions] ADD [PolicyCaseId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [WalletTransactions] ADD [ReversedByTransactionId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [WalletTransactions] ADD [Status] int NOT NULL DEFAULT 1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [TeacherBalanceAdjustments] ADD [PolicyCaseId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [Refunds] ADD [FeeAmount] decimal(18,2) NOT NULL DEFAULT 0.0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [Refunds] ADD [PolicyCaseId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [course].[Enrollments] ADD [PolicyVersionId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [course].[CourseSchedules] ADD [CancellationReason] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [course].[CourseSchedules] ADD [PolicyCaseId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [course].[CourseSchedules] ADD [ReplacesScheduleId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE TABLE [finance].[PolicyVersions] (
        [Id] int NOT NULL IDENTITY,
        [VersionNumber] int NOT NULL,
        [Status] int NOT NULL,
        [EffectiveFrom] datetime2 NULL,
        [EffectiveTo] datetime2 NULL,
        [RulesJson] nvarchar(max) NOT NULL,
        [ChangeNote] nvarchar(500) NULL,
        [PublishedByUserId] int NULL,
        [PublishedAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [CreatedBy] int NULL,
        [UpdatedBy] int NULL,
        CONSTRAINT [PK_PolicyVersions] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE TABLE [finance].[PolicyCases] (
        [Id] int NOT NULL IDENTITY,
        [Kind] int NOT NULL,
        [Status] int NOT NULL,
        [EnrollmentId] int NOT NULL,
        [CourseScheduleId] int NULL,
        [PaymentId] int NULL,
        [RefundId] int NULL,
        [ReplacementScheduleId] int NULL,
        [ComplaintId] int NULL,
        [ReversesCaseId] int NULL,
        [ReversedByCaseId] int NULL,
        [PolicyVersionId] int NULL,
        [RuleSectionJson] nvarchar(max) NULL,
        [InputsJson] nvarchar(max) NULL,
        [ExplanationJson] nvarchar(max) NULL,
        [GrossValue] decimal(18,2) NOT NULL,
        [RefundAmount] decimal(18,2) NOT NULL,
        [FeeAmount] decimal(18,2) NOT NULL,
        [TeacherEarningImpact] decimal(18,2) NOT NULL,
        [PlatformRevenueImpact] decimal(18,2) NOT NULL,
        [Currency] nvarchar(3) NOT NULL,
        [Destination] int NULL,
        [Reason] nvarchar(1000) NULL,
        [ActorUserId] int NULL,
        [ActorRole] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_PolicyCases] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PolicyCases_Enrollments_EnrollmentId] FOREIGN KEY ([EnrollmentId]) REFERENCES [course].[Enrollments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PolicyCases_PolicyVersions_PolicyVersionId] FOREIGN KEY ([PolicyVersionId]) REFERENCES [finance].[PolicyVersions] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_WalletTransactions_PolicyCaseId] ON [WalletTransactions] ([PolicyCaseId]) WHERE [PolicyCaseId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Refunds_PolicyCaseId] ON [Refunds] ([PolicyCaseId]) WHERE [PolicyCaseId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE INDEX [IX_Enrollments_PolicyVersionId] ON [course].[Enrollments] ([PolicyVersionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE INDEX [IX_PolicyCases_CourseScheduleId] ON [finance].[PolicyCases] ([CourseScheduleId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE INDEX [IX_PolicyCases_EnrollmentId] ON [finance].[PolicyCases] ([EnrollmentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PolicyCases_Kind_CourseScheduleId] ON [finance].[PolicyCases] ([Kind], [CourseScheduleId]) WHERE [CourseScheduleId] IS NOT NULL AND [Kind] IN (4, 5, 3, 7)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE INDEX [IX_PolicyCases_Kind_CreatedAt] ON [finance].[PolicyCases] ([Kind], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE INDEX [IX_PolicyCases_PolicyVersionId] ON [finance].[PolicyCases] ([PolicyVersionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE INDEX [IX_PolicyVersions_Status_EffectiveFrom] ON [finance].[PolicyVersions] ([Status], [EffectiveFrom]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PolicyVersions_VersionNumber] ON [finance].[PolicyVersions] ([VersionNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    ALTER TABLE [course].[Enrollments] ADD CONSTRAINT [FK_Enrollments_PolicyVersions_PolicyVersionId] FOREIGN KEY ([PolicyVersionId]) REFERENCES [finance].[PolicyVersions] ([Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    UPDATE [WalletTransactions] SET [BalanceBefore] = [BalanceAfter] - [Amount];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN

    INSERT INTO [finance].[PolicyVersions]
        ([VersionNumber], [Status], [EffectiveFrom], [EffectiveTo], [RulesJson], [ChangeNote], [PublishedAt], [CreatedAt])
    VALUES
        (1, 2, '2000-01-01', NULL, N'{"beforeFirstSession":{"enabled":true,"minHoursBeforeFirstSession":0,"refundPct":100,"fixedFee":0,"destination":"Wallet","autoCancelFutureSessions":true},"afterFirstSession":{"enabled":false,"calculationMethod":"UnusedSessionsCount","refundPct":100,"fixedFee":0,"excludeCompletedSessions":true,"countStudentNoShowAsUsed":true,"destination":"Wallet"},"sessionCancellation":{"enabled":true,"noticeHours":12,"inWindowOutcome":"StudentChoice","lateOutcome":"ConsideredUsed","lateRefundPct":0,"fixedFee":0,"destination":"Wallet"},"teacherNoShow":{"enabled":true,"outcome":"Refund","refundPct":100,"destination":"Wallet","teacherEarningEffect":"Void","teacherPenaltyAmount":0},"studentNoShow":{"enabled":true,"consideredUsed":true,"outcome":"NoRefund","refundPct":0,"destination":"Wallet","teacherEarningEffect":"Keep","allowExceptionRequest":true},"technicalIssue":{"enabled":true,"outcome":"Replacement","refundPct":100,"destination":"Wallet","reportWindowHours":24,"teacherEarningEffect":"Void"},"adminExceptions":{"enabled":true,"allowedActions":["FullRefund","PartialRefund","WalletCredit","Replacement","Reschedule","TeacherEarningAdjustment"],"minReasonLength":10,"maxAmountForAdmin":1000}}', N'Initial policy (v1)', SYSUTCDATETIME(), SYSUTCDATETIME());

    UPDATE [course].[Enrollments]
    SET [PolicyVersionId] = (SELECT TOP 1 [Id] FROM [finance].[PolicyVersions] WHERE [VersionNumber] = 1)
    WHERE [PolicyVersionId] IS NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002163636_AddCancellationRefundPolicy'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002163636_AddCancellationRefundPolicy', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002173721_AddUserNotifications'
)
BEGIN
    CREATE TABLE [messaging].[UserNotifications] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Type] nvarchar(60) NOT NULL,
        [TitleAr] nvarchar(200) NOT NULL,
        [TitleEn] nvarchar(200) NOT NULL,
        [BodyAr] nvarchar(1000) NOT NULL,
        [BodyEn] nvarchar(1000) NOT NULL,
        [DataJson] nvarchar(max) NULL,
        [IsRead] bit NOT NULL,
        [ReadAt] datetime2 NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_UserNotifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_UserNotifications_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [security].[Users] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002173721_AddUserNotifications'
)
BEGIN
    CREATE INDEX [IX_UserNotifications_UserId_IsRead_CreatedAt] ON [messaging].[UserNotifications] ([UserId], [IsRead], [CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002173721_AddUserNotifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002173721_AddUserNotifications', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    IF SCHEMA_ID(N'lrs') IS NULL EXEC(N'CREATE SCHEMA [lrs];');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    CREATE TABLE [lrs].[LrsStatementLogs] (
        [Id] int NOT NULL IDENTITY,
        [StatementId] uniqueidentifier NOT NULL,
        [Verb] nvarchar(64) NOT NULL,
        [ActorIdentifier] nvarchar(256) NOT NULL,
        [ObjectIri] nvarchar(512) NOT NULL,
        [HttpStatusCode] int NULL,
        [ErrorMessage] nvarchar(2000) NULL,
        [RetryCount] int NOT NULL,
        [Status] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [SentAt] datetime2 NULL,
        [SourceEntityType] nvarchar(64) NOT NULL,
        [SourceEntityId] int NOT NULL,
        [StatementJson] nvarchar(max) NULL,
        CONSTRAINT [PK_LrsStatementLogs] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    CREATE INDEX [IX_LrsStatementLogs_CreatedAt] ON [lrs].[LrsStatementLogs] ([CreatedAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    CREATE INDEX [IX_LrsStatementLogs_SourceEntityType_SourceEntityId] ON [lrs].[LrsStatementLogs] ([SourceEntityType], [SourceEntityId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    CREATE INDEX [IX_LrsStatementLogs_StatementId] ON [lrs].[LrsStatementLogs] ([StatementId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    CREATE INDEX [IX_LrsStatementLogs_Status] ON [lrs].[LrsStatementLogs] ([Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261029211411_AddLrsStatementLog'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261029211411_AddLrsStatementLog', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    ALTER TABLE [student].[Students] ADD [IdentityNumber] nvarchar(50) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    ALTER TABLE [student].[Students] ADD [IdentityType] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    ALTER TABLE [student].[Students] ADD [IssuingCountryCode] nvarchar(3) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    ALTER TABLE [student].[Students] ADD [NationalityId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Students_IdentityType_IdentityNumber] ON [student].[Students] ([IdentityType], [IdentityNumber]) WHERE [IdentityNumber] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    CREATE INDEX [IX_Students_NationalityId] ON [student].[Students] ([NationalityId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    ALTER TABLE [student].[Students] ADD CONSTRAINT [FK_Students_Nationalities_NationalityId] FOREIGN KEY ([NationalityId]) REFERENCES [common].[Nationalities] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261031145637_AddStudentIdentityFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261031145637_AddStudentIdentityFields', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    ALTER TABLE [course].[Enrollments] ADD [PackageSubscriptionId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE TABLE [course].[EducationPackages] (
        [Id] int NOT NULL IDENTITY,
        [Revision] int NOT NULL,
        [NameAr] nvarchar(100) NOT NULL,
        [NameEn] nvarchar(100) NOT NULL,
        [DescriptionAr] nvarchar(1000) NULL,
        [DescriptionEn] nvarchar(1000) NULL,
        [OriginalPrice] decimal(18,2) NOT NULL,
        [DiscountPercent] decimal(5,2) NOT NULL,
        [SaleStartsAt] datetime2 NOT NULL,
        [SaleEndsAt] datetime2 NOT NULL,
        [StudyDays] int NOT NULL,
        [AllowsGroup] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [IsDeleted] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [CreatedBy] int NULL,
        [UpdatedBy] int NULL,
        CONSTRAINT [PK_EducationPackages] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE TABLE [course].[EducationPackageItems] (
        [EducationPackageId] int NOT NULL,
        [SubjectId] int NOT NULL,
        [CourseId] int NOT NULL,
        CONSTRAINT [PK_EducationPackageItems] PRIMARY KEY ([EducationPackageId], [SubjectId]),
        CONSTRAINT [FK_EducationPackageItems_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [course].[Courses] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EducationPackageItems_EducationPackages_EducationPackageId] FOREIGN KEY ([EducationPackageId]) REFERENCES [course].[EducationPackages] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_EducationPackageItems_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [education].[Subjects] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE TABLE [course].[PackageSubscriptions] (
        [Id] int NOT NULL IDENTITY,
        [EducationPackageId] int NOT NULL,
        [PayerUserId] int NOT NULL,
        [PrimaryStudentId] int NOT NULL,
        [CheckoutKey] uniqueidentifier NOT NULL,
        [RequestHash] nvarchar(64) NOT NULL,
        [OfferSnapshot] nvarchar(max) NOT NULL,
        [Status] int NOT NULL,
        [PaymentDeadline] datetime2 NOT NULL,
        [ActivatedAt] datetime2 NULL,
        [StudyEndsAt] datetime2 NULL,
        [ActivatedPaymentId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [CreatedBy] int NULL,
        [UpdatedBy] int NULL,
        CONSTRAINT [PK_PackageSubscriptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PackageSubscriptions_EducationPackages_EducationPackageId] FOREIGN KEY ([EducationPackageId]) REFERENCES [course].[EducationPackages] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PackageSubscriptions_Payments_ActivatedPaymentId] FOREIGN KEY ([ActivatedPaymentId]) REFERENCES [Payments] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PackageSubscriptions_Students_PrimaryStudentId] FOREIGN KEY ([PrimaryStudentId]) REFERENCES [student].[Students] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PackageSubscriptions_Users_PayerUserId] FOREIGN KEY ([PayerUserId]) REFERENCES [security].[Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_Enrollments_PackageSubscriptionId] ON [course].[Enrollments] ([PackageSubscriptionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_EducationPackageItems_CourseId] ON [course].[EducationPackageItems] ([CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EducationPackageItems_EducationPackageId_CourseId] ON [course].[EducationPackageItems] ([EducationPackageId], [CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_EducationPackageItems_SubjectId] ON [course].[EducationPackageItems] ([SubjectId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_EducationPackages_IsDeleted_IsActive_SaleEndsAt] ON [course].[EducationPackages] ([IsDeleted], [IsActive], [SaleEndsAt]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_PackageSubscriptions_ActivatedPaymentId] ON [course].[PackageSubscriptions] ([ActivatedPaymentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_PackageSubscriptions_EducationPackageId_Status] ON [course].[PackageSubscriptions] ([EducationPackageId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PackageSubscriptions_PayerUserId_CheckoutKey] ON [course].[PackageSubscriptions] ([PayerUserId], [CheckoutKey]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_PackageSubscriptions_PrimaryStudentId] ON [course].[PackageSubscriptions] ([PrimaryStudentId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    CREATE INDEX [IX_PackageSubscriptions_Status_PaymentDeadline] ON [course].[PackageSubscriptions] ([Status], [PaymentDeadline]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    ALTER TABLE [course].[Enrollments] ADD CONSTRAINT [FK_Enrollments_PackageSubscriptions_PackageSubscriptionId] FOREIGN KEY ([PackageSubscriptionId]) REFERENCES [course].[PackageSubscriptions] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129121755_AddEducationPackages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129121755_AddEducationPackages', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129174724_AddAppleIapUniqueTransactionIndex'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Payments_AppleIap_TransactionId_Unique] ON [Payments] ([ProviderTransactionId]) WHERE [PaymentProvider] = ''AppleIap'' AND [ProviderTransactionId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129174724_AddAppleIapUniqueTransactionIndex'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129174724_AddAppleIapUniqueTransactionIndex', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201144125_AddReviewerAccount'
)
BEGIN
    CREATE TABLE [identity].[ReviewerAccounts] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [Notes] nvarchar(500) NULL,
        [IsActive] bit NOT NULL,
        [CreatedByUserId] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_ReviewerAccounts] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReviewerAccounts_Users_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [security].[Users] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_ReviewerAccounts_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [security].[Users] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201144125_AddReviewerAccount'
)
BEGIN
    CREATE INDEX [IX_ReviewerAccounts_CreatedByUserId] ON [identity].[ReviewerAccounts] ([CreatedByUserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201144125_AddReviewerAccount'
)
BEGIN
    CREATE INDEX [IX_ReviewerAccounts_IsActive] ON [identity].[ReviewerAccounts] ([IsActive]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201144125_AddReviewerAccount'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReviewerAccounts_UserId] ON [identity].[ReviewerAccounts] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201144125_AddReviewerAccount'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201144125_AddReviewerAccount', N'8.0.16');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[CourseSessions] ADD [LocationId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[CourseSessions] ADD [ScheduledDate] date NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[CourseSessions] ADD [StartTime] time NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[CourseSessions] ADD [TeachingModeId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    DECLARE @var0 sysname;
    SELECT @var0 = [d].[name]
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[course].[CourseSchedules]') AND [c].[name] = N'TeacherAvailabilityId');
    IF @var0 IS NOT NULL EXEC(N'ALTER TABLE [course].[CourseSchedules] DROP CONSTRAINT [' + @var0 + '];');
    ALTER TABLE [course].[CourseSchedules] ALTER COLUMN [TeacherAvailabilityId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[CourseSchedules] ADD [CourseGroupSessionId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[Courses] ADD [ConfirmedAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[Courses] ADD [FormationCancelledAt] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[Courses] ADD [GroupFormationStatus] int NOT NULL DEFAULT 0;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[Courses] ADD [IsOpenGroup] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[Courses] ADD [MinStudents] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[Courses] ADD [RegistrationDeadline] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE TABLE [course].[CourseGroupSessions] (
        [Id] int NOT NULL IDENTITY,
        [CourseId] int NOT NULL,
        [CourseSessionId] int NULL,
        [SessionNumber] int NOT NULL,
        [Date] date NOT NULL,
        [StartTime] time NOT NULL,
        [DurationMinutes] int NOT NULL,
        [TeachingModeId] int NOT NULL,
        [LocationId] int NULL,
        [Status] int NOT NULL,
        [StartedAt] datetime2 NULL,
        [EndedAt] datetime2 NULL,
        [TeacherNote] nvarchar(2000) NULL,
        [TeacherAttendanceStatus] int NOT NULL,
        [TeacherJoinedAt] datetime2 NULL,
        [TeacherLeftAt] datetime2 NULL,
        [TeacherInRoom] bit NOT NULL,
        [CancellationReason] int NULL,
        [PolicyCaseId] int NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        [CreatedBy] int NULL,
        [UpdatedBy] int NULL,
        CONSTRAINT [PK_CourseGroupSessions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CourseGroupSessions_CourseSessions_CourseSessionId] FOREIGN KEY ([CourseSessionId]) REFERENCES [course].[CourseSessions] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_CourseGroupSessions_Courses_CourseId] FOREIGN KEY ([CourseId]) REFERENCES [course].[Courses] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_CourseGroupSessions_Locations_LocationId] FOREIGN KEY ([LocationId]) REFERENCES [common].[Locations] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CourseGroupSessions_TeachingModes_TeachingModeId] FOREIGN KEY ([TeachingModeId]) REFERENCES [teaching].[TeachingModes] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseSchedules_CourseGroupSessionId] ON [course].[CourseSchedules] ([CourseGroupSessionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseGroupSessions_CourseId] ON [course].[CourseGroupSessions] ([CourseId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseGroupSessions_CourseSessionId] ON [course].[CourseGroupSessions] ([CourseSessionId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseGroupSessions_Date] ON [course].[CourseGroupSessions] ([Date]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseGroupSessions_LocationId] ON [course].[CourseGroupSessions] ([LocationId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseGroupSessions_Status] ON [course].[CourseGroupSessions] ([Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    CREATE INDEX [IX_CourseGroupSessions_TeachingModeId] ON [course].[CourseGroupSessions] ([TeachingModeId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    ALTER TABLE [course].[CourseSchedules] ADD CONSTRAINT [FK_CourseSchedules_CourseGroupSessions_CourseGroupSessionId] FOREIGN KEY ([CourseGroupSessionId]) REFERENCES [course].[CourseGroupSessions] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261227154420_AddOpenGroupCourses'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261227154420_AddOpenGroupCourses', N'8.0.16');
END;
GO

COMMIT;
GO

