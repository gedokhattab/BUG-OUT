using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace BugOut.Core
{
    public enum BugOutTaskId { Level1_BadgeChecksum, Level2_ElevatorPassword, Level3A_VanceDuel, Level3B_FirewallMaze, Level3B_FinalChoice }

    public class BugOutTaskSpec
    {
        public BugOutTaskId Id;
        public string Title, Subtitle, PromptBody, SampleBlock, ConstraintsText, StarterCode;
        public string AlternateStarterCode, AlternatePromptBody, ExploitId, ExploitDisplayName, HintTier1, HintTier2;
        public bool IsDamonVoice, HasDualChoiceTabs;
        public int ParTokens;
    }

    public static class BugOutTaskCatalog
    {
        private static readonly Regex TokenPattern = new Regex(
            @"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|//|==|!=|<=|>=|\+=|-=|\*=|\^=|&=|\|=|[A-Za-z_][A-Za-z0-9_]*|\d+|[+\-*/%^&=<>()\[\]{}:,.]",
            RegexOptions.Compiled);

        public static int CountPythonTokens(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return 0;
            int count = 0;
            foreach (string raw in code.Replace("\r\n", "\n").Split('\n'))
            {
                string line = StripComment(raw);
                if (!string.IsNullOrWhiteSpace(line)) count += TokenPattern.Matches(line).Count;
            }
            return count;
        }

        private static string StripComment(string line)
        {
            bool sq = false, dq = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '\\' && (sq || dq)) { i++; continue; }
                if (c == '\'' && !dq) sq = !sq;
                else if (c == '"' && !sq) dq = !dq;
                else if (c == '#' && !sq && !dq) return line.Substring(0, i);
            }
            return line;
        }

        public static readonly string LanguageCheatSheet =
@"BUG OUT // PYTHON SANDBOX CHEAT SHEET
-------------------------------------------------
• Define your answer inside:   def solve(...):
• Return the result directly — no input() or print() needed.
• Loops:       for x in arr:   |   for i in range(n - 1, -1, -1):
               while cond:     |   break / continue
• Logic:       if / elif / else   |   and / or / not
• Math & Bits: +  -  *  //  %  ^ (XOR)  & (AND)  | (OR)
• Containers:  list [], dict {}, set(), tuple (a, b)
• Helpers:     len(x), min(a, b), max(a, b), range(...), sorted(x),
               d.get(k, 0), s.isdigit(), arr.append(v), arr.pop(0)
• Slicing:     s[a:b]  (s[::-1] locked on L1 unless exploit found)
• Metrics:     SIZE = tokens inside solve(...) | WORK = interpreter ops
• Editor Tips: [Tab] = 4 spaces | [Enter] auto-indents after ':'";

        private static Dictionary<BugOutTaskId, BugOutTaskSpec> _specs;
        public static BugOutTaskSpec Get(BugOutTaskId id) => (_specs ??= BuildCatalog())[id];

        private static Dictionary<BugOutTaskId, BugOutTaskSpec> BuildCatalog() => new Dictionary<BugOutTaskId, BugOutTaskSpec>
        {
            [BugOutTaskId.Level1_BadgeChecksum] = new BugOutTaskSpec
            {
                Id = BugOutTaskId.Level1_BadgeChecksum,
                Title = "LEVEL 1 // BADGE CHECKSUM",
                Subtitle = "Lobby Elevator Access — Handler: IRIS",
                PromptBody = "\"TERMINATED.\" That's all your old badge says. Haru Sato is watching the reception desk, and the elevator is your only way up.\n\nWrite solve(s). Given a string s of English letters and digits, extract ONLY the digits ('0'..'9') and return them in reverse order, preserving every digit.\nIf s contains no digits, return \"\".",
                SampleBlock = "Ex 1: solve(\"a4x9b2k1\")  -> \"1294\"\nEx 2: solve(\"BUGOUT\")    -> \"\"\nEx 3: solve(\"V4NCE2026\") -> \"62024\"",
                ConstraintsText = "• 1 <= len(s) <= 10^5 (letters & digits only)\n• Metric Focus: SIZE (shorter code = wider elevator opening)\n• Locked by default: reversed(), slice step [::-1]",
                StarterCode = "def solve(s):\n    # Extract all digits from s and return them in reverse order\n    out = \"\"\n    \n    return out\n",
                ExploitId = "slice_step", ExploitDisplayName = "Slice Step s[::-1]", ParTokens = 38,
                HintTier1 = "IRIS [Tier 1]: \"Walk the string backwards from the end so you don't have to flip anything later.\"",
                HintTier2 = "IRIS [Tier 2]: \"Loop i from len(s) - 1 down to 0, and append s[i] whenever '0' <= s[i] <= '9'.\""
            },
            [BugOutTaskId.Level2_ElevatorPassword] = new BugOutTaskSpec
            {
                Id = BugOutTaskId.Level2_ElevatorPassword,
                Title = "LEVEL 2 // SECURITY OVERRIDE",
                Subtitle = "Camera Log Frequency — Handler: IRIS",
                PromptBody = "Arthur is sweeping the floor. Iris pulled the camera logs, and one camera was triggered more than the rest.\n\nWrite solve(arr). Given a list arr of N camera IDs, return the camera ID that appears the MOST times.\nIf multiple IDs tie for highest frequency, return the LARGEST ID.\n\nWARNING: A wrong answer unlocks the decoy door straight into Frankie Russo!",
                SampleBlock = "Ex 1: solve([2, 3, 2, 4, 3, 2]) -> 2\nEx 2: solve([1, 2, 3, 2, 3])    -> 3\nEx 3: solve([5, 5, 7, 7])       -> 7",
                ConstraintsText = "• 1 <= N <= 10^5,  1 <= a_i <= 10^9\n• Avoid O(N^2) counting — use a dictionary for O(N) Work!\n• Exploit Shortcut unlocks Counter(arr)",
                StarterCode = "def solve(arr):\n    # Return the most frequent camera ID (tie-break: largest ID)\n    freq = {}\n    \n    return 0\n",
                ExploitId = "counter", ExploitDisplayName = "Built-in Counter(arr)", ParTokens = 60,
                HintTier1 = "IRIS [Tier 1]: \"Count each camera ID once in a dictionary, then pick the ID with the highest count (largest ID breaks ties).\"",
                HintTier2 = "IRIS [Tier 2]: \"Use freq[x] = freq.get(x, 0) + 1. Track best_id and best_cnt; update if cnt > best_cnt or (cnt == best_cnt and x > best_id).\""
            },
            [BugOutTaskId.Level3A_VanceDuel] = new BugOutTaskSpec
            {
                Id = BugOutTaskId.Level3A_VanceDuel, IsDamonVoice = true,
                Title = "LEVEL 3A // ROGUE ANOMALY DUEL",
                Subtitle = "Executive Lockdown Bus — Handler: DAMON [ONLINE]",
                PromptBody = "The room snaps crimson. Iris goes silent. Across the glass, Victor Vance opens his terminal.\n\nWrite solve(arr). Given a list of N integers where every integer appears exactly TWICE except ONE integer that appears ONCE, return that single integer.\n\nDUEL RULE: Beat Victor's code on BOTH Size (tokens) and Work (ops) to flip the lockdown and unlock the Server Room.",
                SampleBlock = "Ex 1: solve([4, 1, 2, 1, 2])       -> 4\nEx 2: solve([8, 3, 5, 3, 8, 2, 2]) -> 5\nEx 3: solve([9])                   -> 9",
                ConstraintsText = "• 1 <= N <= 10^5,  0 <= a_i <= 10^9\n• Exactly one integer appears once; all others appear twice\n• Must beat Victor on BOTH tokens and ops (no arr.count!)",
                StarterCode = "def solve(arr):\n    # Find the single rogue ID — beat Victor on Size & Work\n    ans = 0\n    \n    return ans\n",
                ExploitId = "", ExploitDisplayName = "", ParTokens = 22,
                HintTier1 = "DIAGNOSTIC CACHE [Tier 1]: \"Every duplicate cancels itself out when combined with bitwise XOR (^).\"",
                HintTier2 = "DIAGNOSTIC CACHE [Tier 2]: \"Initialize ans = 0 and do ans ^= x for every x in arr. All pairs cancel to 0 in O(N).\""
            },
            [BugOutTaskId.Level3B_FirewallMaze] = new BugOutTaskSpec
            {
                Id = BugOutTaskId.Level3B_FirewallMaze, IsDamonVoice = true,
                Title = "LEVEL 3B // FIREWALL MAZE",
                Subtitle = "Server Room Rack Locator — Handler: DAMON",
                PromptBody = "Write solve(grid, sx, sy, tx, ty). Given an R x C grid (0 = open path, 1 = blocked firewall) and 1-INDEXED start (sx, sy) and target (tx, ty) coordinates, return the minimum 4-directional moves to reach the source-code rack, or -1 if unreachable.\n\nPassing drops the firewall lasers along the shortest route and lights up Iris's quarantined rack.",
                SampleBlock = "Ex 1: grid=[[0,0,1,0],[1,0,0,0],[0,0,1,0]], (1,1)->(2,4) -> 4\nEx 2: grid=[[0,1,0],[1,1,0],[0,0,0]],       (1,1)->(1,3) -> -1\nEx 3: grid=[[0,0],[0,0]],                   (1,1)->(2,2) -> 2",
                ConstraintsText = "• Positions (sx, sy, tx, ty) are 1-INDEXED! (Subtract 1 for 0-based grid)\n• Starting and target cells are open (0)\n• Use BFS with a queue for O(R*C) Work",
                StarterCode = "def solve(grid, sx, sy, tx, ty):\n    # 1-indexed coordinates -> convert to 0-indexed first!\n    sr, sc = sx - 1, sy - 1\n    tr, tc = tx - 1, ty - 1\n    \n    return -1\n",
                ExploitId = "deque", ExploitDisplayName = "Fast Queue deque()", ParTokens = 185,
                HintTier1 = "DIAGNOSTIC CACHE [Tier 1]: \"Use Breadth-First Search (BFS) with a queue; convert (sx, sy, tx, ty) from 1-indexed to 0-indexed first.\"",
                HintTier2 = "DIAGNOSTIC CACHE [Tier 2]: \"Start queue with (sr, sc, 0) and mark visited immediately on push. Explore 4 neighbors (dr, dc) in bounds with grid[nr][nc] == 0.\""
            },
            [BugOutTaskId.Level3B_FinalChoice] = new BugOutTaskSpec
            {
                Id = BugOutTaskId.Level3B_FinalChoice, IsDamonVoice = true, HasDualChoiceTabs = true,
                Title = "LEVEL 3B // THE FINAL SHUTDOWN",
                Subtitle = "Server Core — Detach Iris (DP) or Wipe All",
                PromptBody = "[HARD WAY — SAVE IRIS (MIN-COST DP)]\nIris isolated N Damon-only modules. Module i has shutdown cost w[i] and grants shutdown power v[i]. Each module can be disabled at most once.\n\nWrite solve(n, k, w, v) to return the MINIMUM total cost needed to reach total shutdown power >= k, or -1 if impossible.",
                AlternatePromptBody = "[EASY WAY — ERASE EVERYTHING (2-LINE WIPE)]\nWrite wipe(processes) returning a list of 0s of the same length to wipe every active AI process.\n\nFast and safe — but Iris will be permanently erased alongside Damon.",
                SampleBlock = "Ex 1: solve(4, 10, [5,3,4,2], [6,4,5,3]) -> 8\nEx 2: solve(3, 16, [2,4,6],   [3,5,7])   -> -1\nEx 3: solve(3, 8,  [5,2,4],   [6,3,5])   -> 6",
                ConstraintsText = "• 1 <= n <= 100,  1 <= k <= 10000,  1 <= w[i], v[i] <= 10000\n• Switch tabs above the code box to pick Save Iris (DP) vs. 2-Line Wipe",
                StarterCode = "def solve(n, k, w, v):\n    # 0/1 Knapsack DP: min cost to reach shutdown power >= k\n    INF = 1000000000\n    dp = [INF] * (k + 1)\n    dp[0] = 0\n    \n    return -1 if dp[k] >= INF else dp[k]\n",
                AlternateStarterCode = "def wipe(processes):\n    # Zero out every active AI process (erases Damon AND Iris)\n    return [0 for _ in processes]\n",
                ExploitId = "", ExploitDisplayName = "", ParTokens = 120,
                HintTier1 = "DIAGNOSTIC CACHE [Tier 1]: \"Use 1D 0/1 Knapsack DP where dp[p] is the minimum cost to reach at least p shutdown power (cap sums at k).\"",
                HintTier2 = "DIAGNOSTIC CACHE [Tier 2]: \"For each module i, loop p BACKWARDS from k down to 0 (so each module is used once): nxt = min(k, p + v[i]); dp[nxt] = min(dp[nxt], dp[p] + w[i]).\""
            }
        };
    }
}
