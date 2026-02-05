using System.Diagnostics;
using SvnBatchTool.Core.Interfaces;
using SvnBatchTool.Core.Exceptions;
using System.Xml;
using SvnBatchTool.Core.Models;

namespace SvnBatchTool.Core.Services;

public class SvnService : ISvnService
{
    public event Action<string>? LogReceived;

    private async Task<(bool Success, string Output, string Error)> ExecuteSvnCommand(
        string arguments, 
        string workingDirectory,
        bool outputDetailLog = true)
    {
        LogReceived?.Invoke($"执行命令: svn {arguments}");
        LogReceived?.Invoke($"工作目录: {workingDirectory}");

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "svn",
            Arguments = arguments,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8
        };

        var output = new List<string>();
        var error = new List<string>();

        process.OutputDataReceived += (sender, e) => 
        {
            if (e.Data != null)
            {
                if (outputDetailLog)
                {
                    LogReceived?.Invoke(e.Data);
                }
                output.Add(e.Data);
            }
        };
        process.ErrorDataReceived += (sender, e) => 
        {
            if (e.Data != null)
            {
                LogReceived?.Invoke($"[错误] {e.Data}");
                error.Add(e.Data);
            }
        };

        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync();

            var success = process.ExitCode == 0;
            LogReceived?.Invoke($"命令执行{(success ? "成功" : "失败")}，退出代码: {process.ExitCode}");

            return (
                success,
                string.Join(Environment.NewLine, output),
                string.Join(Environment.NewLine, error)
            );
        }
        catch (Exception ex)
        {
            LogReceived?.Invoke($"[错误] 执行命令异常: {ex.Message}");
            return (false, string.Empty, ex.Message);
        }
    }

    public async Task<bool> UpdateRepository(string path)
    {
        LogReceived?.Invoke($"开始更新仓库: {path}");
        var result = await ExecuteSvnCommand("update --non-interactive", path);
        if (!result.Success)
        {
            throw new SvnOperationException($"更新失败: {result.Error}");
        }
        LogReceived?.Invoke("仓库更新完成");
        return true;
    }

    public async Task<(bool Success, IList<string> ChangedFiles)> MergeRevisions(string path, string sourcePath, long startRevision, long endRevision)
    {
        try
        {
            // 如果源路径不是 URL 格式，则转换为 URL
            var sourceUrl = await GetSvnUrl(sourcePath);

            // 先执行试运行合并，检查是否有冲突
            var dryRunArgs = $"merge --dry-run -r {startRevision}:{endRevision} {sourceUrl} --non-interactive";
            var dryRunResult = await ExecuteSvnCommand(dryRunArgs, path, outputDetailLog: true);

            // 分析试运行输出来判断合并状态
            var hasConflict = dryRunResult.Output.Contains("Tree conflicts:") || 
                             dryRunResult.Output.Contains("Conflict discovered") ||
                             dryRunResult.Output.Contains("Summary of conflicts:") ||
                             dryRunResult.Output.Contains("Merged with conflicts:");

            var hasError = dryRunResult.Output.Contains("Merge tracking not allowed") ||
                          dryRunResult.Output.Contains("Unable to merge") ||
                          dryRunResult.Output.Contains("svn: E");

            // 从试运行输出中获取将要修改的文件列表
            var changedFiles = new List<string>();
            var lines = dryRunResult.Output.Split('\n');
            foreach (var line in lines)
            {
                var trimmedLine = line.Trim();
                if (string.IsNullOrEmpty(trimmedLine)) continue;
                
                // SVN dry-run 输出格式：操作 + 空格 + 文件路径
                if (trimmedLine[0] is 'A' or 'D' or 'U' or 'C' or 'G' or 'M')
                {
                    changedFiles.Add(trimmedLine);
                }
            }

            if (hasConflict)
            {
                LogReceived?.Invoke("[错误] 检测到合并冲突：");
                // 提取冲突详情
                foreach (var line in lines)
                {
                    if (line.Contains("Summary of conflicts:") ||
                        line.Contains("Tree conflicts:") ||
                        line.Contains("  C "))
                    {
                        LogReceived?.Invoke($"[冲突] {line.Trim()}");
                    }
                }
                return (false, changedFiles);
            }

            if (hasError || !dryRunResult.Success)
            {
                LogReceived?.Invoke("[错误] 合并检查失败");
                return (false, changedFiles);
            }

            // 如果试运行成功，执行实际合并
            LogReceived?.Invoke("合并检查通过，开始执行实际合并...");
            // --ignore-ancestry作用为合并时不记录合并信息（mergeinfo），默认merge操作会记录合并信息导致父文件夹处于被修改状态（Recording mergeinfo for merge of r505932 into '.':）
            var mergeArgs = $"merge --ignore-ancestry -r {startRevision}:{endRevision} {sourceUrl} --non-interactive --accept=postpone";
            var mergeResult = await ExecuteSvnCommand(mergeArgs, path, outputDetailLog: true);

            if (!mergeResult.Success)
            {
                LogReceived?.Invoke("[错误] 实际合并失败");
                return (false, changedFiles);
            }

            // 记录合并信息
            // var recordArgs = $"merge --record-only -r {startRevision}:{endRevision} {sourceUrl}";
            // await ExecuteSvnCommand(recordArgs, path, outputDetailLog: false);

            return (true, changedFiles);
        }
        catch (Exception ex)
        {
            LogReceived?.Invoke($"[错误] 合并过程异常: {ex.Message}");
            return (false, new List<string>());
        }
    }

    public async Task<string> GetSvnUrl(string sourcePath, bool branchNameOnly = false)
    {
        string sourceUrl = sourcePath;
        if (!sourcePath.StartsWith("http://") && !sourcePath.StartsWith("https://"))
        {
            var result = await ExecuteSvnCommand("info --xml", sourcePath, outputDetailLog: false);
            if (!result.Success)
            {
                LogReceived?.Invoke($"[错误] 获取源路径信息失败: {result.Error}");
                return sourceUrl;
            }

            var doc = new XmlDocument();
            doc.LoadXml(result.Output);
            sourceUrl = doc.SelectSingleNode("//url")?.InnerText ?? sourcePath;
        }
        
        if (branchNameOnly)
        {
            var parts = sourceUrl.Split('/');
            sourceUrl = parts[^1];
        }

        return sourceUrl;
    }

    private IList<string> ParseStatusOutput(string output)
    {
        var files = new List<string>();
        var lines = output.Split(Environment.NewLine);
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line) || 
                line.StartsWith("Summary of conflicts:") || 
                line.StartsWith("Tree conflicts:") ||
                !char.IsLetter(line[0]))
                continue;

            // 保持完整的状态输出行，包括状态字符和文件路径
            files.Add(line.TrimEnd());
        }
        return files;
    }

    public async Task<IList<long>> GetRevisions(string path)
    {
        var result = await ExecuteSvnCommand("log -q", path);
        if (!result.Success)
        {
            throw new SvnOperationException($"获取版本历史失败: {result.Error}");
        }

        var revisions = new List<long>();
        var lines = result.Output.Split(Environment.NewLine);
        foreach (var line in lines)
        {
            if (line.StartsWith("r"))
            {
                var revStr = line.Split('|')[0].Trim('r', ' ');
                if (long.TryParse(revStr, out var revision))
                {
                    revisions.Add(revision);
                }
            }
        }
        return revisions;
    }

    public async Task<IEnumerable<SvnLogEntry>> GetLogAsync(string path, int limit = 20, long? startRevision = null)
    {
        var logs = new List<SvnLogEntry>();
        
        try
        {
            LogReceived?.Invoke($"正在获取 {path} 的日志...");

            // 如果有起始版本号，则从前一个版本开始获取
            var revisionRange = startRevision.HasValue ? $"-r {startRevision.Value - 1}:1" : "-r HEAD:1";
            var result = await ExecuteSvnCommand($"log --xml --limit {limit} {revisionRange}", path, outputDetailLog: false);
            if (!result.Success)
            {
                throw new SvnOperationException($"获取日志失败: {result.Error}");
            }

            var doc = new XmlDocument();
            doc.LoadXml(result.Output);

            var logEntries = doc.SelectNodes("//logentry");
            if (logEntries != null)
            {
                foreach (XmlNode entry in logEntries)
                {
                    var revision = long.Parse(entry.Attributes?["revision"]?.Value ?? "0");
                    var author = entry.SelectSingleNode("author")?.InnerText ?? string.Empty;
                    var date = DateTime.Parse(entry.SelectSingleNode("date")?.InnerText ?? DateTime.Now.ToString());
                    var message = entry.SelectSingleNode("msg")?.InnerText ?? string.Empty;

                    logs.Add(new SvnLogEntry
                    {
                        Number = revision,
                        Author = author,
                        Date = date,
                        Message = message
                    });
                }
            }

            LogReceived?.Invoke($"成功获取到 {logs.Count} 条日志记录");
        }
        catch (Exception ex)
        {
            LogReceived?.Invoke($"获取日志失败：{ex.Message}");
            throw;
        }

        return logs.OrderByDescending(l => l.Number);
    }

    public async Task<IEnumerable<string>> GetPendingChanges(string path)
    {
        var result = await ExecuteSvnCommand("status", path);
        if (!result.Success)
        {
            throw new SvnOperationException($"获取待提交文件列表失败: {result.Error}");
        }

        var changes = new List<string>();
        var lines = result.Output.Split(Environment.NewLine);
        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line[0] != ' ') // 有修改的文件
            {
                changes.Add(line);
            }
        }
        return changes;
    }

    public async Task<bool> CommitChanges(string path, IEnumerable<string> files, string message)
    {
        var fileArgs = string.Join(" ", files);
        var result = await ExecuteSvnCommand($"commit {fileArgs} -m \"{message}\"", path);
        return result.Success;
    }

    public async Task<bool> RevertChanges(string path, IEnumerable<string> files)
    {
        var fileArgs = string.Join(" ", files);
        var result = await ExecuteSvnCommand($"revert {fileArgs}", path);
        return result.Success;
    }
}