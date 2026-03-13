using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using SqlServerManagerApp.Models;

namespace SqlServerManagerApp.Services;

public class SqlServerService
{
    private string _connectionString = string.Empty;

    public bool SetConnectionDetails(string server, string username, string password)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = server,
            UserID = username,
            Password = password,
            TrustServerCertificate = true, // Common for local/dev servers
            ConnectTimeout = 5
        };
        
        // If no credentials, try integrated security
        if (string.IsNullOrWhiteSpace(username) && string.IsNullOrWhiteSpace(password))
        {
            builder.IntegratedSecurity = true;
        }

        _connectionString = builder.ConnectionString;
        return true;
    }

    private string GetDbConnectionString(string databaseName)
    {
        var builder = new SqlConnectionStringBuilder(_connectionString)
        {
            InitialCatalog = databaseName
        };
        return builder.ConnectionString;
    }

    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task<List<SqlItem>> GetDatabasesAsync()
    {
        var result = new List<SqlItem>();
        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync();

            using var command = new SqlCommand("SELECT name FROM sys.databases WHERE state = 0 ORDER BY name", connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                result.Add(new SqlItem {
                    Name = reader.GetString(0),
                    DatabaseName = reader.GetString(0),
                    Type = SqlItemType.Database
                });
            }
        }
        catch (Exception)
        {
            // Logging can be added here
        }
        return result;
    }

    public async Task<List<SqlItem>> GetTablesAsync(string databaseName)
    {
        var result = new List<SqlItem>();
        if (string.IsNullOrEmpty(databaseName)) return result;

        try
        {
            var dbConnString = GetDbConnectionString(databaseName);
            await using var connection = new SqlConnection(dbConnString);
            await connection.OpenAsync();

            using var command = new SqlCommand("SELECT TABLE_SCHEMA, TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' ORDER BY TABLE_SCHEMA, TABLE_NAME", connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                result.Add(new SqlItem {
                    Schema = reader.GetString(0),
                    Name = reader.GetString(1),
                    DatabaseName = databaseName,
                    Type = SqlItemType.Table
                });
            }
        }
        catch (Exception)
        {
        }
        return result;
    }

    public async Task<List<SqlItem>> GetStoredProceduresAsync(string databaseName)
    {
        var result = new List<SqlItem>();
        if (string.IsNullOrEmpty(databaseName)) return result;

        try
        {
            var dbConnString = GetDbConnectionString(databaseName);
            await using var connection = new SqlConnection(dbConnString);
            await connection.OpenAsync();

            using var command = new SqlCommand("SELECT ROUTINE_SCHEMA, ROUTINE_NAME FROM INFORMATION_SCHEMA.ROUTINES WHERE ROUTINE_TYPE = 'PROCEDURE' ORDER BY ROUTINE_SCHEMA, ROUTINE_NAME", connection);
            using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                result.Add(new SqlItem {
                    Schema = reader.GetString(0),
                    Name = reader.GetString(1),
                    DatabaseName = databaseName,
                    Type = SqlItemType.StoredProcedure
                });
            }
        }
        catch (Exception)
        {
        }
        return result;
    }

    public async Task<string> GetObjectDefinitionAsync(SqlItem item)
    {
        if (string.IsNullOrEmpty(item.DatabaseName) || string.IsNullOrEmpty(item.Name)) 
            return string.Empty;

        try
        {
            var dbConnString = GetDbConnectionString(item.DatabaseName);
            await using var connection = new SqlConnection(dbConnString);
            await connection.OpenAsync();

            string query = "";
            if (item.Type == SqlItemType.StoredProcedure)
            {
                query = $"SELECT OBJECT_DEFINITION(OBJECT_ID('[{item.Schema}].[{item.Name}]'))";
            }
            else if (item.Type == SqlItemType.Table)
            {
                // A quick way to get table schema is sp_help text or custom script.
                // Since SMO isn't easily cross platform, we will use a basic query
                // or just return columns for table.
                return await GetTableColumnsDefinitionAsync(connection, item.Schema, item.Name);
            }

            if (!string.IsNullOrEmpty(query))
            {
                using var command = new SqlCommand(query, connection);
                var definition = await command.ExecuteScalarAsync();
                return definition?.ToString() ?? string.Empty;
            }
        }
        catch (Exception)
        {
        }
        
        return string.Empty;
    }

    private async Task<string> GetTableColumnsDefinitionAsync(SqlConnection connection, string schema, string table)
    {
        string definition = $"CREATE TABLE [{schema}].[{table}] (\n";
        string query = $@"
            SELECT COLUMN_NAME, DATA_TYPE, CHARACTER_MAXIMUM_LENGTH, IS_NULLABLE
            FROM INFORMATION_SCHEMA.COLUMNS
            WHERE TABLE_SCHEMA = @Schema AND TABLE_NAME = @Table
            ORDER BY ORDINAL_POSITION
        ";
        
        using var command = new SqlCommand(query, connection);
        command.Parameters.AddWithValue("@Schema", schema);
        command.Parameters.AddWithValue("@Table", table);
        
        using var reader = await command.ExecuteReaderAsync();
        var columns = new List<string>();
        while (await reader.ReadAsync())
        {
            var colName = reader.GetString(0);
            var dataType = reader.GetString(1);
            var maxLen = reader.IsDBNull(2) ? -1 : reader.GetInt32(2);
            var isNullable = reader.GetString(3) == "YES" ? "NULL" : "NOT NULL";
            
            string lenStr = maxLen > 0 ? $"({maxLen})" : (maxLen == -1 && (dataType == "varchar" || dataType == "nvarchar" || dataType == "varbinary") ? "(MAX)" : "");
            
            columns.Add($"    [{colName}] {dataType}{lenStr} {isNullable}");
        }
        
        definition += string.Join(",\n", columns);
        definition += "\n)";
        return definition;
    }

    public async Task<string> ExecuteScriptAsync(string databaseName, string script)
    {
        if (string.IsNullOrEmpty(script)) return "No script provided.";
        
        try
        {
            var connStr = string.IsNullOrEmpty(databaseName) ? _connectionString : GetDbConnectionString(databaseName);
            await using var connection = new SqlConnection(connStr);
            await connection.OpenAsync();

            using var command = new SqlCommand(script, connection);
            int rowsAffected = await command.ExecuteNonQueryAsync();
            return $"Command completed successfully. Rows affected: {rowsAffected}";
        }
        catch (SqlException ex)
        {
            return $"SQL Error: {ex.Message}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }
}
