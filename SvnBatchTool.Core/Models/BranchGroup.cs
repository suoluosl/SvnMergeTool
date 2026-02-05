using Microsoft.Toolkit.Mvvm.ComponentModel;
using Microsoft.Toolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace SvnBatchTool.Core.Models;

public class BranchGroup : ObservableObject
{
    private string _sourcePath = string.Empty;
    private string _groupName = string.Empty;
    private bool _isEnabled = true;
    private string _revisionNumbers = string.Empty;

    [JsonInclude]
    public string GroupName
    {
        get => _groupName;
        set => SetProperty(ref _groupName, value);
    }

    [JsonInclude]
    public string SourcePath
    {
        get => _sourcePath;
        set => SetProperty(ref _sourcePath, value);
    }

    [JsonInclude]
    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    [JsonIgnore]
    public string RevisionNumbers
    {
        get => _revisionNumbers;
        set => SetProperty(ref _revisionNumbers, value);
    }

    [JsonInclude]
    public ObservableCollection<TargetBranch> TargetBranches { get; private set; } = new();

    [JsonIgnore]
    public IRelayCommand SelectSourceFolderCommand { get; }
    
    [JsonIgnore]
    public IRelayCommand AddTargetBranchCommand { get; }
    
    [JsonIgnore]
    public IRelayCommand<TargetBranch> RemoveTargetBranchCommand { get; }

    [JsonIgnore]
    public IRelayCommand DeleteGroupCommand { get; }

    [JsonIgnore]
    public IRelayCommand ShowSvnLogCommand { get; }

    [JsonConstructor]
    public BranchGroup()
    {
        SelectSourceFolderCommand = new RelayCommand(ExecuteSelectSourceFolder);
        AddTargetBranchCommand = new RelayCommand(ExecuteAddTargetBranch);
        RemoveTargetBranchCommand = new RelayCommand<TargetBranch>(ExecuteRemoveTargetBranch);
        DeleteGroupCommand = new RelayCommand(ExecuteDeleteGroup);
        ShowSvnLogCommand = new RelayCommand(ExecuteShowSvnLog);
    }

    private void ExecuteSelectSourceFolder()
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog();
        if (!string.IsNullOrEmpty(SourcePath))
        {
            dialog.InitialDirectory = SourcePath;
        }
        
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            SourcePath = dialog.SelectedPath;
        }
    }

    private void ExecuteAddTargetBranch()
    {
        TargetBranches.Add(new TargetBranch());
    }

    private void ExecuteRemoveTargetBranch(TargetBranch? branch)
    {
        if (branch != null)
        {
            TargetBranches.Remove(branch);
        }
    }

    private void ExecuteDeleteGroup()
    {
        DeleteRequested?.Invoke(this, EventArgs.Empty);
    }

    private void ExecuteShowSvnLog()
    {
        if (string.IsNullOrEmpty(SourcePath))
        {
            return;
        }
        ShowSvnLogRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? DeleteRequested;
    public event EventHandler? ShowSvnLogRequested;
} 