using System;
using System.Collections.Generic;

namespace SqlServerManagerApp.Models;

public enum SqlItemType
{
    Database,
    TablesFolder,
    StoredProceduresFolder,
    Table,
    StoredProcedure
}

public class SqlItem
{
    public string Name { get; set; } = string.Empty;
    public string DatabaseName { get; set; } = string.Empty;
    public string Schema { get; set; } = "dbo"; // Default for tables/SPs
    public SqlItemType Type { get; set; }
    
    // For UI Display
    public override string ToString() => Name;
}
