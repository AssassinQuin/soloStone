using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// 引擎代码里点名的卡牌 ID。规则：卡牌定义（CardSets/）之外，引擎代码不认卡牌 ID——一张卡是通过自己文件里的声明
// （card.<属性>、一个标签、Rules.Declare(card, …)）告诉引擎它是什么的，ID 只出现在这张卡自己的文件里。
// 今天还没有做到：2026-12-13 量的是 1456 处。这是一把闸：只能少，不能多。
internal static class EngineIdsProof
{
    // 2026-12-13 的基线：1456 次（1181 行）。按目录：Actions 630、Loader 482、Model 148、Presentation 72、Tasks 60、
    // Kettle 34、Config 22、Conditions 3、Effects 5。同一天少了一处：Model 里的 Card.GetTigerCard（它改的是共享的定义）删掉了，
    // 猛虎之灵的虎在自己的卡牌定义里带着数值，所以是 1455，Model 147。
    // 同一夜（类 D、E、C 那一批）又少了三处，都在 Actions（630 → 627），所以是 1452（1177 行）：伤害上限改成了卡侧的声明
    // （Actions/DamageCapRules.cs），CombatRules 里写死的活化铠甲和博尔夫·碎盾两处删掉；宝库闯入者「发现之后」的触发改由
    // 卡自己的文件声明，DiscoverRealRules 里扫全场找它的那一处删掉。
    // 2026-12-20 的清理又少了 50 处（Actions 9、Loader 40、Model 1；627→618、482→442、147→146），
    // 总数 1402（1152 行）：按实测把基线降到这里。
    // 2026-12-21 的 A1 前两组少了 6 处：留手法术供给者改卡侧声明（CastSpell 3 处）、扭曲巨兽换对机制
    // 搬回卡文件并让 HasState 问标签（BonusEffects 3 处）；Actions 618→612，总数 1396（1146 行）。
    // A1 后五组少了 23 处：施法重复分支里六张变形德鲁伊的永假排除删除（实体恒为手牌施放的法术）；
    // 梦境资格改卡侧声明（CostRules 3 处）、外部费用附魔声明（CostRules 2 处）、CATA_497e 由超时空传id（1 处）、
    // 奖励效果关键词表与保留附魔三张改卡侧声明（BonusEffects 11 处）。总数 1373（1133 行）。
    // B2' 目录机制（facts/league/catalogs/）落地：荣耀包 Bundles 40 处迁目录（FabledRules 清零），CatalogsProof
    // 闸转录错误。总数 1333（1122 行）。
    // Model 层 class-2 清理：被动英雄技能三张改 PassiveHeroPowerRules.Mark 卡侧声明（HeroPower 3 处）。
    // 五代理并发批（2026-12-21）：AssembleCatalog 321 迁 assemble.json、PayloadRules 36、Deckbuilding 16（Zilliax）、
    // Companion 3、Lifecycle RetainActor 3 与被动英雄技能 3 改卡侧声明。总数 958（789 行）。
    // 2026-12-21 A3 批：ClassicMatchCatalog 英雄技能表 9 对 + 变体别名 5 对、DarkGifts 礼物注册表 10 行
    // 三个纯数据表迁 facts/league/catalogs/（classic-hero-powers/classic-base-ids/dark-gifts），逻辑留引擎。
    // PinnedClassicCatalog 核查无内嵌载荷（卡行运行时从客户端规整、按 SourceBuild+Sha256 钉住），4 个逻辑位全留。
    // 2026-12-21 第二波（六代理并发）：Zephrys 许愿表 152、SubSpellRecipes 99/185 槽、DarkGifts 之外新迁
    // classic 技能对/别名、Cards.cs 英雄映射四表、注入/先驱/随机目标/不可预测/分身三连/死亡之翼减费、
    // 倒带与时间线 25 位改声明（W4），Draw/Lifecycle/Minion 残留清零。CatalogsProof 十二段转录闸同步。
    // 总数 577（台账 private/audit/wave3-engine-ids.tsv 实测）。
    // 2026-12-21 修复波：Enchantment/FollowRules 五臂改 enchant-grant-shapes 目录、PowerHistory 三表迁目录
    // （deck-spawn/require-public-origin/visual-timer-pairs）、EDR_489e1 与 JAIL_509e/BE_250e 改声明读点；
    // 量具 regex 放宽到多 id 空格串（+7 真阳性：ContinuationRegistry 路径串 5、DeckbuildingRules 消息串 2）。
    // 2026-12-21 六代理波：DiscoverRealRules（四张声明表）/ HealingRules+PrepareRules（两个目录）/
    // Copy.cs+TransformCopyTask（copy-shapes 目录）/ DrawReplacementRules（Board+Offboard 面）清 41 处，530→489。
    // 总数 489（台账 private/audit/wave5-engine-ids.tsv 实测）。
    private const int Baseline = 489;

    // 双引号字符串里的卡牌 ID token：SW_075、LOOT_017、CORE_LOE_011、GAME_005，带衍生牌和附魔的后缀（SW_075t、WW_0700p4e1、FP1_030e）。
    // 逐 token 匹配：前后不得再接标识符字符（不吃更长串的碎片），末尾的变长 lookbehind 断言「本行此位置之前有奇数个引号」＝在串内，
    // 所以普通代码里的标识符（TAG_SCRIPT_DATA_NUM_1 一类）和块注释里的裸 id 都不计；"A_1 B_2" 这种空格多 id 串逐个计。
    private static readonly Regex IdLiteral = new Regex(
        "(?<![A-Za-z0-9_])[A-Z0-9]{1,8}(?:_[A-Z0-9]{1,8})*_[0-9]{1,5}[a-z]{0,3}[0-9]?[a-z]?[0-9]?(?![A-Za-z0-9_])"
        + "(?<=(?:[^\"]*\"[^\"]*\")*[^\"]*\"[^\"]*)", RegexOptions.Compiled);

    private static readonly Regex LineComment = new Regex("//.*$", RegexOptions.Compiled);

    [GroupProof("engine-ids")]
    internal static void Run()
    {
        string root = Repo();
        var byDirectory = new SortedDictionary<string, int>();
        var lines = new List<string>();
        // 台账（2026-12-21 计划 A0）：SOLOSTONE_DUMP_ENGINE_IDS 给了路径就落一份 TSV（file/line/count/literals），
        // 给批次清理当输入；不给就什么都不写，proof 行为不变。
        var ledger = new List<string>();
        int total = 0;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "engine", "SabberStoneCore", "src"), "*.cs", SearchOption.AllDirectories))
        {
            string relative = file.Substring(root.Length + 1).Replace('\\', '/');
            // 卡牌定义是卡自己的文件：它点名自己和自己的衍生牌、附魔。
            if (relative.Contains("/bin/") || relative.Contains("/obj/") || relative.Contains("SabberStoneCore/src/CardSets/")) continue;
            string directory = relative.Substring("engine/SabberStoneCore/src/".Length).Split('/')[0];
            string path = relative.Substring("engine/SabberStoneCore/src/".Length);
            int number = 0;
            foreach (string text in File.ReadLines(file))
            {
                number++;
                MatchCollection matches = IdLiteral.Matches(LineComment.Replace(text, ""));
                if (matches.Count == 0) continue;
                total += matches.Count;
                byDirectory[directory] = byDirectory.GetValueOrDefault(directory) + matches.Count;
                lines.Add($"{path}:{number} x{matches.Count}");
                ledger.Add($"{path}\t{number}\t{matches.Count}\t{string.Join(",", matches.Select(m => m.Value))}");
            }
        }
        string ledgerPath = Environment.GetEnvironmentVariable("SOLOSTONE_DUMP_ENGINE_IDS");
        if (!string.IsNullOrEmpty(ledgerPath))
        {
            string? ledgerDir = Path.GetDirectoryName(Path.GetFullPath(ledgerPath));
            if (!string.IsNullOrEmpty(ledgerDir)) Directory.CreateDirectory(ledgerDir);
            File.WriteAllLines(ledgerPath, ledger);
            Console.WriteLine($"engine-ids ledger written to {ledgerPath} ({ledger.Count} lines)");
        }
        Console.WriteLine($"engine code names a card id {total} times on {lines.Count} lines outside the card definitions; the baseline of 2026-12-20 is {Baseline}"
            + (byDirectory.Count == 0 ? "" : ": " + string.Join(", ", byDirectory.Select(pair => pair.Key + " " + pair.Value))));
        Proof.Check(lines.Count > 0, "the engine's sources were found under " + root);
        Proof.Check(total <= Baseline, total - Baseline + " more card ids are named in engine code than the baseline. A card tells the engine what it is " +
            "through a declaration in its own file; the engine does not learn its id. The directories above show where to look; " +
            "a count that went down is good news: lower the baseline here and say so in the commit.");
    }

    private static string Repo()
    {
        // 归一的构建输出把产物挪到共享卷（Directory.Build.props）：程序集位置向上走不再经过仓库，容器把
        // SOLOSTONE_REPO（树模式/常驻/LSP）或 SOLOSTONE_DIR（fast 卷树）指到树根，优先用。
        var fromEnv = Environment.GetEnvironmentVariable("SOLOSTONE_REPO") ?? Environment.GetEnvironmentVariable("SOLOSTONE_DIR");
        if (fromEnv != null && File.Exists(Path.Combine(fromEnv, "AGENTS.md")) && Directory.Exists(Path.Combine(fromEnv, "engine", "SabberStoneCore", "src")))
            return fromEnv;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "engine", "SabberStoneCore", "src")))
                return dir.FullName;
        throw new InvalidOperationException("the repository root was not found above " + AppContext.BaseDirectory);
    }
}
