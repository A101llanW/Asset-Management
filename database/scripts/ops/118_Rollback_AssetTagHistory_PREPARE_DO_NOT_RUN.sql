-- PREPARE ONLY. Do not run without approval.
-- Rollback for 118_AssetTagHistory.sql after redeploying a build without retire/reuse.
-- Restoring parked tags is a data decision: this script drops the history table and permission only.
-- To run on purpose: sqlcmd -E -S <server> -i this_file.sql -v DbName="<database>" ConfirmRollback="YES"
:on error exit
-- DbName and ConfirmRollback are NOT :setvar'd on purpose (a :setvar would override -v). If either is missing sqlcmd stops
-- with "scripting variable not defined". SSMS (SQLCMD Mode): add  :setvar DbName "..."  and  :setvar ConfirmRollback "YES"  above.
IF N'$(ConfirmRollback)' <> N'YES'
BEGIN
    RAISERROR (N'118 rollback NOT run: ConfirmRollback is not YES. This script is DO NOT RUN unless you mean it.', 16, 1);
    SET NOEXEC ON;
END
GO
USE [$(DbName)];
GO
SET NOCOUNT ON;
-- Guard repeated INSIDE the drop batch (see 110 rollback): unsubstituted variables stay literal "$(...)",
-- never equal YES / DB_NAME(), so the batch stops here. N'$' + N'(' avoids sqlcmd treating the check itself as a variable.
IF LEFT(N'$(DbName)', 2) = N'$' + N'(' OR LEFT(N'$(ConfirmRollback)', 2) = N'$' + N'('
BEGIN
    RAISERROR (N'118 rollback NOT run: sqlcmd variables DbName / ConfirmRollback were not substituted (use sqlcmd -v or SSMS SQLCMD Mode).', 16, 1);
    RETURN;
END
IF N'$(ConfirmRollback)' <> N'YES' OR DB_NAME() <> N'$(DbName)'
BEGIN
    RAISERROR (N'118 rollback NOT run: ConfirmRollback is not YES or the current database is not $(DbName).', 16, 1);
    RETURN;
END
SET XACT_ABORT ON;
BEGIN TRANSACTION;

DELETE rp
FROM [dbo].[RolePermission] rp
INNER JOIN [dbo].[Permission] p ON p.[Id] = rp.[PermissionId]
WHERE p.[Code] = N'Assets.RetireTag';

DELETE FROM [dbo].[Permission] WHERE [Code] = N'Assets.RetireTag';

IF OBJECT_ID(N'dbo.AssetTagHistory', N'U') IS NOT NULL
BEGIN
    DROP TABLE [dbo].[AssetTagHistory];
END

DELETE FROM [dbo].[SchemaMigrationHistory] WHERE [ScriptName] = N'118_AssetTagHistory.sql';

COMMIT TRANSACTION;
GO
SET NOEXEC OFF;
GO
