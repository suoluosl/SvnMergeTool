using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using SvnBatchTool.Core.Interfaces;
using MessageBox = System.Windows.MessageBox;

namespace SvnBatchTool.UI.Views;

public partial class CommitDialog : Window
{
    private readonly ISvnService _svnService;
    private readonly string _targetPath;
    private readonly Action<string> _logCallback;
    private readonly IList<string> _changedFiles;

    public bool CanCommit
    {
        get { return (bool)GetValue(CanCommitProperty); }
        set { SetValue(CanCommitProperty, value); }
    }

    public static readonly DependencyProperty CanCommitProperty =
        DependencyProperty.Register("CanCommit", typeof(bool), typeof(CommitDialog), 
            new PropertyMetadata(true));

    public CommitDialog(ISvnService svnService, string targetPath, IEnumerable<string> changes, 
        Action<string> logCallback, string defaultCommitMessage = "合并修改")
    {
        InitializeComponent();
        _svnService = svnService;
        _targetPath = targetPath;
        _logCallback = logCallback;
        _changedFiles = new List<string>();

        // 填充列表
        foreach (var change in changes)
        {
            // 跳过冲突信息行和空行
            if (string.IsNullOrWhiteSpace(change) || 
                change.StartsWith("Summary of conflicts:") || 
                change.StartsWith("Tree conflicts:") ||
                !char.IsLetter(change[0]))
                continue;

            var status = change[0].ToString();
            // SVN 状态输出格式为：'X      path'，其中 X 是状态字符，后面跟着 6 个空格
            var filePath = change.Substring(1).TrimStart(); // 只去掉第一个状态字符，然后清理前导空格
            _changedFiles.Add(filePath);
            ChangesListView.Items.Add(new { Status = status, Path = filePath });
        }

        // 设置默认的提交信息
        CommitMessageTextBox.Text = defaultCommitMessage;
    }

    private async void CommitButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(CommitMessageTextBox.Text))
        {
            MessageBox.Show("请输入提交说明", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var success = await _svnService.CommitChanges(_targetPath, _changedFiles, CommitMessageTextBox.Text);
            if (success)
            {
                _logCallback($"成功提交修改到 {_targetPath}");
                DialogResult = true;
                Close();
            }
            else
            {
                _logCallback($"提交修改到 {_targetPath} 失败");
                MessageBox.Show("提交失败，请查看日志了解详细信息", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            _logCallback($"提交修改时发生错误：{ex.Message}");
            MessageBox.Show($"提交时发生错误：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void RevertButton_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show("确定要回滚所有修改吗？此操作不可恢复！", "确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
        {
            try
            {
                var success = await _svnService.RevertChanges(_targetPath, _changedFiles);
                if (success)
                {
                    _logCallback($"成功回滚 {_targetPath} 的修改");
                    DialogResult = false;
                    Close();
                }
                else
                {
                    _logCallback($"回滚 {_targetPath} 的修改失败");
                    MessageBox.Show("回滚失败，请查看日志了解详细信息", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                _logCallback($"回滚修改时发生错误：{ex.Message}");
                MessageBox.Show($"回滚时发生错误：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
} 