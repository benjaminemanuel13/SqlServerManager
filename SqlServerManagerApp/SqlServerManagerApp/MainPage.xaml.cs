using System;
using System.Globalization;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using SqlServerManagerApp.Models;
using SqlServerManagerApp.ViewModels;

namespace SqlServerManagerApp;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        this.InitializeComponent();
        this.DataContext = new MainViewModel();
    }

    private void DbTreeView_Expanding(TreeView sender, TreeViewExpandingEventArgs args)
    {
        // Workaround to ensure expanding event gets mapped properly.
        // We handle expansion in the ViewModel, but this is sometimes needed.
        if (args.Item is TreeNodeViewModel vm)
        {
            vm.IsExpanded = true;
        }
    }
}

public class TypeToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is SqlItemType type && parameter is string p)
        {
            switch (p)
            {
                case "TablesFolder": return type == SqlItemType.TablesFolder ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
                case "StoredProceduresFolder": return type == SqlItemType.StoredProceduresFolder ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
                case "Item": return (type == SqlItemType.Table || type == SqlItemType.StoredProcedure) ? Microsoft.UI.Xaml.Visibility.Visible : Microsoft.UI.Xaml.Visibility.Collapsed;
            }
        }
        return Microsoft.UI.Xaml.Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotImplementedException();
}
