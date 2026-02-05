using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Toolkit.Mvvm.ComponentModel;
using Microsoft.Toolkit.Mvvm.Input;
using SvnBatchTool.Core.Interfaces;
using SvnBatchTool.Core.Models;

namespace SvnBatchTool.UI.ViewModels;

public class SvnLogDialogViewModel : ObservableObject
{
    private readonly ISvnService _svnService;
    private readonly string _path;
    private bool _isLoading;
    private long? _lastRevision;

    public ObservableCollection<SvnLogEntry> Logs { get; } = new();
    public ObservableCollection<SvnLogEntry> SelectedLogs { get; } = new();
    public IAsyncRelayCommand LoadMoreCommand { get; }
    public IRelayCommand ConfirmCommand { get; }

    public event EventHandler? RequestClose;

    public SvnLogDialogViewModel(ISvnService svnService, string path)
    {
        _svnService = svnService;
        _path = path;
        LoadMoreCommand = new AsyncRelayCommand(LoadMore, () => !_isLoading);
        ConfirmCommand = new RelayCommand(Confirm, () => SelectedLogs.Count > 0);

        // 初始加载
        _ = LoadMore();
    }

    private async Task LoadMore()
    {
        try
        {
            _isLoading = true;
            (LoadMoreCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();

            var logs = await _svnService.GetLogAsync(_path, 20, _lastRevision);
            foreach (var log in logs)
            {
                Logs.Add(log);
            }

            _lastRevision = Logs.LastOrDefault()?.Number;
        }
        finally
        {
            _isLoading = false;
            (LoadMoreCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
        }
    }

    private void Confirm()
    {
        RequestClose?.Invoke(this, EventArgs.Empty);
    }
} 