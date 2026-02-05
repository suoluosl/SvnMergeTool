namespace SvnBatchTool.Core.Models;

public class SvnLogEntry
{
    public long Number { get; set; }
    public string Author { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string Message { get; set; } = string.Empty;
} 