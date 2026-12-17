using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.UI;
using UnityEngine;

namespace BugOut.Judge
{
    public enum VerdictKind { Accepted, WrongAnswer, TimeLimitExceeded, SyntaxError, RuntimeError, DuelLost }

    public class JudgeVerdict
    {
        public VerdictKind Kind;
        public bool Passed => Kind == VerdictKind.Accepted;
        public bool UsedEasyWipe;
        public int Tokens, TotalOps, TestsPassed, TotalTests;
        public string Tier = "", Header = "", Details = "";
    }

    /// <summary>
    /// Runs StreamingAssets/Judge/judge_runner.py asynchronously with a 2.5s timeout and dispatches JSON verdicts.
    /// </summary>
    public class BugOutJudgeManager : MonoBehaviour
    {
        public static BugOutJudgeManager Instance { get; private set; }
        public event Action<CodingTerminalInteractable, BugOutTaskId, JudgeVerdict> OnTaskJudged;

        private const int TimeoutMs = 2500;
        private readonly ConcurrentQueue<Action> _queue = new ConcurrentQueue<Action>();
        private bool _busy;

        [Serializable] private class Req { public string taskId, code; public bool easyWipe, isDamonVoice, sliceUnlocked, counterUnlocked, dequeUnlocked; public int tokens, parTokens; }
        [Serializable] private class Res { public string kind, tier, header, details; public bool usedEasyWipe; public int tokens, totalOps, testsPassed, totalTests; }

        public static BugOutJudgeManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<BugOutJudgeManager>();
            Instance = ex != null ? ex : new GameObject("BugOut_JudgeManager").AddComponent<BugOutJudgeManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            HookTerminal();
        }

        public void HookTerminal()
        {
            var ui = TerminalUIController.EnsureInstance();
            ui.OnCodeSubmitted -= OnSubmit;
            ui.OnCodeSubmitted += OnSubmit;
        }

        private void Update() { while (_queue.TryDequeue(out var a)) a?.Invoke(); }

        private void OnSubmit(CodingTerminalInteractable terminal, BugOutTaskId taskId, string code, bool easyWipe)
        {
            if (_busy) return;
            var gs = GameStateManager.EnsureInstance();
            if (gs.IsTaskSolved(taskId)) return; // Already locked/solved

            _busy = true;
            var ui = TerminalUIController.EnsureInstance();
            var spec = BugOutTaskCatalog.Get(taskId);

            string script = Path.Combine(Application.streamingAssetsPath, "Judge", "judge_runner.py");
            string bundled = Path.Combine(Application.streamingAssetsPath, "Judge", "python", "python.exe");
            var req = new Req
            {
                taskId = taskId.ToString(), code = code ?? "", easyWipe = easyWipe,
                tokens = BugOutTaskCatalog.CountPythonTokens(code), parTokens = spec.ParTokens,
                isDamonVoice = spec.IsDamonVoice, sliceUnlocked = gs.IsExploitUnlocked("slice_step"),
                counterUnlocked = gs.IsExploitUnlocked("counter"), dequeUnlocked = gs.IsExploitUnlocked("deque")
            };
            string json = JsonUtility.ToJson(req);
            ui.SetVerdictOutput("RUNNING PYTHON JUDGE...", "Executing sandboxed tests...", new Color(0f, 0.85f, 1f));

            Task.Run(() =>
            {
                var v = RunPython(script, bundled, json, req.tokens);
                _queue.Enqueue(() =>
                {
                    _busy = false;
                    Color c = v.Passed ? (v.UsedEasyWipe ? new Color(1f, 0.55f, 0.15f) : new Color(0f, 1f, 0.55f)) : new Color(1f, 0.18f, 0.34f);
                    ui.SetVerdictOutput(v.Header, v.Details, c);
                    if (v.Passed)
                    {
                        gs.MarkTaskSolved(taskId, v.UsedEasyWipe);
                        ui.LockActiveTaskAsSolved();
                    }
                    else
                    {
                        StealthAlertHUD.EnsureInstance().ReportHeat(0.5f, "TERMINAL TRACE", $"{v.Header} (+0.5 Heat)");
                    }
                    OnTaskJudged?.Invoke(terminal, taskId, v);
                });
            });
        }

        private static JudgeVerdict RunPython(string scriptPath, string bundledPy, string jsonIn, int tokens)
        {
            if (!File.Exists(scriptPath)) return Err(tokens, "JUDGE MISSING", $"Missing script: {scriptPath}");
            var utf8 = new UTF8Encoding(false);
            var psi = new ProcessStartInfo
            {
                FileName = File.Exists(bundledPy) ? bundledPy : "python",
                Arguments = $"-I -B \"{scriptPath}\"",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = utf8, StandardOutputEncoding = utf8, StandardErrorEncoding = utf8
            };
            try
            {
                using var proc = Process.Start(psi);
                if (proc == null) return Err(tokens, "PYTHON ERROR", "Could not start Python process.");
                proc.StandardInput.Write(jsonIn);
                proc.StandardInput.Close();
                var outT = proc.StandardOutput.ReadToEndAsync();
                var errT = proc.StandardError.ReadToEndAsync();
                if (!proc.WaitForExit(TimeoutMs))
                {
                    try { proc.Kill(); } catch { }
                    return new JudgeVerdict { Kind = VerdictKind.TimeLimitExceeded, Tokens = tokens, Header = "TIME LIMIT EXCEEDED", Details = $"Exceeded {TimeoutMs / 1000.0:0.0}s — check for infinite loops or O(N^2) work." };
                }
                string stdout = outT.Result.Trim(), stderr = errT.Result.Trim();
                if (string.IsNullOrEmpty(stdout)) return Err(tokens, "PYTHON RUNTIME ERROR", string.IsNullOrEmpty(stderr) ? "No output from judge." : stderr);

                var r = JsonUtility.FromJson<Res>(stdout);
                Enum.TryParse(r.kind, out VerdictKind kind);
                return new JudgeVerdict { Kind = kind, UsedEasyWipe = r.usedEasyWipe, Tokens = r.tokens, TotalOps = r.totalOps, TestsPassed = r.testsPassed, TotalTests = r.totalTests, Tier = r.tier ?? "", Header = r.header ?? "", Details = r.details ?? "" };
            }
            catch (Exception ex) { return Err(tokens, "PYTHON NOT FOUND", $"Ensure Python 3 is installed on PATH.\n({ex.Message})"); }
        }

        private static JudgeVerdict Err(int tok, string h, string d) => new JudgeVerdict { Kind = VerdictKind.RuntimeError, Tokens = tok, Header = h, Details = d };
    }
}
