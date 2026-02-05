using Microsoft.Toolkit.Mvvm.ComponentModel;
using Microsoft.Toolkit.Mvvm.Input;
using System.Text.Json.Serialization;

namespace SvnBatchTool.Core.Models;

public class TargetBranch : ObservableObject
{
    private string _path = string.Empty;

    [JsonInclude]
    public string Path
    {
        get => _path;
        set => SetProperty(ref _path, value);
    }

    [JsonIgnore]
    public IRelayCommand SelectFolderCommand { get; }

    public TargetBranch()
    {
        SelectFolderCommand = new RelayCommand(ExecuteSelectFolder);
    }

    private void ExecuteSelectFolder()
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog();
        if (!string.IsNullOrEmpty(Path))
        {
            dialog.InitialDirectory = Path;
        }
        
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            Path = dialog.SelectedPath;
        }
    }
} 