using System.Text.Json;
using System.Text.Json.Nodes;
using SabberStoneCore.Model;

namespace LeagueSim;

/// <summary>
/// 战术题库的运行器（--bank）：读题库，把每题的 position 落到引擎的决定点（ReplayPlayer 重演，或 synthetic 构造器），反例在
/// 决策前改一步并核对可见状态只差声明的那一项，逐条核实声明路线，按方式（裸模型 / 等时搜索）做一次决定，判定，写结果文件
/// 一行（solostone-tactical-results/1，Python 报告器读它）。附带 --fill-legal 把合法清单的键写回题库。
/// 旗子 CommandLine 不认识，Program 先岔到这里（和军师模式同一条）。做不了的题（重演走不到、反事实对不上）只报不出行。
/// </summary>
public static class Bank
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    /// <summary>Program.cs 的岔口：--bank 在参数里就是题库模式。</summary>
    public static bool Requested(string[] args) => args.Contains("--bank");

    /// <summary>题库模式的命令行。</summary>
    public static int Run(string[] args)
    {
        bool original = Search.Gumbel;
        try { return RunBank(args); }
        finally { Search.Gumbel = original; }
    }

    private static int RunBank(string[] args)
    {
        string bankPath = null, model = null, outPath = null, methods = null, only = null, recordsDir = "data/replay-records/records", fillTo = null;
        bool fill = false;
        string coverage = null;
        var options = new BankOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string Value() => ++i < args.Length ? args[i] : throw new ArgumentException("option " + args[i - 1] + " needs a value");
            switch (args[i])
            {
                case "--bank": bankPath = Value(); break;
                case "--method": methods = Value(); break;
                case "--model": model = Value(); break;
                case "--out": outPath = Value(); break;
                case "--fill-legal": fill = true; break;
                case "--fill-to": fill = true; fillTo = Value(); break;
                case "--records": recordsDir = Value(); break;
                case "--only": only = Value(); break;
                case "--search-simulations": options.SearchSimulations = int.Parse(Value()); break;
                case "--search-by-time": options.SearchByTime = true; break;
                case "--search-max-simulations": options.SearchMaxSimulations = int.Parse(Value()); break;
                case "--search-wave": options.WaveSize = int.Parse(Value()); break;
                case "--search-audit": options.Audit = true; break;
                case "--search-coverage": coverage = Value(); options.Audit = true; break;
                case "--search-tie":
                    options.TieByValue = Value() switch
                    {
                        "prior" => false, "value" => true,
                        _ => throw new ArgumentException("--search-tie expects prior or value"),
                    };
                    Search.Gumbel = false;
                    options.Audit = true;
                    if (Search.PickTemp > 0 || Search.RootNoise)
                        throw new ArgumentException("--search-tie requires zero pick temperature and root noise off");
                    break;
                case "--allow-private-pool": options.StrictPool = false; break;
            }
        }
        if (bankPath == null) throw new ArgumentException("--bank needs the bank file");
        var methodList = methods == null ? new List<string>() : methods.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        foreach (string method in methodList)
            if (!BankMethods.All.Contains(method)) throw new ArgumentException("--method is model, search or model,search; not '" + method + "'");
        bool run = methodList.Count != 0;
        if (options.Audit && !methodList.Contains("search"))
            throw new ArgumentException("search diagnostics require --method search");
        if (run && model == null) throw new ArgumentException("--method needs --model (the ONNX model to ask)");
        if (run && outPath == null) throw new ArgumentException("--method needs --out (the results file)");
        if (coverage != null && (!options.StrictPool || options.SearchByTime))
            throw new ArgumentException("--search-coverage requires fixed simulations and strict pool");
        var seen = coverage == null ? null : BankCoverage.Load(coverage, model);
        if (!run && !fill) throw new ArgumentException("nothing to do: give --method or --fill-legal");

        Archetypes.Load(DeckList.FindFile(MetaFile));
        List<BankRecord> records;
        JsonObject root;
        try { records = BankJson.LoadBank(bankPath, out root); }
        catch (BankFormatException error)
        {
            foreach (string problem in error.Problems) Console.WriteLine("bank: " + problem);
            return 2;
        }
        var byId = new Dictionary<string, BankRecord>(StringComparer.Ordinal);
        foreach (var record in records)
        {
            if (byId.ContainsKey(record.Id)) { Console.WriteLine($"bank: duplicate record id {record.Id}"); return 2; }
            byId[record.Id] = record;
        }
        if (only != null)
        {
            var keep = new HashSet<string>(only.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), StringComparer.Ordinal);
            records = records.Where(record => keep.Contains(record.Id)).ToList();
        }

        var positions = Resolve(records, byId, recordsDir, out int unreachable);
        if (fill)
        {
            int filled = 0;
            foreach (var record in records)
            {
                var position = positions[record.Id];
                if (position.Unreachable != null)
                {
                    Console.WriteLine($"bank: {record.Id}: cannot fill legal: {position.Unreachable}");
                    continue;
                }
                record.Node["legal"] = new JsonArray(position.Keys.Select(key => (JsonNode)JsonValue.Create(key)).ToArray());
                filled++;
            }
            string target = fillTo ?? bankPath;
            BankJson.WriteBank(target, root);
            Console.WriteLine($"bank: legal filled for {filled} record(s) -> {target}");
        }
        if (!run) return unreachable == 0 ? 0 : 1;

        // 评估器只有搜索方式用（裸模型自己带一个）；要搜才装。
        using var evaluator = methodList.Contains("search") ? new OnnxEvaluator(model) : null;
        var policy = new NeuralPolicy(model, 0);
        var runs = new List<JsonObject>();
        var audit = new List<object>();
        var roots = new List<BankRoot>();
        foreach (var record in records)
        {
            var position = positions[record.Id];
            if (position.Unreachable != null) { Console.WriteLine($"bank: {record.Id}: unreachable: {position.Unreachable}"); continue; }
            if (position.Note.Length != 0) Console.WriteLine($"bank: {record.Id}: {position.Note}");
            BankRecord pair = record.Pair != null && byId.TryGetValue(record.Pair, out var paired) ? paired : null;
            var routes = record.IsNegative ? pair.Solutions : record.Solutions;
            var (ok, failures) = BankJudges.VerifyRoutes(position, routes);
            foreach (string failure in failures) Console.WriteLine($"bank: {record.Id}: {failure}");
            if (record.IsNegative && ok > 0) Console.WriteLine($"bank: {record.Id}: the counterfactual does not invalidate the pair's solutions ({ok} still hold)");
            foreach (string method in methodList)
            {
                Game on = BankPositions.Copy(position.Game);
                using var probe = seen != null && method == "search" && !position.Mulligan ? new BankCoverage(evaluator, seen) : null;
                BankChoice choice = method == "model" ? BankMethods.Model(policy, position, on)
                    : BankMethods.Search((IEvaluator)probe ?? evaluator, position, on, record.Seed, options);
                probe?.Validate();
                if (choice?.Task == null)
                {
                    Console.WriteLine($"bank: {record.Id} {method}: the policy named no action");
                    continue;
                }
                var judged = Evaluate(position, pair, ok, choice, on, out string why);
                if (judged == null) { Console.WriteLine($"bank: {record.Id} {method}: {why}"); continue; }
                runs.Add(RunRow(record, method, judged.Value.Key, choice, judged.Value.Verdict));
                if (options.Audit && method == "search")
                {
                    if (choice.Root != null) roots.Add(choice.Root);
                    audit.Add(new { record.Id, record.Seed, judged.Value.Key, choice.Fallback, choice.FallbackReason, choice.Root,
                        Coverage = probe?.Report });
                }
                Console.WriteLine($"bank: {record.Id} {method}: {(choice.Fallback ? $"fallback ({choice.FallbackReason})" : $"chose {judged.Value.Key}")}"
                    + $" in {choice.ElapsedMs:0.0} ms -> {Describe(judged.Value.Verdict, routes.Count)}"
                    + (method == "search" ? $" refused_leaves={choice.RefusedLeaves}" : ""));
            }
        }
        string full = Path.GetFullPath(outPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full));
        File.WriteAllText(full, BankJson.ResultsJson(bankPath, runs));
        if (options.Audit)
        {
            var attempts = roots.Sum(r => (long)r.Attempts);
            var completed = roots.Sum(r => (long)r.Completed);
            var report = new
            {
                options.WaveSize, options.SearchByTime, options.SearchSimulations, options.SearchMaxSimulations,
                options.TieByValue, Search.Gumbel, Search.PickTemp, Search.RootNoise,
                attempts, completed, efficiency = attempts == 0 ? (double?)null : (double)completed / attempts,
                refused = roots.Sum(r => (long)r.Refused), alreadyRefusedAtRoot = roots.Sum(r => (long)r.AlreadyRefusedAtRoot),
                searched = roots.Count(r => r.Completed > 0), tied = roots.Count(r => r.Tied), runs = audit,
            };
            File.WriteAllText(full + ".search.json", JsonSerializer.Serialize(report,
                new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower, WriteIndented = true }));
        }
        Console.WriteLine($"bank: {runs.Count} run(s) over {records.Count} record(s), {unreachable} unreachable -> {full}");
        return unreachable == 0 ? 0 : 1;
    }

    /// <summary>一次决定的执行与判定：choice.Task 是在 on 上选的（任务持有那一局的实体），在 on 上执行，再核路线、判定。
    /// 回退的运行 judge 全空；动作被引擎拒绝返回 null，原因在 why。routesOk 是这题核实通过的路线数（题的属性，和方式无关）。</summary>
    internal static (string Key, BankVerdict Verdict)? Evaluate(BankPosition position, BankRecord pair, int routesOk, BankChoice choice, Game on, out string why)
    {
        why = null;
        var record = position.Item;
        if (!BankJudges.Known(record.Judge)) { why = $"unknown judge '{record.Judge}' (known: {BankJudges.KnownNames})"; return null; }
        string key = Runner.Key(choice.Task, on);
        var trade = BankJudges.TradeOf(choice.Task);
        if (!Runner.Act(on, choice.Task)) { why = $"the engine rejected the chosen action {key}: {Runner.Waiting(on)}"; return null; }
        BankVerdict verdict;
        if (choice.Fallback) verdict = new BankVerdict();
        else
        {
            int? route = record.IsNegative ? null : BankJudges.RouteOf(position, key, on);
            verdict = BankJudges.Judge(position, pair, key, choice.Task, trade, on, route);
        }
        verdict.RoutesOk = routesOk;
        return (key, verdict);
    }

    /// <summary>一行判定读数（控制台用）。</summary>
    internal static string Describe(BankVerdict verdict, int declaredRoutes) =>
        $"goal_met={verdict.GoalMet?.ToString() ?? "-"} false_alarm={verdict.FalseAlarm?.ToString() ?? "-"}"
        + $" defended={verdict.Defended?.ToString() ?? "-"} route={verdict.Route?.ToString() ?? "-"} routes_ok={verdict.RoutesOk}/{declaredRoutes}"
        + (verdict.Notes.Count == 0 ? "" : " (" + string.Join("; ", verdict.Notes) + ")");

    // 把全部题落到决定点。synthetic 各自构造；记录题按文件分组，一份记录重演一遍。
    private static Dictionary<string, BankPosition> Resolve(List<BankRecord> records, Dictionary<string, BankRecord> byId, string recordsDir, out int unreachable)
    {
        var positions = new Dictionary<string, BankPosition>(StringComparer.Ordinal);
        unreachable = 0;
        foreach (var record in records.Where(r => r.PositionKind == "synthetic"))
            positions[record.Id] = BankPositions.ResolveSynthetic(record);
        foreach (var group in records.Where(r => r.PositionKind != "synthetic").GroupBy(r => r.File))
        {
            string path = RecordPath(group.Key, recordsDir);
            ReplayRecord record = null;
            string error = null;
            if (!File.Exists(path)) error = $"record file not found: {path}";
            else
            {
                try { record = ReplayJson.Read(File.ReadAllText(path)); }
                catch (Exception caught) when (caught is InvalidDataException or System.Text.Json.JsonException or IOException)
                {
                    error = $"cannot read the record {path} ({caught.Message})";
                }
            }
            if (error != null)
                foreach (var item in group) positions[item.Id] = new BankPosition { Item = item, Unreachable = error };
            if (record == null) continue;
            BankPositions.ResolveRecorded(record, group.ToList(), position => positions[position.Item.Id] = position, out ReplayReport report);
            Console.WriteLine($"bank: record {group.Key} ({group.Count()} item(s)): {report}");
        }
        foreach (var record in records)
        {
            var position = positions[record.Id];
            if (position.Unreachable == null && !BankJudges.Known(record.Judge))
                position.Unreachable = $"unknown judge '{record.Judge}' (known: {BankJudges.KnownNames})";
            if (position.Unreachable == null && record.IsNegative && (record.Pair == null || !byId.ContainsKey(record.Pair)))
                position.Unreachable = $"the negative pairs with '{record.Pair}', which is not in the bank";
            if (position.Unreachable != null) unreachable++;
        }
        return positions;
    }

    // position.file 是记录库里的文件名：先按原样找，再到记录库目录和 data/replay-records 下找。
    private static string RecordPath(string file, string recordsDir)
    {
        if (File.Exists(file)) return file;
        string inStore = Path.Combine(recordsDir, file);
        if (File.Exists(inStore)) return inStore;
        string inData = Path.Combine("data/replay-records", file);
        return File.Exists(inData) ? inData : inStore;
    }

    // 结果文件的一行：键序照 K5-BANK 第 3 节；回退的运行 judge 全空（没判），routes_ok 是题的属性照填。
    // 经序列化器写：没判的栏位要写成 JSON 的 null，往 JsonObject 的索引器赋 C# null 不保证写出 null（键可能没了）。
    private static JsonObject RunRow(BankRecord record, string method, string key, BankChoice choice, BankVerdict verdict) =>
        JsonSerializer.SerializeToNode(new
        {
            id = record.Id,
            method,
            choice = key,
            fallback = choice.Fallback,
            elapsed_ms = Math.Round(choice.ElapsedMs, 1),
            seed = record.StochasticRun ? record.Seed : (int?)null,
            judge = new
            {
                goal_met = verdict.GoalMet, false_alarm = verdict.FalseAlarm, defended = verdict.Defended, route = verdict.Route, routes_ok = verdict.RoutesOk,
            },
        }).AsObject();
}
