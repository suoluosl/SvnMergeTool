using System.Windows;
using System.Windows.Controls;
using Microsoft.Toolkit.Mvvm.Input;
using SvnBatchTool.Core.Interfaces;
using SvnBatchTool.Core.Models;
using SvnBatchTool.UI.ViewModels;
using ListViewItem = System.Windows.Controls.ListViewItem;

namespace SvnBatchTool.UI.Views
{
    public partial class SvnLogDialog : Window
    {
        private readonly SvnLogDialogViewModel _viewModel;

        public IEnumerable<SvnLogEntry> SelectedRevisions => _viewModel.SelectedLogs;

        public SvnLogDialog(ISvnService svnService, string path)
        {
            InitializeComponent();
            _viewModel = new SvnLogDialogViewModel(svnService, path);
            _viewModel.RequestClose += (s, e) => DialogResult = true;
            DataContext = _viewModel;
        }

        private void ListViewItem_Selected(object sender, RoutedEventArgs e)
        {
            if (sender is ListViewItem item && item.Content is SvnLogEntry entry)
            {
                _viewModel.SelectedLogs.Add(entry);
                (_viewModel.ConfirmCommand as RelayCommand)?.NotifyCanExecuteChanged();
            }
        }

        private void ListViewItem_Unselected(object sender, RoutedEventArgs e)
        {
            if (sender is ListViewItem item && item.Content is SvnLogEntry entry)
            {
                _viewModel.SelectedLogs.Remove(entry);
                (_viewModel.ConfirmCommand as RelayCommand)?.NotifyCanExecuteChanged();
            }
        }
    }
} 