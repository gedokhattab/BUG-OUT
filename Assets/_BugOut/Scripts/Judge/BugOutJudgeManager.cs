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
        public int Tokens;
        public int TotalOps;
        public int TestsPassed;
        public int TotalTests;
        public string Tier = "";
        public string Header = "";
        public string Details = "";
    }

    /// <summary>
    /// Spawns real Python (StreamingAssets/Judge/judge_runner.py) asynchronously with a strict timeout
    /// and feeds JSON verdicts back to TerminalUIController and Milestone 3/5 world events.
    /// </summary>
    public class BugOutJudgeManager : MonoBehaviour
    {
        public static BugOutJudgeManager Instance { get; private set; }

        /// <summary>Milestones 3 & 5 subscribe here to open doors, trigger Frankie's decoy, flip Victor's glass, or end the game.</summary>
        public event Action<CodingTerminalInteractable, BugOutTaskId, JudgeVerdict> OnTaskJudged;

        private const int TimeoutMs = 2500;
        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
        private bool _evaluating;

        [Serializable]
        private class JudgeRequest
        {
            public string taskId;
            public string code;
            public bool easyWipe;
            public int tokens;
            public int parTokens;
            public bool isDamonVoice;
            public bool sliceUnlocked;
            public bool counterUnlocked;
            public bool dequeUnlocked;
        }

        [Serializable]
        private class JudgeResponse
        {
            public string kind;
            public bool usedEasyWipe;
            public int tokens;
            public int totalOps;
            public int testsPassed;
            public int totalTests;
            public string tier;
            public string header;
            public string details;
        }

        public static BugOutJudgeManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<BugOutJudgeManager>();
            Instance = existing != null ? existing : new GameObject("BugOut_JudgeManager").AddComponent<BugOutJudgeManager>();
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
            ui.OnCodeSubmitted -= HandleSubmission;
            ui.OnCodeSubmitted += HandleSubmission;
        }

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out var action)) action?.Invoke();
        }

        private void HandleSubmission(CodingTerminalInteractable terminal, BugOutTaskId taskId, string code, bool easyWipe)
        {
            if (_evaluating) return;
            _evaluating = true;

            var ui = TerminalUIController.EnsureInstance();
            var gs = GameStateManager.EnsureInstance();
            var spec = BugOutTaskCatalog.Get(taskId);

            string scriptPath = Path.Combine(Application.streamingAssetsPath, "Judge", "judge_runner.py");
            string bundledPy = Path.Combine(Application.streamingAssetsPath, "Judge", "python", "python.exe");

            var req = new JudgeRequest
            {
                taskId = taskId.ToString(),
                code = code ?? "",
                easyWipe = easyWipe,
                tokens = BugOutTaskCatalog.CountPythonTokens(code),
                parTokens = spec.ParTokens,
                isDamonVoice = spec.IsDamonVoice,
                sliceUnlocked = gs.IsExploitUnlocked("slice_step"),
                counterUnlocked = gs.IsExploitUnlocked("counter"),
                dequeUnlocked = gs.IsExploitUnlocked("deque")
            };
            string jsonIn = JsonUtility.ToJson(req);

            ui.SetVerdictOutput("RUNNING PYTHON JUDGE...", "Executing sandboxed tests...", new Color(0f, 0.85f, 1f));

            Task.Run(() =>
            {
                JudgeVerdict verdict = RunPythonProcess(scriptPath, bundledPy, jsonIn, req.tokens);
                _mainThreadQueue.Enqueue(() =>
                {
                    _evaluating = false;
                    Color col = verdict.Passed
                        ? (verdict.UsedEasyWipe ? new Color(1f, 0.55f, 0.15f) : new Color(0f, 1f, 0.55f))
                        : new Color(1f, 0.18f, 0.34f);
                    ui.SetVerdictOutput(verdict.Header, verdict.Details, col);
                    OnTaskJudged?.Invoke(terminal, taskId, verdict);
                });
            });
        }

        private static JudgeVerdict RunPythonProcess(string scriptPath, string bundledPy, string jsonIn, int tokens)
        {
            if (!File.Exists(scriptPath))
                return ErrorVerdict(tokens, "JUDGE MISSING", $"Missing script: {scriptPath}");

            string exe = File.Exists(bundledPy) ? bundledPy : "python";
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = $"-I -B \"{scriptPath}\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = new UTF8Encoding(false),
                StandardErrorEncoding = new UTF8Encoding(false)
            };

            try
            {
                using var proc = Process.Start(psi);
                if (proc == null) return ErrorVerdict(tokens, "PYTHON ERROR", "Could not start Python process.");

                proc.StandardInput.Write(jsonIn);
                proc.StandardInput.Close();

                Task<string> outTask = proc.StandardOutput.ReadToEndAsync();
                Task<string> errTask = proc.StandardError.ReadToEndAsync();

                if (!proc.WaitForExit(TimeoutMs))
                {
                    try { proc.Kill(); } catch { }
                    return new JudgeVerdict
                    {
                        Kind = VerdictKind.TimeLimitExceeded,
                        Tokens = tokens,
                        Header = "TIME LIMIT EXCEEDED",
                        Details = $"Execution exceeded {TimeoutMs / 1000.0:0.0}s — check for infinite loops or O(N^2) work."
                    };
                }

                string stdout = outTask.Result.Trim();
                string stderr = errTask.Result.Trim();
                if (string.IsNullOrEmpty(stdout))
                    return ErrorVerdict(tokens, "PYTHON RUNTIME ERROR", string.IsNullOrEmpty(stderr) ? "No output from judge." : stderr);

                var res = JsonUtility.FromJson<JudgeResponse>(stdout);
                Enum.TryParse(res.kind, out VerdictKind kind);
                return new JudgeVerdict
                {
                    Kind = kind,
                    UsedEasyWipe = res.usedEasyWipe,
                    Tokens = res.tokens,
                    TotalOps = res.totalOps,
                    TestsPassed = res.testsPassed,
                    TotalTests = res.totalTests,
                    Tier = res.tier ?? "",
                    Header = res.header ?? "",
                    Details = res.details ?? ""
                };
            }
            catch (Exception ex)
            {
                return ErrorVerdict(tokens, "PYTHON NOT FOUND", $"Ensure Python 3 is installed on PATH.\n({ex.Message})");
            }
        }

        private static JudgeVerdict ErrorVerdict(int tokens, string header, string details) =>
            new JudgeVerdict { Kind = VerdictKind.RuntimeError, Tokens = tokens, Header = header, Details = details };
    }
}
