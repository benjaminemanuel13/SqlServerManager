using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SqlServerManagerApp.Services;

namespace SqlServerManagerApp.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SqlServerService _sqlService;

    [ObservableProperty]
    private string server = "localhost";

    [ObservableProperty]
    private string username = "";

    [ObservableProperty]
    private string password = "";

    [ObservableProperty]
    private string statusMessage = "Ready";

    [ObservableProperty]
    private bool isConnected;

    [ObservableProperty]
    private string editorContent = "";
    
    [ObservableProperty]
    private string editorTitle = "Editor";

    public ObservableCollection<TreeNodeViewModel> Databases { get; } = new();

    public MainViewModel()
    {
        _sqlService = new SqlServerService();
    }

    [RelayCommand]
    private async Task ConnectAsync()
    {
        StatusMessage = "Connecting...";
        _sqlService.SetConnectionDetails(Server, Username, Password);
        
        var success = await _sqlService.TestConnectionAsync();
        if (success)
        {
            IsConnected = true;
            StatusMessage = "Connected successfully. Loading databases...";
            await LoadDatabasesAsync();
            StatusMessage = "Databases loaded.";
        }
        else
        {
            IsConnected = false;
            StatusMessage = "Connection failed. Please check details.";
            Databases.Clear();
        }
    }

    private async Task LoadDatabasesAsync()
    {
        Databases.Clear();
        var dbs = await _sqlService.GetDatabasesAsync();
        foreach (var db in dbs)
        {
            Databases.Add(new TreeNodeViewModel(db, _sqlService, this));
        }
    }

    public void ShowEditor(string content, string title)
    {
        EditorContent = content;
        EditorTitle = title;
    }

    [RelayCommand]
    private async Task ExecuteScriptAsync()
    {
        if (string.IsNullOrWhiteSpace(EditorContent)) return;
        
        // Parse current DB from title if possible, otherwise execute on default
        string dbName = "";
        if (EditorTitle.Contains(" - "))
        {
            dbName = EditorTitle.Split(" - ")[1];
        }

        StatusMessage = "Executing script...";
        var result = await _sqlService.ExecuteScriptAsync(dbName, EditorContent);
        StatusMessage = result;
    }

    [RelayCommand]
    private async Task LoadScriptAsync()
    {
        try
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.ViewMode = Windows.Storage.Pickers.PickerViewMode.List;
            picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.DocumentsLibrary;
            picker.FileTypeFilter.Add(".sql");
            picker.FileTypeFilter.Add(".txt");
            picker.FileTypeFilter.Add("*");
            
#if WINDOWS10_0_17763_0_OR_GREATER
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
#endif

            var file = await picker.PickSingleFileAsync();
            if (file != null)
            {
                using var stream = await file.OpenStreamForReadAsync();
                using var reader = new System.IO.StreamReader(stream);
                var content = await reader.ReadToEndAsync();
                
                EditorContent = content;
                EditorTitle = file.Name;
                StatusMessage = $"Loaded script from {file.Name}";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error loading script: {ex.Message}";
        }
    }
}
