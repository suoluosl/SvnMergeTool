using System.Collections.Generic;
using System.Threading.Tasks;
using System;
using SvnBatchTool.Core.Models;

namespace SvnBatchTool.Core.Interfaces
{
    public interface ISvnService
    {
        event Action<string>? LogReceived;
        Task<bool> UpdateRepository(string path);
        Task<IList<long>> GetRevisions(string path);
        Task<IEnumerable<SvnLogEntry>> GetLogAsync(string path, int limit = 20, long? startRevision = null);
        Task<(bool Success, IList<string> ChangedFiles)> MergeRevisions(string path, string sourcePath, long startRevision, long endRevision);
        Task<IEnumerable<string>> GetPendingChanges(string path);
        Task<bool> CommitChanges(string path, IEnumerable<string> files, string message);
        Task<bool> RevertChanges(string path, IEnumerable<string> files);
        Task<string> GetSvnUrl(string sourcePath, bool branchNameOnly = false);
    }
}