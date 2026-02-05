using System.Text.Json;
using System.Text.Json.Serialization;
using SvnBatchTool.Core.Models;

namespace SvnBatchTool.Core.Services;

public class SettingsService
{
    private readonly string _settingsPath;
    private AppSettings _settings;
    private readonly JsonSerializerOptions _jsonOptions;

    public SettingsService()
    {
        _settingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SvnBatchTool",
            "settings.json"
        );
        
        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            ReferenceHandler = ReferenceHandler.Preserve,
            IncludeFields = true,
            PropertyNameCaseInsensitive = true
        };
        
        _settings = LoadSettings();
    }

    private AppSettings LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions);
                if (settings != null)
                {
                    // 确保集合不为空
                    settings.BranchGroups ??= new List<BranchGroup>();
                    return settings;
                }
            }
        }
        catch (Exception ex)
        {
            // 记录错误但继续使用新设置
            System.Diagnostics.Debug.WriteLine($"加载设置失败: {ex.Message}");
        }
        return new AppSettings { BranchGroups = new List<BranchGroup>() };
    }

    public void SaveSettings()
    {
        try
        {
            var directory = Path.GetDirectoryName(_settingsPath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var json = JsonSerializer.Serialize(_settings, _jsonOptions);
            File.WriteAllText(_settingsPath, json);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"保存设置失败: {ex.Message}");
        }
    }

    public List<BranchGroup> GetBranchGroups() => _settings.BranchGroups ?? new List<BranchGroup>();

    public void SaveBranchGroups(List<BranchGroup> groups)
    {
        _settings.BranchGroups = groups;
        SaveSettings();
    }
} 