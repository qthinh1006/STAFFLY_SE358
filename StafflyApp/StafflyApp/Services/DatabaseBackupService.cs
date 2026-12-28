using Microsoft.Data.SqlClient;
using StafflyApp.Data;
using System.Text.RegularExpressions;

namespace StafflyApp.Services;

public static class DatabaseBackupService
{
    private static SqlConnection MasterConnection()
    {
        var builder = new SqlConnectionStringBuilder(DatabaseConfig.ConnectionString) { InitialCatalog = "master" };
        var connection = new SqlConnection(builder.ConnectionString); connection.Open(); return connection;
    }

    public static string SuggestedPath()
    {
        using var connection = MasterConnection();
        using var command = new SqlCommand("SELECT CONVERT(nvarchar(4000), COALESCE(SERVERPROPERTY('InstanceDefaultBackupPath'), SERVERPROPERTY('InstanceDefaultDataPath')))", connection);
        var folder = Convert.ToString(command.ExecuteScalar()) ?? "";
        var separator = folder.Contains('/') ? "/" : "\\";
        return folder.TrimEnd('/', '\\') + separator + "STAFFLY_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak";
    }

    public static void Backup(string serverPath)
    {
        if (string.IsNullOrWhiteSpace(serverPath)) throw new InvalidOperationException("A path on the SQL Server host is required.");
        var database = new SqlConnectionStringBuilder(DatabaseConfig.ConnectionString).InitialCatalog.Replace("]", "]]");
        using var connection = MasterConnection();
        using var command = new SqlCommand($"BACKUP DATABASE [{database}] TO DISK=@path WITH COPY_ONLY, CHECKSUM", connection) { CommandTimeout = 180 };
        command.Parameters.AddWithValue("@path", serverPath); command.ExecuteNonQuery();
    }

    public static void RestoreAsNewDatabase(string serverPath, string newDatabase)
    {
        if (!Regex.IsMatch(newDatabase, "^[A-Za-z][A-Za-z0-9_]{0,63}$")) throw new InvalidOperationException("Use letters, digits and underscores for the new database name.");
        using var connection = MasterConnection();
        using (var exists = new SqlCommand("SELECT DB_ID(@name)", connection))
        {
            exists.Parameters.AddWithValue("@name", newDatabase);
            if (exists.ExecuteScalar() != DBNull.Value) throw new InvalidOperationException("Target database already exists. Restore is restricted to a new database to preserve existing data.");
        }
        var files = new List<(string Name, string Type)>();
        using (var list = new SqlCommand("RESTORE FILELISTONLY FROM DISK=@path", connection))
        {
            list.Parameters.AddWithValue("@path", serverPath);
            using var reader = list.ExecuteReader();
            while (reader.Read()) files.Add((reader.GetString(reader.GetOrdinal("LogicalName")), reader.GetString(reader.GetOrdinal("Type"))));
        }
        using var restore = new SqlCommand { Connection = connection, CommandTimeout = 180 };
        restore.Parameters.AddWithValue("@path", serverPath);
        var moves = new List<string>();
        using var folderQuery = new SqlCommand("SELECT CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultDataPath')), CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultLogPath'))", connection);
        string dataFolder, logFolder;
        using (var reader = folderQuery.ExecuteReader()) { reader.Read(); dataFolder = reader.GetString(0); logFolder = reader.GetString(1); }
        for (int i = 0; i < files.Count; i++)
        {
            var folder = files[i].Type == "L" ? logFolder : dataFolder;
            var separator = folder.Contains('/') ? "/" : "\\";
            restore.Parameters.AddWithValue("@logical" + i, files[i].Name);
            restore.Parameters.AddWithValue("@file" + i, folder.TrimEnd('/', '\\') + separator + newDatabase + "_" + i + (files[i].Type == "L" ? ".ldf" : ".mdf"));
            moves.Add($"MOVE @logical{i} TO @file{i}");
        }
        restore.CommandText = $"RESTORE DATABASE [{newDatabase}] FROM DISK=@path WITH CHECKSUM, " + string.Join(", ", moves);
        restore.ExecuteNonQuery();
    }
}
