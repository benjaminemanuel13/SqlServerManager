using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SqlServerManagerApp.Models;
using SqlServerManagerApp.Services;

namespace SqlServerManagerApp.ViewModels;

public partial class TreeNodeViewModel : ObservableObject
{
    private readonly SqlServerService _sqlService;
    private readonly MainViewModel _mainViewModel;

    [ObservableProperty]
    private string name = string.Empty;

    [ObservableProperty]
    private SqlItem sourceItem = null!;

    [ObservableProperty]
    private bool isExpanded;

    public ObservableCollection<TreeNodeViewModel> Children { get; } = new();

    private bool _hasLoadedChildren;

    public TreeNodeViewModel(SqlItem item, SqlServerService sqlService, MainViewModel mainViewModel)
    {
        SourceItem = item;
        Name = item.Name;
        _sqlService = sqlService;
        _mainViewModel = mainViewModel;

        // Add dummy node if this is an expandable node
        if (item.Type == SqlItemType.Database || 
            item.Type == SqlItemType.TablesFolder || 
            item.Type == SqlItemType.StoredProceduresFolder)
        {
            Children.Add(new TreeNodeViewModel(new SqlItem { Name = "Loading...", Type = SqlItemType.Table }, _sqlService, _mainViewModel));
        }
    }

    partial void OnIsExpandedChanged(bool value)
    {
        if (value && !_hasLoadedChildren)
        {
            _ = LoadChildrenAsync();
        }
    }

    private async Task LoadChildrenAsync()
    {
        _hasLoadedChildren = true;
        Children.Clear();

        try
        {
            if (SourceItem.Type == SqlItemType.Database)
            {
                // Add folders
                Children.Add(new TreeNodeViewModel(new SqlItem 
                { 
                    Name = "Tables", 
                    Type = SqlItemType.TablesFolder, 
                    DatabaseName = SourceItem.DatabaseName 
                }, _sqlService, _mainViewModel));
                
                Children.Add(new TreeNodeViewModel(new SqlItem 
                { 
                    Name = "Stored Procedures", 
                    Type = SqlItemType.StoredProceduresFolder, 
                    DatabaseName = SourceItem.DatabaseName 
                }, _sqlService, _mainViewModel));
            }
            else if (SourceItem.Type == SqlItemType.TablesFolder)
            {
                var tables = await _sqlService.GetTablesAsync(SourceItem.DatabaseName);
                foreach (var table in tables)
                {
                    Children.Add(new TreeNodeViewModel(table, _sqlService, _mainViewModel));
                }
            }
            else if (SourceItem.Type == SqlItemType.StoredProceduresFolder)
            {
                var sps = await _sqlService.GetStoredProceduresAsync(SourceItem.DatabaseName);
                foreach (var sp in sps)
                {
                    Children.Add(new TreeNodeViewModel(sp, _sqlService, _mainViewModel));
                }
            }
        }
        catch (Exception ex)
        {
            Children.Add(new TreeNodeViewModel(new SqlItem { Name = "Error loading", Type = SqlItemType.Table }, _sqlService, _mainViewModel));
        }
    }

    [RelayCommand]
    private void AddTable()
    {
        _mainViewModel.ShowEditor($"-- Create Table in {SourceItem.DatabaseName}\nCREATE TABLE [dbo].[NewTable] (\n    [Id] INT PRIMARY KEY IDENTITY(1,1),\n    [Name] NVARCHAR(50) NOT NULL\n);", 
            $"New Table - {SourceItem.DatabaseName}");
    }

    [RelayCommand]
    private void AddStoredProcedure()
    {
        _mainViewModel.ShowEditor($"-- Create Stored Procedure in {SourceItem.DatabaseName}\nCREATE PROCEDURE [dbo].[NewProcedure]\nAS\nBEGIN\n    SET NOCOUNT ON;\n    SELECT 1;\nEND", 
            $"New SP - {SourceItem.DatabaseName}");
    }

    [RelayCommand]
    private async Task EditItem()
    {
        if (SourceItem.Type == SqlItemType.Table || SourceItem.Type == SqlItemType.StoredProcedure)
        {
            var def = await _sqlService.GetObjectDefinitionAsync(SourceItem);
            _mainViewModel.ShowEditor(def, $"{SourceItem.Schema}.{SourceItem.Name} - {SourceItem.DatabaseName}");
        }
    }
}
