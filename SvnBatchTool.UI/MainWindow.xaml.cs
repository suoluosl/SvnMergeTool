using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SvnBatchTool.UI.ViewModels;
using SvnBatchTool.Core.Models;
using Cursors = System.Windows.Input.Cursors;

namespace SvnBatchTool.UI;

public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        
        // 将 LogTextBox 传递给 ViewModel
        viewModel.SetLogTextBox(LogTextBox);
        
        // 当鼠标移动到分隔条上时改变指针
        GridSplitter splitter = this.FindName("gridSplitter") as GridSplitter;
        if (splitter != null)
        {
            splitter.MouseEnter += (s, e) => Mouse.OverrideCursor = Cursors.SizeNS;
            splitter.MouseLeave += (s, e) => Mouse.OverrideCursor = null;
        }
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border border && border.DataContext is BranchGroup group)
        {
            if (DataContext is MainViewModel viewModel)
            {
                viewModel.SelectedGroup = group;
            }
        }
    }
}