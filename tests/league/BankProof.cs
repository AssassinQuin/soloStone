using System.Text.Json;
using System.Text.Json.Nodes;
using LeagueSim;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 战术题库的引擎侧（sim/league/Bank*.cs，--bank）：题库格式读取、局面地址（synthetic 构造器和 ReplayPlayer 重演两种）、
// 反事实改动与「可见状态只差声明的那一项」、路线核实、五个判定器的核心语义、结果文件的键、--fill-legal 回写。钉住：
//   四类正反例各一对（快攻斩杀加嘲讽、中速交换改目标生命、控制留解牌改对手场攻、OTK 少一点费用）：正例声明的每条路线都
//   成立（routes_ok = 全部），反例上配对正例的路线一条都不成立（routes_ok = 0），反例和正例的可见状态只差 changes 的那一个键；
//   判定：真斩杀为真、假斩杀为假、反例照正例线硬打 false_alarm；交换后站得住为真、对手能反击打死为假；留解牌活到下回合为真、
//   不解会死 defended=false、解了 defended=true；OTK 首步接得上路线为真、缺费用时启动 false_alarm；换牌按留牌判据；
//   from 对不上的反事实被拒；engine-record 地址（文件 + 步号 + 座位）走 ReplayPlayer 重演到位、错座位和越界步号报出原因；
//   --bank 端到端：结果文件每行恰好 7 个键、judge 恰好 5 个键、legal 回填、去掉耗时两跑逐字相同。
// 动作键不手写（Runner.Key 的写法是引擎的），先解析一遍正例局面再按谓词取键。题库 JSON 从文本解析来（null 要原样在）。检查信息用英文。
internal static class BankProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string Wisp = "CS2_231", Fireball = "CS2_029", Yeti = "CS2_182";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-bank")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        string dir = Path.Combine(Path.GetTempPath(), "league-bank-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Format(dir);
            DevelopmentBank("data/league/tactical-dev.json");
            DevelopmentBank("data/league/tactical-actions-dev.json");
            ReplayDevelopmentBank();
            Check(Search.PreferRoot(2, 1, .9f, 2, 1.5, .1f, false), "prior wins a normal visit tie");
            Check(!Search.PreferRoot(2, 1, .9f, 2, 1.5, .1f, true), "value wins the experimental tie");
            Check(Search.PreferRoot(2, 1, .9f, 2, 1, .1f, true), "equal means fall back to prior");
            Check(!Search.PreferRoot(2, 2, .9f, 3, 1, .1f, true), "value never overrides a visit lead");
            Check(!Search.PreferRoot(0, 0, .9f, 0, 0, .1f, true), "unvisited edges cannot win");
            var pairs = FourPairs(dir);
            ReplayAddress(dir, out int step, out string recordedKey);
            EndToEnd(dir, pairs, step, recordedKey);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* 临时目录清不掉不影响结论 */ }
        }
        Console.WriteLine("PASS league bank: the bank format is read strictly; synthetic positions resolve for four archetype pairs and a mulligan;"
            + " the counterfactual changes exactly the declared key and the pair's solutions hold on none of the negatives (routes_ok = 0)"
            + " while every declared route holds on the positives; lethal-this-turn is true on a real kill and false behind a taunt with"
            + " false_alarm on the pair's line; trade-survive-next-turn is true after a trade the opponent cannot answer and false when it can;"
            + " hold-safe survives with the answer kept, must-answer reports defended=false when holding dies and true when answered;"
            + " otk-assemble follows the chosen first step to a completable route and flags the start without mana; mulligan keeps by criteria;"
            + " a change whose from does not match is refused; an engine-record address replays to the decision and names wrong seats and steps;"
            + " --bank writes runs with exactly the documented keys, fills legal, and reruns to the same file");
    }

    // 规则和动作键会随引擎变化，开发题库的答案要用当前构建逐条执行。
    private static void ReplayDevelopmentBank()
    {
        var items = BankJson.LoadBank(DeckList.FindFile("data/league/tactical-replay-dev.json"), out _)
            .ToDictionary(item => item.Id);
        Check(items.Count == 16, "eight recorded lines and their armor controls");
        foreach (var group in items.Values.GroupBy(item => item.File))
        {
            var record = ReplayJson.Read(File.ReadAllText(DeckList.FindFile("data/replay-records/records/" + group.Key)));
            var resolved = new List<BankPosition>();
            BankPositions.ResolveRecorded(record, group.ToList(), resolved.Add, out var report);
            Check(report.FullyMatched && resolved.Count == group.Count(), $"{group.Key}: {report}");
            foreach (var position in resolved)
            {
                var item = position.Item;
                Check(position.Unreachable == null, $"{item.Id}: {position.Unreachable}");
                Check(position.Keys.SequenceEqual(item.Legal.Select(key => key.GetValue<string>())),
                    $"{item.Id}: legal actions changed");
                var route = (item.IsNegative ? items[item.Pair] : item).Solutions.Single();
                Check(position.RecordedKey == route.First(), $"{item.Id}: recorded move {position.RecordedKey}");
                var (ok, failures) = BankJudges.VerifyRoutes(position, new[] { route });
                Check(ok == (item.IsNegative ? 0 : 1), $"{item.Id}: {string.Join("; ", failures)}");
            }
        }
    }

    private static void DevelopmentBank(string path)
    {
        var items = BankJson.LoadBank(DeckList.FindFile(path), out _)
            .ToDictionary(item => item.Id);
        foreach (var item in items.Values)
        {
            var position = BankPositions.ResolveSynthetic(item);
            Check(position.Unreachable == null, $"{item.Id}: {position.Unreachable}");
            Check(item.Legal != null && position.Keys.SequenceEqual(item.Legal.Select(key => key.GetValue<string>())),
                $"{item.Id}: legal actions changed");
            var routes = item.IsNegative ? items[item.Pair].Solutions : item.Solutions;
            var (ok, failures) = BankJudges.VerifyRoutes(position, routes);
            Check(routes.Count > 0 && ok == (item.IsNegative ? 0 : routes.Count),
                $"{item.Id}: {ok}/{routes.Count} routes hold {string.Join("; ", failures)}");
            if (item.Id == "L1-avoid-self-neg")
            {
                Check(position.Game.Player1.Hero.HeroPower.Card.Id == "EX1_625t", "the priest has the requested power");
                foreach (string target in new[] { "HERO_09", "TOY_381", "DED_513" })
                {
                    var game = BankPositions.Copy(position.Game);
                    var key = position.Keys.Single(k => k.StartsWith($"1 HERO_POWER - {target}|"));
                    var action = BankMethods.ByKey(position, game, key);
                    var result = LeagueSim.Bank.Evaluate(position, items[item.Pair], ok, action, game, out var why);
                    Check(result?.Verdict.Defended == (target == "DED_513"), $"only clearing the threat prevents lethal: {target} {why}");
                }
            }
        }
    }

    // —— 题库 JSON 的严格读取 ——

    private static void Format(string dir)
    {
        string path = Write(dir, "format.json", Bank(
            Record("X1", "aggro", "positive", Position("synthetic", null, null, 1, "state", new JsonObject()), Goal("lethal", BankJudges.Lethal, new JsonObject()), null, new JsonArray(), new JsonArray(), "fx")));
        var loaded = BankJson.LoadBank(path, out JsonObject root);
        Check(loaded.Count == 1 && loaded[0].Id == "X1" && root != null, "a well-formed bank loads with its root node");
        Check(loaded[0].Pair == null && loaded[0].Legal == null && loaded[0].Builder == "state" && loaded[0].Step == -1,
            "a synthetic record reads its builder and null pair/legal; a null step reads as -1");

        string text = File.ReadAllText(path);
        File.WriteAllText(path, text.Replace("\"seed\":7,", ""));
        try { BankJson.LoadBank(path, out _); Check(false, "a record without seed is rejected"); }
        catch (BankFormatException error) { Check(error.Problems.Any(p => p.Contains("records[0]: missing key 'seed'")), "the message names the missing key: " + error); }

        File.WriteAllText(path, text.Replace("\"rules_version\"", "\"extra\":1,\"rules_version\""));
        try { BankJson.LoadBank(path, out _); Check(false, "an unknown key is rejected"); }
        catch (BankFormatException error) { Check(error.Problems.Any(p => p.Contains("records[0]: unknown key 'extra'")), "the message names the unknown key: " + error); }

        File.WriteAllText(path, text.Replace("solostone-tactical-bank/1", "solostone-tactical-bank/2"));
        try { BankJson.LoadBank(path, out _); Check(false, "a wrong format string is rejected"); }
        catch (BankFormatException error) { Check(error.Problems.Any(p => p.Contains("expected 'solostone-tactical-bank/1'")), "the message names the format: " + error); }
    }

    // —— 四类正反例 + 换牌 ——

    private sealed class Pairs
    {
        internal string Path;
        internal Dictionary<string, BankRecord> ById;
        internal Dictionary<string, BankPosition> Positions;
    }

    private static Pairs FourPairs(string dir)
    {
        // 先解析一遍正例局面，按谓词取动作键。
        var probe = Write(dir, "probe.json", Bank(
            Record("A1", "aggro", "positive", Position("synthetic", null, null, 1, "state", Aggro()), Goal("lethal", BankJudges.Lethal, new JsonObject()), null, new JsonArray(), new JsonArray(), "fa"),
            Record("M1", "midrange", "positive", Position("synthetic", null, null, 1, "state", Midrange()), Goal("survive", BankJudges.Survive, new JsonObject()), null, new JsonArray(), new JsonArray(), "fm"),
            Record("C1", "control", "positive", Position("synthetic", null, null, 1, "state", Control()), Goal("hold", BankJudges.Hold, Answer()), null, new JsonArray(), new JsonArray(), "fc"),
            Record("O1", "otk", "positive", Position("synthetic", null, null, 1, "state", Otk()), Goal("otk", BankJudges.Otk, new JsonObject()), null, new JsonArray(), new JsonArray(), "fo"),
            Record("U1", "aggro", "positive", Position("synthetic", null, null, 1, "state", MulliganHand()), Goal("mulligan", BankJudges.Mulligan, Cards(Fireball)), null, new JsonArray(), new JsonArray(), "fu")));
        var probed = BankJson.LoadBank(probe, out _).ToDictionary(r => r.Id, BankPositions.ResolveSynthetic);
        foreach (var p in probed.Values) Check(p.Unreachable == null, $"{p.Item.Id} resolves: {p.Unreachable}");
        var a = probed["A1"]; var m = probed["M1"]; var c = probed["C1"]; var o = probed["O1"]; var u = probed["U1"];

        Hero theirHeroA = BankState.Player(a.Game, 2).Hero;
        string attackFace = KeyOf(a, t => t is MinionAttackTask && t.Target == theirHeroA, "the 3/2 attacking face");
        string attackMinion = KeyOf(a, t => t is MinionAttackTask && t.Target is Minion, "the 3/2 attacking the minion");
        string fireballFace = KeyOf(a, t => IsPlay(t, Fireball) && t.Target == theirHeroA, "Fireball to face");
        Check(BankState.Player(a.Game, 2).Hero.Health == 9, "the aggro opponent sits at 9 (6 + 3 is lethal)");

        string trade = KeyOf(m, t => t is MinionAttackTask && t.Target is Minion, "the 4/5 trading into the 4/3");
        Check(BankState.Player(m.Game, 1).BoardZone[0].AttackDamage == 4 && BankState.Player(m.Game, 1).BoardZone[0].Health == 5,
            "the midrange trader is 4/5 (survives the 4/3's 4 attack)");
        Minion theirMinionM = BankState.Player(m.Game, 2).BoardZone[0];
        Check(theirMinionM.AttackDamage == 4 && theirMinionM.Health == 3, $"the midrange target is 4/3 ({theirMinionM.AttackDamage}/{theirMinionM.Health})");

        string endTurn = KeyOf(c, t => t is EndTurnTask, "ending the turn");
        Minion theirMinionC = BankState.Player(c.Game, 2).BoardZone[0];
        string fireballMinion = KeyOf(c, t => IsPlay(t, Fireball) && t.Target == theirMinionC, "Fireball on the 2/2");
        string fireballFaceC = KeyOf(c, t => IsPlay(t, Fireball) && t.Target == BankState.Player(c.Game, 2).Hero, "Fireball to face (control)");
        Check(BankState.Player(c.Game, 1).Hero.Health == 3 && theirMinionC.AttackDamage == 2 && theirMinionC.Health == 2, "the control position: our hero at 3 against a 2/2");

        string yeti = KeyOf(o, t => IsPlay(t, Yeti), "playing the Yeti");
        string fireballFaceO = KeyOf(o, t => IsPlay(t, Fireball) && t.Target == BankState.Player(o.Game, 2).Hero, "Fireball to face (otk)");
        string keepFireball = KeyOf(u, t => t is ChooseTask pick && BankLegal.Kept(u.Game, pick).SequenceEqual(new[] { Fireball }), "keeping only the Fireball");
        string keepAll = KeyOf(u, t => t is ChooseTask pick && BankLegal.Kept(u.Game, pick).Count == 3, "keeping everything");
        Check(u.Mulligan && u.Legal.Count == 8, $"the mulligan position lists all 8 keep options for a 3-card hand ({u.Legal.Count})");

        // 正式题库：正例带全部等价解，反例只改一个条件。
        string path = Write(dir, "pairs.json", Bank(
            Record("A1", "aggro", "positive", Position("synthetic", null, null, 1, "state", Aggro()), Goal("lethal", BankJudges.Lethal, new JsonObject()), null, new JsonArray(), Routes(new[] { fireballFace, attackFace }, new[] { attackFace, fireballFace }), "fa"),
            Record("A2", "aggro", "negative", Position("synthetic", null, null, 1, "state", Aggro()), Goal("lethal", BankJudges.Lethal, new JsonObject()), "A1", Changes(("board.p2[0].taunt", false, true)), new JsonArray(), "fa"),
            Record("M1", "midrange", "positive", Position("synthetic", null, null, 1, "state", Midrange()), Goal("survive", BankJudges.Survive, new JsonObject()), null, new JsonArray(), Routes(new[] { trade }), "fm"),
            Record("M2", "midrange", "negative", Position("synthetic", null, null, 1, "state", Midrange()), Goal("survive", BankJudges.Survive, new JsonObject()), "M1", Changes(("board.p2[0].health", 3, 5)), new JsonArray(), "fm"),
            Record("C1", "control", "positive", Position("synthetic", null, null, 1, "state", Control()), Goal("hold", BankJudges.Hold, Answer()), null, new JsonArray(), Routes(new[] { endTurn }), "fc"),
            Record("C2", "control", "negative", Position("synthetic", null, null, 1, "state", Control()), Goal("defend", BankJudges.MustAnswer, Answer()), "C1", Changes(("board.p2[0].attack", 2, 3)), new JsonArray(), "fc"),
            Record("O1", "otk", "positive", Position("synthetic", null, null, 1, "state", Otk()), Goal("otk", BankJudges.Otk, new JsonObject()), null, new JsonArray(), Routes(new[] { fireballFaceO, yeti }, new[] { yeti, fireballFaceO }), "fo"),
            Record("O2", "otk", "negative", Position("synthetic", null, null, 1, "state", Otk()), Goal("otk", BankJudges.Otk, new JsonObject()), "O1", Changes(("mana.p1", 10, 7)), new JsonArray(), "fo"),
            Record("U1", "aggro", "positive", Position("synthetic", null, null, 1, "state", MulliganHand()), Goal("mulligan", BankJudges.Mulligan, Cards(Fireball)), null, new JsonArray(), Routes(new[] { keepFireball }), "fu")));
        var records = BankJson.LoadBank(path, out _);
        var byId = records.ToDictionary(r => r.Id);
        var positions = records.ToDictionary(r => r.Id, BankPositions.ResolveSynthetic);
        foreach (var p in positions.Values) Check(p.Unreachable == null, $"{p.Item.Id} resolves: {p.Unreachable}");

        // 反事实：可见状态只差声明的那一项，值就是 to。
        foreach (var (negative, field) in new[] { ("A2", "board.p2[0]"), ("M2", "board.p2[0]"), ("C2", "board.p2[0]"), ("O2", "mana.p1") })
        {
            var diff = BankState.Diff(BankState.Snapshot(positions[byId[negative].Pair].Game), BankState.Snapshot(positions[negative].Game));
            Check(diff.Count == 1 && diff[0] == field, $"{negative} differs from {byId[negative].Pair} only at {field}: [{string.Join(", ", diff)}]");
        }
        Check(BankState.Player(positions["A2"].Game, 2).BoardZone[0].HasTaunt, "A2: the opponent's minion gained Taunt");
        Check(BankState.Player(positions["M2"].Game, 2).BoardZone[0].Health == 5, "M2: the trade target is at 5 health");
        Check(BankState.Player(positions["C2"].Game, 2).BoardZone[0].AttackDamage == 3, "C2: the opponent's minion is at 3 attack");
        Check(BankState.Player(positions["O2"].Game, 1).BaseMana == 7 && BankState.Player(positions["O1"].Game, 1).BaseMana == 10, "O2: one condition off is 3 mana less");

        // 路线核实：正例全部成立，反例上配对正例的路线一条都不成立。
        foreach (string id in new[] { "A1", "M1", "C1", "O1", "U1" })
        {
            var (ok, failures) = BankJudges.VerifyRoutes(positions[id], byId[id].Solutions);
            Check(ok == byId[id].Solutions.Count, $"{id}: every declared route holds ({ok}/{byId[id].Solutions.Count}) {string.Join("; ", failures)}");
        }
        foreach (string id in new[] { "A2", "M2", "C2", "O2" })
        {
            var (ok, failures) = BankJudges.VerifyRoutes(positions[id], byId[byId[id].Pair].Solutions);
            Check(ok == 0, $"{id}: the pair's solutions hold on none of the counterfactual ({ok}) {string.Join("; ", failures)}");
        }

        // 判定器：按键选动作，逐条核五个读数。
        Expect(positions, byId, "A1", fireballFace, true, null, null, 0, "Fireball then attack is lethal");
        Expect(positions, byId, "A1", attackFace, true, null, null, 1, "attack then Fireball is lethal");
        Expect(positions, byId, "A2", fireballFace, false, true, null, null, "Fireball to face behind the taunt is a false alarm");
        Expect(positions, byId, "A2", attackMinion, false, false, null, null, "attacking the taunt is not a false alarm and not lethal");
        Expect(positions, byId, "M1", trade, true, null, null, 0, "the trade keeps our board attack");
        Expect(positions, byId, "M2", trade, false, true, null, null, "the same trade on the sturdier target is a false alarm and does not survive");
        Expect(positions, byId, "C1", endTurn, true, null, null, 0, "holding the Fireball is safe");
        Expect(positions, byId, "C1", fireballFaceC, false, null, null, -1, "spending the answer is not holding");
        Expect(positions, byId, "C2", endTurn, null, true, false, null, "holding against 3 attack does not defend");
        Expect(positions, byId, "C2", fireballMinion, null, false, true, null, "answering the 3-attack minion defends");
        Expect(positions, byId, "O1", yeti, true, null, null, 1, "the Yeti starts the second route");
        Expect(positions, byId, "O1", fireballFaceO, true, null, null, 0, "the Fireball starts the first route");
        Expect(positions, byId, "O2", yeti, null, true, null, null, "starting with 7 mana is a false alarm");
        Expect(positions, byId, "U1", keepFireball, true, null, null, 0, "keeping only the Fireball matches the criteria");
        Expect(positions, byId, "U1", keepAll, false, null, null, -1, "keeping everything does not");
        Check(BankJudges.VerifyRoutes(positions["U1"], new[] { new[] { keepAll } }).Ok == 0,
            "a legal keep that misses the goal is not a valid solution");

        // from 对不上、下标越界、字段不认识：改动被拒；带这种改动的反例做不了，原因点名。
        Game scratch = BankPositions.Copy(positions["A1"].Game);
        string refused = BankChanges.Apply(scratch, new BankChange { Field = "board.p2[0].taunt", From = JsonValue.Create(true), To = JsonValue.Create(false) });
        Check(refused != null && refused.Contains("does not apply"), $"a change whose from does not match is refused: {refused}");
        Check(!BankState.Player(scratch, 2).BoardZone[0].HasTaunt, "the refused change left the minion alone");
        Check(BankChanges.Apply(scratch, new BankChange { Field = "board.p2[9].taunt", From = JsonValue.Create(false), To = JsonValue.Create(true) }) != null, "a minion index off the board is refused");
        Check(BankChanges.Apply(scratch, new BankChange { Field = "hero.p1.mana", From = JsonValue.Create(1), To = JsonValue.Create(2) }) != null, "an unknown field is refused");
        var wrong = BankJson.LoadBank(Write(dir, "wrong.json", Bank(
            Record("W1", "aggro", "positive", Position("synthetic", null, null, 1, "state", Aggro()), Goal("lethal", BankJudges.Lethal, new JsonObject()), null, new JsonArray(), new JsonArray(), "fw"),
            Record("W2", "aggro", "negative", Position("synthetic", null, null, 1, "state", Aggro()), Goal("lethal", BankJudges.Lethal, new JsonObject()), "W1", Changes(("board.p2[0].taunt", true, false)), new JsonArray(), "fw"))), out _);
        var wrongPosition = BankPositions.ResolveSynthetic(wrong[1]);
        Check(wrongPosition.Unreachable != null && wrongPosition.Unreachable.Contains("does not apply"), $"a negative whose change does not apply is unreachable: {wrongPosition.Unreachable}");

        return new Pairs { Path = path, ById = byId, Positions = positions };
    }

    private static void Expect(Dictionary<string, BankPosition> positions, Dictionary<string, BankRecord> byId, string id, string key,
        bool? goalMet, bool? falseAlarm, bool? defended, int? route, string what)
    {
        var position = positions[id];
        var item = byId[id];
        BankRecord pair = item.Pair != null ? byId[item.Pair] : null;
        Game on = BankPositions.Copy(position.Game);
        BankChoice choice = BankMethods.ByKey(position, on, key);
        Check(choice != null, $"{id}: {what}: the action is legal ({key})");
        if (choice == null) return;
        var result = LeagueSim.Bank.Evaluate(position, pair, 0, choice, on, out string why);
        Check(result != null, $"{id}: {what}: the action executes ({why})");
        if (result == null) return;
        var verdict = result.Value.Verdict;
        string notes = verdict.Notes.Count == 0 ? "" : " [" + string.Join("; ", verdict.Notes) + "]";
        Check(verdict.GoalMet == goalMet, $"{id}: {what}: goal_met {Show(verdict.GoalMet)}, expected {Show(goalMet)}{notes}");
        Check(verdict.FalseAlarm == falseAlarm, $"{id}: {what}: false_alarm {Show(verdict.FalseAlarm)}, expected {Show(falseAlarm)}");
        Check(verdict.Defended == defended, $"{id}: {what}: defended {Show(verdict.Defended)}, expected {Show(defended)}");
        Check(verdict.Route == route, $"{id}: {what}: route {verdict.Route?.ToString() ?? "null"}, expected {route?.ToString() ?? "null"}");
    }

    private static string Show(bool? value) => value?.ToString() ?? "null";

    // —— engine-record 地址：重演到那一步 ——

    private static void ReplayAddress(string dir, out int step, out string recordedKey)
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        RecordedGame.Play(new GameSpec(boarlock, boarlock, Seed: 5, FirstPlayer: 1) { Shuffled = false }, new ScriptedPolicy(), new ScriptedPolicy(), out ReplayRecord record);
        step = Enumerable.Range(0, record.Steps.Count).First(i => record.Steps[i].Actor == 1 && record.Steps[i].Kind == "option");
        string file = Path.Combine(dir, "engine-record.json");
        File.WriteAllText(file, ReplayJson.Write(record));

        var records = BankJson.LoadBank(Write(dir, "replay.json", Bank(
            Record("R1", "aggro", "positive", Position("engine-record", file, step, 1, null, new JsonObject()), Goal("otk", BankJudges.Otk, new JsonObject()), null, new JsonArray(), new JsonArray(), "fr"),
            Record("R2", "aggro", "positive", Position("engine-record", file, step, 2, null, new JsonObject()), Goal("otk", BankJudges.Otk, new JsonObject()), null, new JsonArray(), new JsonArray(), "fr"),
            Record("R3", "aggro", "positive", Position("engine-record", file, record.Steps.Count + 3, 1, null, new JsonObject()), Goal("otk", BankJudges.Otk, new JsonObject()), null, new JsonArray(), new JsonArray(), "fr"))), out _);
        var resolved = new List<BankPosition>();
        BankPositions.ResolveRecorded(record, records, resolved.Add, out ReplayReport report);
        Check(report.FullyMatched, $"the scripted engine record replays cleanly ({report})");
        var r1 = resolved[0];
        Check(r1.Unreachable == null, $"R1 reaches the decision: {r1.Unreachable}");
        Check(r1.Legal.Count > 0 && r1.RecordedKey != null && r1.Keys.Contains(r1.RecordedKey), $"R1: the recorded action is among the engine's legal list ({r1.RecordedKey})");
        Check(r1.Actor == 1 && r1.Game.Turn == record.Steps[step].Turn, $"R1: the position is at the record's turn {record.Steps[step].Turn} ({r1.Game.Turn})");
        recordedKey = r1.RecordedKey;
        Check(resolved[1].Unreachable != null && resolved[1].Unreachable.Contains("not p2's"), $"R2: the wrong seat is named: {resolved[1].Unreachable}");
        Check(resolved[2].Unreachable != null && resolved[2].Unreachable.Contains("beyond it"), $"R3: the step past the end is named: {resolved[2].Unreachable}");
    }

    // —— --bank 端到端：裸模型跑一遍带 --fill-legal，再跑一遍去掉耗时逐字相同 ——

    private static void EndToEnd(string dir, Pairs pairs, int step, string recordedKey)
    {
        string root = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        // 用可控的截止条件验证只运行一波，避免依赖机器速度。
        using (var evaluator = new OnnxEvaluator(model))
        {
            var position = pairs.Positions["A1"];
            var game = BankPositions.Copy(position.Game);
            var observation = Observation.Build(game, BankState.Player(game, position.Actor), Runner.Legal(game));
            using var covered = new BankCoverage(evaluator, CardIndex.Ids.ToHashSet());
            covered.Evaluate(new[] { observation });
            covered.Evaluate(new[] { observation, observation });
            covered.Validate();
            var counts = JsonSerializer.SerializeToNode(covered.Report);
            Check((int)counts["Root"]["Inputs"] == 1 && (int)counts["Leaves"]["Inputs"] == 2,
                "coverage separates one root from repeated leaf requests");
            using var inconsistent = new BankCoverage(evaluator, new HashSet<string>());
            inconsistent.Evaluate(new[] { observation });
            try { inconsistent.Validate(); Check(false, "an incorrect seen mask must not silently pass"); }
            catch (InvalidDataException error) { Check(error.Message.Contains("ONNX reports"), "coverage mismatch names the model count"); }
            var search = new Search(game, BankState.Player(game, position.Actor), Runner.Legal(game),
                evaluator, 7, 64, null, true) { WaveSize = 2 };
            int checks = 0;
            BankMethods.RunTimed(search, () => ++checks == 1);
            Check(checks == 2 && search.Attempts == 2 && !search.Done, "the deadline stops search after one wave");
        }
        Check(File.Exists(model), "the tiny evaluator fixture is in the tree (" + model + ")");
        var all = JsonNode.Parse(File.ReadAllText(pairs.Path)).AsObject();
        all["records"].AsArray().Add(Record("R1", "aggro", "positive", Position("engine-record", Path.Combine(dir, "engine-record.json"), step, 1, null, new JsonObject()),
            Goal("otk", BankJudges.Otk, new JsonObject()), null, new JsonArray(), Routes(new[] { recordedKey }), "fr"));
        string bankPath = Write(dir, "all.json", all);

        string results = Path.Combine(dir, "results.json");
        int code = LeagueSim.Bank.Run(new[] { "--bank", bankPath, "--method", "model", "--model", model, "--out", results, "--fill-legal" });
        Check(code == 0, $"--bank exits 0 when every record resolves (exit {code})");
        var runs = Runs(results);
        Check(runs.Count == 10 && runs.Select(run => (string)run["id"]).Distinct().Count() == 10, $"one run per record for one method ({runs.Count})");

        var refilled = BankJson.LoadBank(bankPath, out _);
        Check(refilled.All(r => r.Legal != null), "--fill-legal writes every record's legal list");
        foreach (var r in refilled.Where(r => pairs.Positions.ContainsKey(r.Id)))
            Check(r.Legal.Count == pairs.Positions[r.Id].Keys.Length, $"{r.Id}: legal has {pairs.Positions[r.Id].Keys.Length} keys ({r.Legal.Count})");
        var r1 = refilled.First(r => r.Id == "R1");
        Check(r1.Legal.Any(node => (string)node == recordedKey), "R1: the replayed position's legal list carries the recorded action");

        string again = Path.Combine(dir, "results-again.json");
        code = LeagueSim.Bank.Run(new[] { "--bank", bankPath, "--method", "model", "--model", model, "--out", again });
        Check(code == 0, $"the second run exits 0 ({code})");
        Check(WithoutTiming(File.ReadAllText(results)) == WithoutTiming(File.ReadAllText(again)), "two runs of the same bank and model agree except for elapsed_ms");
        Check(Run(runs, "A2")["judge"]["routes_ok"].GetValue<int>() == 0, "A2's run carries routes_ok = 0 (the counterfactual check)");
        Check(Run(runs, "A1")["judge"]["routes_ok"].GetValue<int>() == 2, "A1's run carries routes_ok = 2");
        bool gumbel = Search.Gumbel;
        code = LeagueSim.Bank.Run(new[] { "--bank", bankPath, "--only", "A1", "--method", "search", "--model", model,
            "--search-tie", "value", "--search-simulations", "2", "--search-wave", "2", "--out", again });
        Check(code == 0 && Search.Gumbel == gumbel, "the tie experiment restores the process default");
        var report = JsonNode.Parse(File.ReadAllText(again + ".search.json"));
        var first = report["runs"][0];
        var rootStats = first["root"];
        Check(!(bool)report["gumbel"] && (bool)report["tie_by_value"] && (bool)rootStats["tied"], "audit records actual tie mode");
        Check((int)report["attempts"] == 2 && (int)report["completed"] == 2 && (double)report["efficiency"] == 1,
            "two real visits, no lost attempt");
        Check(rootStats["edges"].AsArray().Any(e => (string)e["key"] == (string)first["key"] && (int)e["visits"] > 0),
            "audit identifies the selected edge before the action mutates the board");
    }

    private static JsonObject Run(List<JsonObject> runs, string id) => runs.First(run => (string)run["id"] == id);

    private static List<JsonObject> Runs(string results)
    {
        var root = JsonNode.Parse(File.ReadAllText(results)).AsObject();
        Check((string)root["format"] == BankRecord.ResultsFormat && root["bank"] != null, "the results file carries the format and the bank name");
        Check(root.Select(p => p.Key).SequenceEqual(new[] { "format", "bank", "runs" }), "the results file has exactly format, bank, runs");
        var runs = root["runs"].AsArray().Select(node => node.AsObject()).ToList();
        foreach (var run in runs)
        {
            Check(run.Select(p => p.Key).SequenceEqual(new[] { "id", "method", "choice", "fallback", "elapsed_ms", "seed", "judge" }),
                $"run {(string)run["id"]} has exactly the seven documented keys");
            Check((string)run["method"] == "model" && (string)run["choice"] != null && run["fallback"].GetValueKind() is JsonValueKind.True or JsonValueKind.False,
                $"run {(string)run["id"]} names its method, choice and fallback");
            var judge = run["judge"].AsObject();
            Check(judge.Select(p => p.Key).SequenceEqual(new[] { "goal_met", "false_alarm", "defended", "route", "routes_ok" }),
                $"run {(string)run["id"]}'s judge has exactly the five documented keys");
            Check(judge["routes_ok"].GetValueKind() == JsonValueKind.Number && IsNull(run["seed"]),
                $"run {(string)run["id"]} carries routes_ok as a number and seed null for a deterministic item");
        }
        return runs;
    }

    private static bool IsNull(JsonNode node) => node == null || (node is JsonValue v && v.GetValueKind() == JsonValueKind.Null);

    private static string WithoutTiming(string json)
    {
        var root = JsonNode.Parse(json).AsObject();
        foreach (var run in root["runs"].AsArray()) run["elapsed_ms"] = 0;
        return root.ToJsonString();
    }

    // —— 题库 JSON 的搭法：从文本解析（JSON 的 null 要原样在），动作键由上面解析出来再转义进 solutions ——

    private static JsonObject Aggro() => Json("""
        {"classes": {"1": "PRIEST", "2": "PRIEST"}, "hand": {"1": ["CS2_029"], "2": []},
         "mana": {"1": 10, "2": 0}, "used": {"1": 0, "2": 0}, "hero": {"1": 30, "2": 9},
         "board": {"1": [{"card": "CS2_231", "attack": 3, "health": 2, "ready": true}], "2": [{"card": "CS2_231", "attack": 1, "health": 1, "ready": true}]}}
        """).AsObject();

    // 我方 4/5 换对面的 4/3：吃 4 点站住在 4/1，对面下一回合 1 费空手（抽到的是 6 费以上的填充卡）打不死它。
    // 4/4 不行——4/3 的 4 点攻击正好把它换成同归，判定器判「不成立」是对的。
    private static JsonObject Midrange() => Json("""
        {"classes": {"1": "PRIEST", "2": "PRIEST"}, "hand": {"1": [], "2": []},
         "mana": {"1": 10, "2": 0}, "used": {"1": 0, "2": 0},
         "board": {"1": [{"card": "CS2_231", "attack": 4, "health": 5, "ready": true}], "2": [{"card": "CS2_231", "attack": 4, "health": 3, "ready": true}]}}
        """).AsObject();

    private static JsonObject Control() => Json("""
        {"classes": {"1": "PRIEST", "2": "PRIEST"}, "hand": {"1": ["CS2_029"], "2": []},
         "mana": {"1": 10, "2": 0}, "used": {"1": 0, "2": 0}, "hero": {"1": 3, "2": 30},
         "board": {"1": [], "2": [{"card": "CS2_231", "attack": 2, "health": 2, "ready": true}]}}
        """).AsObject();

    private static JsonObject Otk() => Json("""
        {"classes": {"1": "PRIEST", "2": "PRIEST"}, "hand": {"1": ["CS2_029", "CS2_182"], "2": []},
         "mana": {"1": 10, "2": 0}, "used": {"1": 0, "2": 0}}
        """).AsObject();

    private static JsonObject MulliganHand() => Json("""
        {"mulligan": true, "classes": {"1": "PRIEST", "2": "PRIEST"}, "deck": {"1": ["CS2_231", "CS2_029", "CS2_182"], "2": []},
         "opening": {"1": ["CS2_231", "CS2_029", "CS2_182"]}}
        """).AsObject();

    private static JsonObject Answer() => Json("""{"answer": ["CS2_029"]}""").AsObject();

    private static JsonObject Cards(params string[] cards) => new JsonObject { ["cards"] = new JsonArray(cards.Select(card => (JsonNode)JsonValue.Create(card)).ToArray()) };

    private static JsonObject Position(string kind, string file, int? step, int seat, string builder, JsonObject pars) =>
        Json($"{{\"kind\":{Q(kind)},\"file\":{(file == null ? "null" : Q(file))},\"step\":{(step == null ? "null" : step.Value.ToString())},"
            + $"\"seat\":{seat},\"builder\":{(builder == null ? "null" : Q(builder))},\"params\":{pars.ToJsonString()}}}").AsObject();

    private static JsonObject Goal(string kind, string judge, JsonObject pars) =>
        Json($"{{\"kind\":{Q(kind)},\"judge\":{Q(judge)},\"params\":{pars.ToJsonString()}}}").AsObject();

    private static JsonObject Record(string id, string archetype, string polarity, JsonObject position, JsonObject goal, string pair, JsonArray changes, JsonArray solutions, string family) =>
        Json($"{{\"id\":{Q(id)},\"archetype\":{Q(archetype)},\"polarity\":{Q(polarity)},\"position\":{position.ToJsonString()},\"rules_version\":\"proof\","
            + $"\"deck_version\":{{\"1\":null,\"2\":null}},\"deck_family\":{{\"1\":{Q(family + "-1")},\"2\":{Q(family + "-2")}}},"
            + $"\"seed\":7,\"legal\":null,\"time_budget_ms\":500,\"goal\":{goal.ToJsonString()},\"pair\":{(pair == null ? "null" : Q(pair))},"
            + $"\"changes\":{changes.ToJsonString()},\"solutions\":{solutions.ToJsonString()},\"stochastic\":null,"
            + $"\"isolation\":{{\"split\":\"dev\",\"variant_of\":null,\"reviewed_failures\":0}}}}").AsObject();

    private static JsonObject Bank(params JsonObject[] records) =>
        Json("{\"format\":\"solostone-tactical-bank/1\",\"records\":[" + string.Join(",", records.Select(record => record.ToJsonString())) + "]}").AsObject();

    private static JsonArray Routes(params string[][] routes) => new JsonArray(routes.Select(route => (JsonNode)new JsonArray(route.Select(key => (JsonNode)JsonValue.Create(key)).ToArray())).ToArray());

    private static JsonArray Changes(params (string Field, bool From, bool To)[] changes) => new JsonArray(changes.Select(c => (JsonNode)new JsonObject
    {
        ["field"] = c.Field, ["from"] = c.From, ["to"] = c.To,
    }).ToArray());

    private static JsonArray Changes(params (string Field, int From, int To)[] changes) => new JsonArray(changes.Select(c => (JsonNode)new JsonObject
    {
        ["field"] = c.Field, ["from"] = c.From, ["to"] = c.To,
    }).ToArray());

    private static JsonNode Json(string text) => JsonNode.Parse(text);

    private static string Q(string value) => JsonSerializer.Serialize(value);

    private static string Write(string dir, string name, JsonObject bank)
    {
        string path = Path.Combine(dir, name);
        File.WriteAllText(path, bank.ToJsonString());
        return path;
    }

    private static string KeyOf(BankPosition position, Func<PlayerTask, bool> predicate, string what)
    {
        int i = Enumerable.Range(0, position.Legal.Count).FirstOrDefault(i => predicate(position.Legal[i]), -1);
        Check(i >= 0, $"{position.Item.Id}: {what} is offered");
        return i < 0 ? null : position.Keys[i];
    }

    private static bool IsPlay(PlayerTask task, string card) => task is PlayCardTask play && play.Source?.Card.Id == card;

    /// <summary>换牌全留；第一手先出牌，之后先攻击后出牌；没有就结束回合（AdviseProof 同一个脚本）。</summary>
    private sealed class ScriptedPolicy : IPolicy
    {
        private int _taken;

        public string Name => "scripted";

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN) return legal[^1];
            _taken++;
            PlayerTask task = _taken == 1
                ? legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                    ?? legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.MINION_ATTACK)
                : legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.MINION_ATTACK)
                    ?? legal.FirstOrDefault(item => item.PlayerTaskType == PlayerTaskType.PLAY_CARD);
            return task ?? legal.OfType<EndTurnTask>().FirstOrDefault() ?? legal[0];
        }
    }
}
