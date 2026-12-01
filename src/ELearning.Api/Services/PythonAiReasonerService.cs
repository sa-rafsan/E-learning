using System.Diagnostics;
using System.Text.Json;

namespace ELearning.Api.Services;

public sealed class PythonAiReasonerService : IDisposable
{
    public sealed record PythonAnalysisResult(
        string? Normalized,
        string? Intent,
        float Confidence,
        string? SecondIntent,
        float SecondConfidence,
        string? BatchTerm,
        string? SectionTerm,
        string[]? SearchTerms,
        bool AsksCount,
        bool AsksEmail,
        bool AsksStudentId,
        bool AsksPhone,
        bool AsksTeacher,
        bool AsksSchedule,
        bool AsksOwnInfo);

    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Process? _process;
    private readonly string _scriptPath;

    public PythonAiReasonerService()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidate = Path.Combine(baseDir, "Python", "ai_reasoner.py");
        if (!File.Exists(candidate))
        {
            candidate = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "ELearning.Api", "Python", "ai_reasoner.py"));
        }
        _scriptPath = candidate;
    }

    public async Task<PythonAnalysisResult?> AnalyzeAsync(string question, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(question) || !File.Exists(_scriptPath))
        {
            return null;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            EnsureProcessRunning();
            if (_process is null || _process.HasExited) return null;

            var payload = JsonSerializer.Serialize(new { question });
            await _process.StandardInput.WriteLineAsync(payload);
            await _process.StandardInput.FlushAsync(cancellationToken);

            var line = await _process.StandardOutput.ReadLineAsync(cancellationToken);
            if (string.IsNullOrWhiteSpace(line)) return null;

            return JsonSerializer.Deserialize<PythonAnalysisResult>(line, JsonOptions);
        }
        catch
        {
            ResetProcess();
            return null;
        }
        finally
        {
            _lock.Release();
        }
    }

    private void EnsureProcessRunning()
    {
        if (_process is { HasExited: false }) return;

        ResetProcess();
        var psi = new ProcessStartInfo
        {
            FileName = "python",
            Arguments = $"\"{_scriptPath}\"",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        _process = Process.Start(psi);
    }

    private void ResetProcess()
    {
        if (_process is null) return;
        try { if (!_process.HasExited) _process.Kill(entireProcessTree: true); } catch { /* ignore */ }
        _process.Dispose();
        _process = null;
    }

    public void Dispose()
    {
        ResetProcess();
        _lock.Dispose();
    }
}

