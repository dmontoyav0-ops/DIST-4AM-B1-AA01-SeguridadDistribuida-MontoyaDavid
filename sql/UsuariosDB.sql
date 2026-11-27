IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124211216_InicialUsuarios'
)
BEGIN
    CREATE TABLE [Perfiles] (
        [IdPerfil] int NOT NULL IDENTITY,
        [UsuarioId] nvarchar(450) NOT NULL,
        [NombreCompleto] nvarchar(150) NOT NULL,
        [Telefono] nvarchar(20) NULL,
        [Ciudad] nvarchar(100) NULL,
        CONSTRAINT [PK_Perfiles] PRIMARY KEY ([IdPerfil])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124211216_InicialUsuarios'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Perfiles_UsuarioId] ON [Perfiles] ([UsuarioId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261124211216_InicialUsuarios'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261124211216_InicialUsuarios', N'10.0.0');
END;

COMMIT;
GO

