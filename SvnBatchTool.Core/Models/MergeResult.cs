namespace SvnBatchTool.Core.Models;

public class MergeResult
{
    public string SourcePath { get; set; } = string.Empty;
    public string TargetPath { get; set; } = string.Empty;
    public List<long> SuccessRevisions { get; } = new();
    public List<(long Revision, string Error)> FailedRevisions { get; } = new();

    public bool HasFailures => FailedRevisions.Count > 0;

    public string GetSummary()
    {
        var successText = SuccessRevisions.Count > 0 
            ? $"成功合并版本: {string.Join(", ", SuccessRevisions.Select(r => $"r{r}"))}" 
            : "没有成功合并的版本";

        var failureText = FailedRevisions.Count > 0
            ? $"合并失败版本: {string.Join(", ", FailedRevisions.Select(f => $"r{f.Revision}({f.Error})"))}"
            : string.Empty;

        return $"从 {SourcePath} 合并到 {TargetPath}:\n{successText}\n{failureText}".Trim();
    }
} 