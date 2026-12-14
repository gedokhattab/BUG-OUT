import ast
import collections
import copy
import json
import math
import sys


class SandboxViolation(Exception):
    pass


class TimeLimitExceeded(Exception):
    pass


VICTOR_VANCE_CODE = """
def solve(arr):
    counts = {}
    for num in arr:
        counts[num] = counts.get(num, 0) + 1
    for key in counts:
        if counts[key] == 1:
            return key
    return -1
"""

VICTOR_VANCE_TOKENS = 38  # Compact O(N) dict — only bitwise XOR (^) beats him on BOTH Size & Work!

ALLOWED_IMPORTS = {"collections", "math"}
BLOCKED_NAMES = {
    "__import__", "open", "eval", "exec", "compile", "input", "breakpoint",
    "globals", "locals", "vars", "dir", "getattr", "setattr", "delattr",
    "__builtins__", "__subclasses__", "__class__", "__bases__", "__mro__",
}


def check_ast(code, task_id, slice_ok, counter_ok, deque_ok):
    try:
        tree = ast.parse(code, filename="<player>", mode="exec")
    except SyntaxError as e:
        return None, ("SyntaxError", "SYNTAX ERROR", f"Line {e.lineno}: {e.msg}")

    for node in ast.walk(tree):
        if isinstance(node, ast.Import):
            for alias in node.names:
                root = alias.name.split(".")[0]
                if root not in ALLOWED_IMPORTS:
                    return None, ("RuntimeError", "SANDBOX BLOCK", f"Import '{alias.name}' is not allowed in the terminal sandbox.")
        elif isinstance(node, ast.ImportFrom):
            root = (node.module or "").split(".")[0]
            if root not in ALLOWED_IMPORTS:
                return None, ("RuntimeError", "SANDBOX BLOCK", f"Import from '{node.module}' is not allowed in the terminal sandbox.")
            for alias in node.names:
                if task_id == "Level2_ElevatorPassword" and not counter_ok and alias.name == "Counter":
                    return None, ("RuntimeError", "EXPLOIT LOCKED", "Counter(arr) requires Toby Keller's desk macro on Level 2 (or use a plain dict {}).")
                if task_id == "Level3B_FirewallMaze" and not deque_ok and alias.name == "deque":
                    return None, ("RuntimeError", "EXPLOIT LOCKED", "deque() is locked — use a plain list queue q.append()/q.pop(0).")
        elif isinstance(node, ast.Name):
            if node.id in BLOCKED_NAMES or node.id.startswith("__"):
                return None, ("RuntimeError", "SANDBOX BLOCK", f"'{node.id}' is blocked in the terminal sandbox.")
            if task_id == "Level1_BadgeChecksum" and not slice_ok and node.id == "reversed":
                return None, ("RuntimeError", "SANDBOX LOCK", "reversed() is disabled on this terminal (find the Lobby dev sticky note to unlock s[::-1], or loop backwards!).")
            if task_id == "Level2_ElevatorPassword" and not counter_ok and node.id == "Counter":
                return None, ("RuntimeError", "EXPLOIT LOCKED", "Counter(arr) requires Toby Keller's desk macro on Level 2 (or use a plain dict {}).")
            if task_id == "Level3B_FirewallMaze" and not deque_ok and node.id == "deque":
                return None, ("RuntimeError", "EXPLOIT LOCKED", "deque() is locked — use a plain list queue q.append()/q.pop(0).")
        elif isinstance(node, ast.Attribute):
            if node.attr.startswith("__"):
                return None, ("RuntimeError", "SANDBOX BLOCK", f"Access to '{node.attr}' is blocked.")
        elif isinstance(node, ast.Slice) and task_id == "Level1_BadgeChecksum" and not slice_ok:
            if node.step is not None:
                is_neg = (
                    isinstance(node.step, ast.UnaryOp)
                    and isinstance(node.step.op, ast.USub)
                ) or (isinstance(node.step, ast.Constant) and isinstance(node.step.value, int) and node.step.value < 0)
                if is_neg:
                    return None, ("RuntimeError", "SANDBOX LOCK", "Negative slice step [::-1] is disabled here until you find the Lobby dev sticky note!")

    return tree, None


def make_env(task_id, slice_ok, counter_ok, deque_ok):
    def safe_import(name, globals=None, locals=None, fromlist=(), level=0):
        root = name.split(".")[0]
        if root == "collections":
            return collections
        if root == "math":
            return math
        raise SandboxViolation(f"Import '{name}' is not allowed.")

    safe_builtins = {
        "abs": abs, "all": all, "any": any, "bool": bool, "chr": chr,
        "dict": dict, "divmod": divmod, "enumerate": enumerate, "filter": filter,
        "float": float, "frozenset": frozenset, "int": int, "isinstance": isinstance,
        "len": len, "list": list, "map": map, "max": max, "min": min, "ord": ord,
        "pow": pow, "print": lambda *a, **k: None, "range": range, "round": round,
        "set": set, "slice": slice, "sorted": sorted, "str": str, "sum": sum,
        "tuple": tuple, "zip": zip, "True": True, "False": False, "None": None,
        "Exception": Exception, "ValueError": ValueError, "KeyError": KeyError,
        "IndexError": IndexError, "TypeError": TypeError, "__import__": safe_import,
    }
    if not (task_id == "Level1_BadgeChecksum" and not slice_ok):
        safe_builtins["reversed"] = reversed

    env = {"__builtins__": safe_builtins, "math": math}
    if task_id != "Level2_ElevatorPassword" or counter_ok:
        env["Counter"] = collections.Counter
    if task_id != "Level3B_FirewallMaze" or deque_ok:
        env["deque"] = collections.deque
    env["defaultdict"] = collections.defaultdict
    return env


def run_suite(code, fn_name, tests, env, ops_cap):
    ops = [0]

    def tracer(frame, event, arg):
        if frame.f_code.co_filename == "<player>" and event == "line":
            ops[0] += 1
            if ops[0] > ops_cap:
                raise TimeLimitExceeded(f"Exceeded work limit ({ops_cap:,} ops). Optimize your algorithm's time complexity!")
        return tracer

    compiled = compile(code, "<player>", "exec")
    sys.settrace(tracer)
    try:
        exec(compiled, env, env)
        if fn_name not in env or not callable(env[fn_name]):
            return ("SyntaxError", 0, ops[0], "MISSING FUNCTION", f"Define `def {fn_name}(...):` before submitting.")
        fn = env[fn_name]
        passed = 0
        for idx, (label, args, expected) in enumerate(tests):
            actual = fn(*copy.deepcopy(args))
            if actual != expected:
                return (
                    "WrongAnswer", passed, ops[0],
                    f"WRONG ANSWER // TEST {idx + 1}/{len(tests)} FAILED",
                    f"Input: {label}\nExpected: {expected!r}   |   Got: {actual!r}",
                )
            passed += 1
        return ("Accepted", passed, ops[0], "", "")
    except TimeLimitExceeded as e:
        return ("TimeLimitExceeded", 0, ops[0], "TIME LIMIT EXCEEDED", str(e))
    except Exception as e:
        return ("RuntimeError", 0, ops[0], "RUNTIME ERROR", f"{type(e).__name__}: {e}")
    finally:
        sys.settrace(None)


def solve_knapsack_ref(n, k, w, v):
    INF = 10**9
    dp = [INF] * (k + 1)
    dp[0] = 0
    for i in range(n):
        cost, pwr = w[i], v[i]
        for p in range(k, -1, -1):
            if dp[p] < INF:
                nxt = k if p + pwr > k else p + pwr
                if dp[p] + cost < dp[nxt]:
                    dp[nxt] = dp[p] + cost
    return -1 if dp[k] >= INF else dp[k]


def build_tests(task_id, easy_wipe):
    if task_id == "Level1_BadgeChecksum":
        big_in = "".join(chr(ord("a") + (i % 26)) + str(i % 10) for i in range(2000))
        big_out = "".join(str(i % 10) for i in range(2000))[::-1]
        return [
            ('"a4x9b2k1"', ["a4x9b2k1"], "1294"),
            ('"BUGOUT"', ["BUGOUT"], ""),
            ('"V4NCE2026"', ["V4NCE2026"], "62024"),
            ('"00a1"', ["00a1"], "100"),
            ('"7"', ["7"], "7"),
            ("[Hidden 4,000-char badge]", [big_in], big_out),
        ]

    if task_id == "Level2_ElevatorPassword":
        big = [1000 + (i % 4000) for i in range(18000)] + [777777777] * 8 + [888888888] * 8
        return [
            ("[2, 3, 2, 4, 3, 2]", [[2, 3, 2, 4, 3, 2]], 2),
            ("[1, 2, 3, 2, 3]", [[1, 2, 3, 2, 3]], 3),
            ("[5, 5, 7, 7]", [[5, 5, 7, 7]], 7),
            ("[42]", [[42]], 42),
            ("[10^9, 999999999, 10^9]", [[1000000000, 999999999, 1000000000]], 1000000000),
            ("[Hidden N=18,016 stress log]", [big], 888888888),
        ]

    if task_id == "Level3A_VanceDuel":
        big = [i * 100003 for i in range(1, 1501) for _ in range(2)] + [987654321]
        return [
            ("[4, 1, 2, 1, 2]", [[4, 1, 2, 1, 2]], 4),
            ("[8, 3, 5, 3, 8, 2, 2]", [[8, 3, 5, 3, 8, 2, 2]], 5),
            ("[9]", [[9]], 9),
            ("[7, 0, 7]", [[7, 0, 7]], 0),
            ("[Hidden N=3,001 rogue stream]", [big], 987654321),
        ]

    if task_id == "Level3B_FirewallMaze":
        g12 = [[0] * 12 for _ in range(12)]
        for c in range(11):
            g12[2][c] = 1
        for c in range(1, 12):
            g12[6][c] = 1
        return [
            ("3x4 grid (1,1)->(2,4)", [[[0, 0, 1, 0], [1, 0, 0, 0], [0, 0, 1, 0]], 1, 1, 2, 4], 4),
            ("3x3 blocked (1,1)->(1,3)", [[[0, 1, 0], [1, 1, 0], [0, 0, 0]], 1, 1, 1, 3], -1),
            ("2x2 open (1,1)->(2,2)", [[[0, 0], [0, 0]], 1, 1, 2, 2], 2),
            ("Same cell (2,2)->(2,2)", [[[0, 0], [0, 0]], 2, 2, 2, 2], 0),
            ("[Hidden 12x12 firewall maze]", [g12, 1, 1, 12, 12], 44),
        ]

    # Level3B_FinalChoice
    if easy_wipe:
        return [
            ("[1, 2, 3]", [[1, 2, 3]], [0, 0, 0]),
            ("[99]", [[99]], [0]),
            ("[7, 4, 1, 9, 2]", [[7, 4, 1, 9, 2]], [0, 0, 0, 0, 0]),
        ]
    sw = [12, 15, 22, 9, 18, 25, 11, 14, 20, 7, 16, 13]
    sv = [14, 18, 30, 10, 24, 35, 12, 19, 28, 8, 21, 16]
    return [
        ("n=4, k=10, w=[5,3,4,2], v=[6,4,5,3]", [4, 10, [5, 3, 4, 2], [6, 4, 5, 3]], 8),
        ("n=3, k=16 (impossible)", [3, 16, [2, 4, 6], [3, 5, 7]], -1),
        ("n=3, k=8, w=[5,2,4], v=[6,3,5]", [3, 8, [5, 2, 4], [6, 3, 5]], 6),
        ("Greedy trap: n=3, k=10, w=[6,5,5], v=[7,5,5]", [3, 10, [6, 5, 5], [7, 5, 5]], 10),
        ("[Hidden n=12, k=100 DP stress]", [12, 100, sw, sv], solve_knapsack_ref(12, 100, sw, sv)),
    ]


def main():
    req = json.loads(sys.stdin.read())
    task_id = req["taskId"]
    code = req["code"]
    easy_wipe = bool(req.get("easyWipe", False))
    tokens = int(req.get("tokens", 0))
    par_tokens = int(req.get("parTokens", 40))
    is_damon = bool(req.get("isDamonVoice", False))
    slice_ok = bool(req.get("sliceUnlocked", False))
    counter_ok = bool(req.get("counterUnlocked", False))
    deque_ok = bool(req.get("dequeUnlocked", False))

    fn_name = "wipe" if (task_id == "Level3B_FinalChoice" and easy_wipe) else "solve"
    _, err = check_ast(code, task_id, slice_ok, counter_ok, deque_ok)
    if err is not None:
        kind, header, details = err
        print(json.dumps({
            "kind": kind, "usedEasyWipe": easy_wipe, "tokens": tokens,
            "totalOps": 0, "testsPassed": 0, "totalTests": 0, "tier": "",
            "header": header, "details": details,
        }))
        return

    tests = build_tests(task_id, easy_wipe)
    ops_cap = 250000
    env = make_env(task_id, slice_ok, counter_ok, deque_ok)
    kind, passed, ops, header, details = run_suite(code, fn_name, tests, env, ops_cap)

    if kind != "Accepted":
        print(json.dumps({
            "kind": kind, "usedEasyWipe": easy_wipe, "tokens": tokens,
            "totalOps": ops, "testsPassed": passed, "totalTests": len(tests),
            "tier": "", "header": header, "details": details,
        }))
        return

    if task_id == "Level3A_VanceDuel":
        v_env = make_env(task_id, True, True, True)
        _, _, v_ops, _, _ = run_suite(VICTOR_VANCE_CODE, "solve", tests, v_env, 500000)
        if tokens >= VICTOR_VANCE_TOKENS or ops >= v_ops:
            print(json.dumps({
                "kind": "DuelLost", "usedEasyWipe": False, "tokens": tokens,
                "totalOps": ops, "testsPassed": passed, "totalTests": len(tests), "tier": "",
                "header": f"DUEL LOST // VICTOR STILL HOLDS LOCKDOWN ({passed}/{len(tests)} tests passed)",
                "details": f"YOURS: {tokens} tokens, {ops:,} ops  vs  VICTOR: {VICTOR_VANCE_TOKENS} tokens, {v_ops:,} ops.\nBeat him on BOTH Size & Work — try bitwise XOR (^).",
            }))
            return
        print(json.dumps({
            "kind": "Accepted", "usedEasyWipe": False, "tokens": tokens,
            "totalOps": ops, "testsPassed": passed, "totalTests": len(tests), "tier": "DUEL WON",
            "header": f"DUEL WON // LOCKDOWN FLIPPED! ({tokens} tokens vs Victor's {VICTOR_VANCE_TOKENS})",
            "details": f"WORK: {ops:,} ops vs Victor's {v_ops:,} ops. Victor's office is sealed — Server Room unlocked!",
        }))
        return

    if task_id == "Level3B_FinalChoice" and easy_wipe:
        print(json.dumps({
            "kind": "Accepted", "usedEasyWipe": True, "tokens": tokens,
            "totalOps": ops, "testsPassed": passed, "totalTests": len(tests), "tier": "WIPE ALL",
            "header": f"WIPE EXECUTED // ALL PROCESSES ZEROED ({passed}/{len(tests)})",
            "details": "Damon is gone — and Iris's signal flatlines alongside him.",
        }))
        return

    tier = "ZERO-DAY" if tokens <= par_tokens else ("CLEAN" if tokens <= par_tokens + 14 else "PASS")
    voice = "SYSTEM" if is_damon else "IRIS"
    print(json.dumps({
        "kind": "Accepted", "usedEasyWipe": False, "tokens": tokens,
        "totalOps": ops, "testsPassed": passed, "totalTests": len(tests), "tier": tier,
        "header": f"ACCEPTED [{tier}] // {passed}/{len(tests)} TESTS PASSED",
        "details": f"{voice}: SIZE = {tokens} tokens (Par ≈ {par_tokens})  |  WORK = {ops:,} ops.",
    }))


if __name__ == "__main__":
    main()
