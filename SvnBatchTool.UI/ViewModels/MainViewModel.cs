using Microsoft.Toolkit.Mvvm.ComponentModel;
using Microsoft.Toolkit.Mvvm.Input;
using SvnBatchTool.Core.Services;
using SvnBatchTool.Core.Models;
using SvnBatchTool.Core.Interfaces;
using System.Windows;
using System.Collections.ObjectModel;
using System.Windows.Controls;
using SvnBatchTool.Core.Exceptions;
using SvnBatchTool.UI.Views;
using System.Windows.Media;
using System.Windows.Documents;
using RichTextBox = System.Windows.Controls.RichTextBox;
using System.Text;

namespace SvnBatchTool.UI.ViewModels;

public class MainViewModel : ObservableObject
{
    private readonly ISvnService _svnService;
    private readonly SettingsService _settingsService;
    private BranchGroup? _selectedGroup;
    private RichTextBox? _logTextBox;
    private bool _isMerging;

    private static readonly Dictionary<LogColor, string> LogColors = new()
    {
        { LogColor.Normal, "#000000" },    // 黑色
        { LogColor.Success, "#00C853" },   // 更鲜艳的绿色
        { LogColor.Warning, "#FF9800" },   // 橙色
        { LogColor.Error, "#F44336" }      // 红色
    };

    public ObservableCollection<BranchGroup> BranchGroups { get; } = new();

    public BranchGroup? SelectedGroup
    {
        get => _selectedGroup;
        set => SetProperty(ref _selectedGroup, value);
    }

    public bool IsMerging
    {
        get => _isMerging;
        set => SetProperty(ref _isMerging, value);
    }

    public IRelayCommand AddBranchGroupCommand { get; private set; } = null!;
    public IRelayCommand RemoveSelectedGroupCommand { get; private set; } = null!;
    public IAsyncRelayCommand MergeCommand { get; private set; } = null!;

    public MainViewModel(ISvnService svnService)
    {
        _svnService = svnService;
        _settingsService = new SettingsService();
        _svnService.LogReceived += OnLogReceived;
        
        InitializeCommands();
        LoadSavedGroups();
    }

    private void InitializeCommands()
    {
        AddBranchGroupCommand = new RelayCommand(ExecuteAddBranchGroup);
        RemoveSelectedGroupCommand = new RelayCommand(ExecuteRemoveSelectedGroup, CanExecuteRemoveSelectedGroup);
        MergeCommand = new AsyncRelayCommand(ExecuteMerge, CanExecuteMerge);
    }

    private void LoadSavedGroups()
    {
        var savedGroups = _settingsService.GetBranchGroups();
        if (savedGroups != null)
        {
            foreach (var group in savedGroups)
            {
                group.PropertyChanged += Group_PropertyChanged;
                group.TargetBranches.CollectionChanged += TargetBranches_CollectionChanged;
                group.DeleteRequested += BranchGroup_DeleteRequested;
                group.ShowSvnLogRequested += BranchGroup_ShowSvnLogRequested;
                
                foreach (var branch in group.TargetBranches)
                {
                    branch.PropertyChanged += Branch_PropertyChanged;
                }
                
                BranchGroups.Add(group);
            }
        }
    }

    private void SaveGroups()
    {
        _settingsService.SaveBranchGroups(BranchGroups.ToList());
    }

    private void ExecuteAddBranchGroup()
    {
        var group = new BranchGroup();
        group.DeleteRequested += BranchGroup_DeleteRequested;
        group.ShowSvnLogRequested += BranchGroup_ShowSvnLogRequested;
        BranchGroups.Add(group);
        AppendLog($"添加了新的分支组: {group.GroupName}");

        group.PropertyChanged += Group_PropertyChanged;
        group.TargetBranches.CollectionChanged += TargetBranches_CollectionChanged;
        
        SaveGroups();
    }

    private void Group_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        SaveGroups();
        (MergeCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private void TargetBranches_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
        {
            foreach (TargetBranch branch in e.NewItems)
            {
                branch.PropertyChanged += Branch_PropertyChanged;
            }
        }
        SaveGroups();
        (MergeCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private void Branch_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        SaveGroups();
        (MergeCommand as AsyncRelayCommand)?.NotifyCanExecuteChanged();
    }

    private void ExecuteRemoveSelectedGroup()
    {
        if (SelectedGroup != null)
        {
            BranchGroups.Remove(SelectedGroup);
            AppendLog($"移除了分支组: {SelectedGroup.GroupName}");
            SaveGroups();
            SelectedGroup = null;
            (RemoveSelectedGroupCommand as RelayCommand)?.NotifyCanExecuteChanged();
        }
    }

    private bool CanExecuteRemoveSelectedGroup()
    {
        return SelectedGroup != null;
    }

    private async Task ExecuteMerge()
    {
        var allResults = new List<MergeResult>();
        try
        {
            IsMerging = true;
            AppendLog("开始合并操作...");

            foreach (var group in BranchGroups.Where(g => g.IsEnabled))
            {
                if (string.IsNullOrEmpty(group.SourcePath))
                {
                    AppendLog($"跳过源路径为空的分支组: {group.GroupName}");
                    continue;
                }

                if (string.IsNullOrEmpty(group.RevisionNumbers))
                {
                    AppendLog($"跳过未选择版本号的分支组: {group.GroupName}");
                    continue;
                }

                var revisionList = group.RevisionNumbers.Split(',')
                    .Select(r => r.Trim())
                    .Where(r => !string.IsNullOrEmpty(r))
                    .Select(r => long.TryParse(r, out var num) ? (long?)num : null)
                    .Where(r => r.HasValue)
                    .OrderBy(r => r)
                    .Select(r => r!.Value)
                    .ToList();

                if (!revisionList.Any())
                {
                    AppendLog($"版本号格式错误: {group.RevisionNumbers}");
                    continue;
                }

                AppendLog($"处理分支组: {group.GroupName}");
                foreach (var branch in group.TargetBranches)
                {
                    if (string.IsNullOrEmpty(branch.Path))
                    {
                        AppendLog($"跳过空路径的目标分支");
                        continue;
                    }

                    var result = new MergeResult
                    {
                        SourcePath = group.SourcePath,
                        TargetPath = branch.Path
                    };

                    bool hasError = false;
                    try
                    {
                        await _svnService.UpdateRepository(branch.Path);
                        var sourceBranch = await _svnService.GetSvnUrl(group.SourcePath, true);
                        var targetBranch = await _svnService.GetSvnUrl(branch.Path, true);
                        var commitMessage = new StringBuilder();
                        commitMessage.AppendLine($"从 {sourceBranch} 合并以下版本到 {targetBranch}：");

                        var mergedFiles = new List<string>();

                        foreach (var revision in revisionList)
                        {
                            try
                            {
                                // 先获取日志信息
                                var logs = await _svnService.GetLogAsync(group.SourcePath, 1, revision + 1);
                                var log = logs.FirstOrDefault();
                                if (log != null)
                                {
                                    commitMessage.AppendLine($"r{revision}：{log.Message}");
                                }

                                AppendLog($"正在将 {group.SourcePath} 的 r{revision} 合并到 {branch.Path}", LogColor.Success);
                                var (success, changedFiles) = await _svnService.MergeRevisions(branch.Path, group.SourcePath, revision - 1, revision);
                                if (success)
                                {
                                    AppendLog($"版本 r{revision} 合并完成", LogColor.Success);
                                    result.SuccessRevisions.Add(revision);
                                    mergedFiles.AddRange(changedFiles);
                                }
                                else
                                {
                                    hasError = true;
                                    result.FailedRevisions.Add((revision, "合并失败"));
                                    if (changedFiles.Any())
                                    {
                                        mergedFiles.AddRange(changedFiles);
                                    }
                                    break; // 如果合并失败，立即停止当前分支的合并
                                }
                            }
                            catch (Exception ex)
                            {
                                hasError = true;
                                AppendLog($"合并失败：{ex.Message}", LogColor.Error);
                                result.FailedRevisions.Add((revision, ex.Message));
                                break; // 如果发生异常，立即停止当前分支的合并
                            }
                        }

                        // 只显示本次合并实际修改的文件
                        if (mergedFiles.Any())
                        {
                            var finalMessage = hasError ? 
                                $"检测到以下文件可能发生冲突，请检查：\n\n{commitMessage}" : 
                                commitMessage.ToString();

                            var dialog = new CommitDialog(_svnService, branch.Path, mergedFiles, 
                                message => AppendLog(message, LogColor.Normal), 
                                finalMessage)
                            {
                                Owner = System.Windows.Application.Current.MainWindow,
                                CanCommit = !hasError // 只有在没有错误时才允许提交
                            };

                            if (dialog.ShowDialog() == true)
                            {
                                AppendLog($"已提交合并的修改", LogColor.Success);
                            }
                            else
                            {
                                AppendLog($"取消提交或已回滚修改", LogColor.Warning);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        hasError = true;
                        AppendLog($"合并失败：{ex.Message}", LogColor.Error);
                    }

                    allResults.Add(result);
                }
            }
        }
        catch (Exception ex)
        {
            var errorMessage = $"合并失败：{ex.Message}";
            AppendLog(errorMessage, LogColor.Error);
            System.Windows.MessageBox.Show(errorMessage, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (allResults.Any())
            {
                AppendLog("\n合并结果汇总:", LogColor.Warning);
                foreach (var result in allResults)
                {
                    AppendLog(result.GetSummary(), result.HasFailures ? LogColor.Error : LogColor.Success);
                }
            }
            AppendLog("合并操作完成");
            IsMerging = false;
        }
    }

    private bool CanExecuteMerge()
    {
        return BranchGroups.Any(g => 
            g.IsEnabled && 
            !string.IsNullOrEmpty(g.SourcePath) && 
            !string.IsNullOrEmpty(g.RevisionNumbers) &&
            g.TargetBranches.Any(b => !string.IsNullOrEmpty(b.Path)));
    }

    private void OnLogReceived(string message)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            if (message.StartsWith("[错误]"))
            {
                AppendLog(message, LogColor.Error);
            }
            else
            {
                AppendLog(message);
            }
        });
    }

    private void AppendLog(string message, LogColor color = LogColor.Normal)
    {
        if (_logTextBox == null) return;

        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var paragraph = new Paragraph();
            var timeRun = new Run($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ");
            
            var messageRun = new Run(message);
            var brush = new SolidColorBrush(
                (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(LogColors[color])
            );
            messageRun.Foreground = brush;
            
            paragraph.Inlines.Add(timeRun);
            paragraph.Inlines.Add(messageRun);
            
            _logTextBox.Document.Blocks.Add(paragraph);
            
            _logTextBox.ScrollToEnd();
            if (_logTextBox.Parent is ScrollViewer scrollViewer)
            {
                scrollViewer.ScrollToBottom();
            }
        });
    }

    private void BranchGroup_DeleteRequested(object? sender, EventArgs e)
    {
        if (sender is BranchGroup group)
        {
            group.DeleteRequested -= BranchGroup_DeleteRequested;
            BranchGroups.Remove(group);
        }
    }

    private async void BranchGroup_ShowSvnLogRequested(object? sender, EventArgs e)
    {
        if (sender is BranchGroup group && !string.IsNullOrEmpty(group.SourcePath))
        {
            try
            {
                AppendLog($"正在获取 {group.SourcePath} 的日志...");
                
                var dialog = new SvnLogDialog(_svnService, group.SourcePath)
                {
                    Owner = System.Windows.Application.Current.MainWindow
                };

                if (dialog.ShowDialog() == true && dialog.SelectedRevisions.Any())
                {
                    var revisions = string.Join(",", dialog.SelectedRevisions.Select(r => r.Number));
                    group.RevisionNumbers = revisions;
                    AppendLog($"已选择版本号：{revisions}");
                }
            }
            catch (Exception ex)
            {
                var errorMessage = $"获取日志失败：{ex.Message}";
                AppendLog(errorMessage, LogColor.Error);
                System.Windows.MessageBox.Show(errorMessage, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    public void SetLogTextBox(RichTextBox logTextBox)
    {
        _logTextBox = logTextBox;
    }
}