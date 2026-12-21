using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 狂野联赛池（docs/WILD_LEAGUE_TRACKER.md 的 T1b）。联赛对局里随机和发现的候选是整个狂野池；
// 不开开关的对局逐张不变。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeaguePoolProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    private const string KeptOut = "heroes, quests, encounter-only cards, a card the game never generates (Zilliax, the five Titans, the two Starships, the retail per-card generation exclusions), a league card without behaviour and a second printing stay out";
    // 官方按卡生成排除（声明落在各卡文件自己的 Configure 上：ExcludedFromGeneration → DeckbuildingRules
    // .NeverGenerated，池的引擎侧 LeaguePools.Extras 只问这个谓词；GenerationExclusionProof 钉声明的存在）。
    // 这里照名单点名、不调引擎的谓词——进池规则独立再写一遍，两处一致才算规则没被写歪。名单口径 = 声明过的
    // 每一张：客户端 tag 2936 的 23 张（对局开始/构筑变形特殊卡与 Fabled；JAIL_509 还是 patch 37.2.2 的狂野
    // 禁卡）+ wiki Generate 页「Excluded from card generation」点名的没带标签的（残骸死骑卡、星空投影球）。
    // 残骸死骑卡一家里两张是 CORE 重印、也要点名：CORE_RLK_063（FrostwyrmsFury）和 CORE_RLK_706
    // （AlexandrosMograine 的同一个 Configure 同时登记本体 RLK_706 和它的 CORE 重印，两张都带着声明）——
    // 漏点一张，它就是可收集+已实现+声明了排除：引擎侧不进池，镜像名单把它算进期望，这条就红
    // （2026-12-21 的 2394 vs 2395、missing CORE_RLK_706 就是这一张）。
    private static readonly string[] GenerationExcluded =
    {
        "JAIL_509", "JAIL_384", "JAIL_397", "JAIL_430", "JAIL_504", "JAIL_800", "JAIL_831", "JAIL_860",
        "CATA_EVENT_110", "CS3_035", "EDR_000", "EDR_845",
        "TIME_005", "TIME_009", "TIME_020", "TIME_209", "TIME_211", "TIME_609", "TIME_619", "TIME_850", "TIME_852", "TIME_875", "TIME_890",
        "RLK_051", "RLK_706", "RLK_707", "CORE_RLK_063", "CORE_RLK_706", "TOY_378"
    };
    private static readonly string[] NeverInThePool = new[] { "HERO_01", "ICC_828", "UNG_028", "CS2_029", "TOY_330", "TTN_960", "TTN_903", "TTN_429", "TTN_800", "YOG_516", "SC_999t", "GDB_100t2" }.Concat(GenerationExcluded).ToArray();

    [GroupProof("league-pool")]
    internal static void Run()
    {
        Manifest();
        LeagueGame();
        OrdinaryGames();
        SnapshotsAndGuard();
        var league = OfflinePoolManifest.League;
        Console.WriteLine($"PASS league pool: {league.Standard.Count} standard members, {league.Past.Count} past members"
            + $" ({Extras().Length} implemented Wild cards added), ordinary games unchanged");
    }

    private static OfflinePoolManifest Installed => OfflinePoolPolicy.Load().BuildManifest();

    // 进池规则在这里独立再写一遍，不和 LeaguePools 共用代码：两处一致才算规则没被写歪。
    private static string[] Extras()
    {
        var installed = Installed;
        var pinned = installed.Standard.Concat(installed.Past).ToArray();
        var identities = pinned.Select(m => CardIdentity.OfDbf(m.DbfId)).ToHashSet();
        var ids = pinned.Select(m => m.CardId).ToHashSet(StringComparer.Ordinal);
        // 补进来的卡之间同样按身份去重（2026-12-11，batch-18-deathknight）：同一张卡的两个版本留资产编号小的。
        var chosen = new List<string>();
        // 游戏不许生成的卡不进池（2026-12-12）：齐利亚斯豪华版3000型在生成禁用名单里、泰坦整类不许被随机生成
        // （Hearthstone Wiki 的 Zilliax Deluxe 3000 和 Titan 两页；这里自己点名，不调引擎的谓词）。
        // 2026-12-21（tracker G 节 ④）：加上官方按卡生成排除的 28 张（客户端 tag 2936/4445 + wiki Generate 页点名）。
        foreach (Card c in Cards.All.Where(c => c.Collectible && c.Implemented && c.Type != CardType.HERO
                && !GenerationExcluded.Contains(c.Id)
                && c.Id != "TOY_330" && c.Id != "TTN_960" && c.Id != "TTN_903" && c.Id != "TTN_429"
                && c.Id != "TTN_800" && c.Id != "YOG_516"
                && !c.Tags.ContainsKey(GameTag.QUEST) && !identities.Contains(c.Identity) && !ids.Contains(c.Id))
            .OrderBy(c => c.AssetId))
            if (identities.Add(c.Identity))
                chosen.Add(c.Id);
        return chosen.ToArray();
    }

    private static void Manifest()
    {
        var installed = Installed;
        var league = OfflinePoolManifest.League;
        Check(league.PolicyVersion == "wild-league/1" && !ReferenceEquals(league, installed) && league.Wild && !installed.Wild
            && league.Hash != installed.Hash, "the league manifest is its own manifest");
        Check(league.Standard.Select(m => m.CardId).SequenceEqual(installed.Standard.Select(m => m.CardId)), "the league keeps the installed Standard members in order");
        Check(league.Past.Take(installed.Past.Count).Select(m => m.CardId).SequenceEqual(installed.Past.Select(m => m.CardId)), "the league keeps the installed Past members first");
        var extras = league.Past.Skip(installed.Past.Count).Select(m => m.CardId).ToArray();
        var expected = Extras();
        Check(extras.SequenceEqual(expected), $"the league adds exactly the implemented Wild cards: {extras.Length} vs {expected.Length};"
            + $" only in the pool: [{string.Join(", ", extras.Except(expected).Take(6))}] missing: [{string.Join(", ", expected.Except(extras).Take(6))}]");
        var clash = extras.GroupBy(id => Cards.FromId(id).Identity).Where(g => g.Count() > 1)
            .Select(g => string.Join("=", g)).ToList();
        Check(clash.Count == 0, $"no two added cards are printings of one card: [{string.Join("; ", clash.Take(6))}]");
        foreach (string id in new[] { "FP1_002", "LOOT_017", "LOOT_417", "AT_063", "FP1_025", "CS2_103", "ULD_003" })
            Check(extras.Contains(id), "an implemented Wild card joins the pool: " + id);
        var memberIds = league.Standard.Concat(league.Past).Select(m => m.CardId).ToHashSet(StringComparer.Ordinal);
        // 清单里已经有它的另一个版本（比如标准池里的重印），就不再加这一个。
        Check(extras.Contains("ULD_003") && Cards.FromId("ULD_003").Implemented
            && StandardSets.PoolMode(Cards.FromId("ULD_003")) == CardPoolMode.Wild,
            "a wild card outside the standard window still joins: ULD_003");
        Check(!extras.Contains("CS2_029") && memberIds.Any(id => Cards.FromId(id).Identity == Cards.FromId("CS2_029").Identity),
            "the original printing of a Core reprint is not added: CS2_029");
        Check(!NeverInThePool.Any(memberIds.Contains), KeptOut);
        Check(ReferenceEquals(OfflinePoolManifest.League, league), "the league manifest is built once");

        // 卡表是唯一数据源，每张卡只有一份定义（2026-12-21 双版本退役）：清单里的每个成员就是已安装清单
        // 钉住的那张卡，数值随注册表（基文件刷新把卡表值写进了行里）。
        var leagueMembers = league.Standard.Concat(league.Past).ToDictionary(m => m.CardId, StringComparer.Ordinal);
        foreach (var pinned in installed.Standard.Concat(installed.Past))
            Check(ReferenceEquals(leagueMembers[pinned.CardId], pinned), "a member is the pinned one: " + pinned.CardId);
        var reincarnate = OfflinePoolManifest.Definition(leagueMembers["FP1_025"]);
        Check(reincarnate.Cost == 1 && Cards.FromId("FP1_025").Cost == 1,
            "Reincarnate costs 1 everywhere, the card-table value (pool and registry are the one definition)");
        Check(installed.Standard.Concat(installed.Past).All(m => OfflinePoolManifest.Definition(m).Id == m.CardId),
            "the installed manifest is left alone (every member deals its own card)");
    }

    private static void LeagueGame()
    {
        var installed = Installed;
        var extraIds = Extras().ToHashSet(StringComparer.Ordinal);
        var game = NewGame(league: true);
        Check(game.PoolFormat == GenerationFormat.Wild && ReferenceEquals(game.OfflinePools, OfflinePoolManifest.League), "a league game plays the league pool in the Wild format");
        var pool = Cards.RandomPool(game, PoolDestination.Hand);
        var poolIds = pool.All.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        Check(new[] { "FP1_002", "LOOT_017", "AT_063" }.All(poolIds.Contains), "the league pool holds old Wild cards");
        Check(pool.All.All(c => c.Implemented && c.Collectible), "the league pool holds only collectible cards with a behaviour");
        // 随机池自己还有几条排除规则（MatchRandomPool 的构造函数）：英雄牌和地标、三颗符文的牌、巨型先驱本体、上古之神。
        // 补进来的卡除去这些，一张都不能少。按联赛清单发出来的那张卡算（卡表是唯一数据源，符文数就是注册表那张的）。
        var dealt = OfflinePoolManifest.League.Past.Skip(installed.Past.Count).ToDictionary(m => m.CardId, OfflinePoolManifest.Definition, StringComparer.Ordinal);
        bool RandomPoolMayHold(Card c) => c.Type != CardType.HERO && c.Type != CardType.LOCATION
            && c[GameTag.COST_BLOOD] + c[GameTag.COST_FROST] + c[GameTag.COST_UNHOLY] < 3
            && !(c.Tags.TryGetValue((GameTag)2247, out int colossal) && colossal > 0 && c.Tags.TryGetValue((GameTag)4538, out int herald) && herald > 0)
            && !(c.Tags.TryGetValue((GameTag)4754, out int oldGod) && oldGod > 0);
        var missing = extraIds.Where(id => RandomPoolMayHold(dealt[id]) && !poolIds.Contains(id)).Take(6).ToArray();
        Check(missing.Length == 0, "every added card a random pool may hold is in it: missing [" + string.Join(", ", missing) + "]");
        Check(!NeverInThePool.Any(poolIds.Contains), KeptOut);
        Check(pool.All.Single(c => c.Id == "FP1_025").Cost == 1, "the league pool holds the card-table Reincarnate");
        Check(game.CloneForSimulation(1).PoolFormat == GenerationFormat.Wild && game.Clone().OfflinePools.Hash == OfflinePoolManifest.League.Hash
            && game.CloneExact().WildLeague, "clones keep the league pool");

        // 老式发现：发现亡语要能出旧狂野卡
        var offered = new HashSet<string>(StringComparer.Ordinal);
        for (int seed = 1; seed <= 40; seed++)
        {
            var g = NewGame(league: true, seed: seed);
            g.Player1.Choice = null;
            new DiscoverTask(DiscoverType.DEATHRATTLE_MINIONS).Process(g, g.Player1, g.Player1.Hero, null, new TaskStack());
            foreach (int id in g.Player1.Choice.Choices) offered.Add(g.IdEntityDic[id].Card.Id);
        }
        Check(offered.Any(extraIds.Contains), "a league game discovers old Wild deathrattle minions: " + string.Join(", ", offered.OrderBy(x => x, StringComparer.Ordinal).Take(6)));
        Check(offered.All(id => Cards.FromId(id)[GameTag.DEATHRATTLE] == 1 && Cards.FromId(id).Type == CardType.MINION), "discovered deathrattle minions are deathrattle minions");

        // 新式脚本：不写范围、写 Standard、写 Wild 三种都是整个狂野池；写 Past 只有标准池以外的
        var minion = OfflinePoolFilter.Discover(type: CardType.MINION);
        var whole = OfflineCardPools.Candidates(game, CardClass.SHAMAN, minion, 0).Select(c => c.Id).ToArray();
        var past = OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION, scope: PoolScope.Past), 0).Select(c => c.Id).ToArray();
        var standardIds = installed.Standard.Select(m => m.CardId).ToHashSet(StringComparer.Ordinal);
        Check(whole.Length > 500 && whole.Any(extraIds.Contains) && past.Length > 300 && past.All(id => !standardIds.Contains(id)),
            $"scripted pools draw from the whole Wild pool: {whole.Length}/{past.Length}");
        Check(OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION, scope: PoolScope.Standard), 0).Select(c => c.Id).SequenceEqual(whole)
            && OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION, scope: PoolScope.Wild), 0).Select(c => c.Id).SequenceEqual(whole),
            "a Standard-scoped recipe in a league game is the Wild scope");
        var oneCost = OfflinePoolFilter.Discover(type: CardType.SPELL, maxCost: 1);
        Check(OfflineCardPools.Candidates(game, CardClass.SHAMAN, oneCost, 0).Any(c => c.Id == "FP1_025" && c.Cost == 1),
            "a league game discovers the card-table 1-cost Reincarnate");
        Check(!OfflineCardPools.Candidates(NewGame(league: false), CardClass.SHAMAN, oneCost, 0).Any(c => c.Id == "FP1_025"),
            "the ordinary pool's composition is unchanged (it never held Reincarnate)");
        var pirates = OfflineCardPools.Candidates(game, CardClass.WARRIOR, OfflinePoolFilter.Random(type: CardType.MINION, race: Race.PIRATE), 0).Select(c => c.Id).ToArray();
        Check(pirates.Any(extraIds.Contains), "a league game finds old Wild pirates: " + string.Join(", ", pirates.OrderBy(x => x, StringComparer.Ordinal).Take(5)));
    }

    // 不开开关的对局：默认的 Standard 池格式，和单写 PoolFormat = Wild 的，候选都要和直接用已安装清单算出来的一模一样。
    private static void OrdinaryGames()
    {
        var installed = Installed;
        Check(MatchRandomPool.WildExtra(installed).Count == 0, "the installed manifest still adds nothing for the Wild format");
        Check(Cards.RandomPool(NewGame(league: false, pool: GenerationFormat.Wild)).All.Select(c => c.Id)
            .SequenceEqual(Cards.RandomPool(NewGame(league: false)).All.Select(c => c.Id)), "without the switch the Wild format is still the Standard pool");
        var cases = new[] {
            (CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION)),
            (CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.SPELL, maxCost: 1)),
            (CardClass.WARRIOR, OfflinePoolFilter.Random(type: CardType.MINION, race: Race.PIRATE)),
            (CardClass.DRUID, OfflinePoolFilter.Random(type: CardType.MINION, scope: PoolScope.Past)),
            (CardClass.MAGE, OfflinePoolFilter.Random(type: CardType.SPELL, keyword: GameTag.SECRET)),
            (CardClass.WARLOCK, OfflinePoolFilter.Random(type: CardType.MINION, minCost: 5, maxCost: 6, scope: PoolScope.Wild)) };
        foreach (var (hero, filter) in cases)
        {
            var expected = OfflineCardPools.Candidates(installed, hero, filter, 0).Select(c => c.Id).ToArray();
            foreach (var poolFormat in new[] { GenerationFormat.Standard, GenerationFormat.Wild })
                Check(OfflineCardPools.Candidates(NewGame(league: false, pool: poolFormat), hero, filter, 0).Select(c => c.Id).SequenceEqual(expected)
                    && expected.Length > 0, $"an ordinary game keeps the installed pool: {filter.Scope} {hero}");
        }
    }

    private static void SnapshotsAndGuard()
    {
        var game = NewGame(league: true);
        var bytes = game.SaveSnapshot();
        var loaded = Game.LoadSnapshot(bytes);
        Check(loaded.WildLeague && loaded.PoolFormat == GenerationFormat.Wild && ReferenceEquals(loaded.OfflinePools, OfflinePoolManifest.League)
            && bytes.SequenceEqual(loaded.SaveSnapshot()), "a league snapshot round-trips on the league manifest");
        Check(Cards.RandomPool(loaded).All.Select(c => c.Id).SequenceEqual(Cards.RandomPool(game).All.Select(c => c.Id)), "the loaded league game plays the same pool");
        var plain = new GameConfig { FormatType = FormatType.FT_WILD, History = true, Logging = false };
        Rejects<SerializationException>(() => Game.LoadSnapshot(bytes, plain), "a config without the switch is rejected for a league snapshot");
        Rejects<SerializationException>(() => Game.LoadSnapshot(NewGame(league: false).SaveSnapshot(),
            new GameConfig { FormatType = FormatType.FT_WILD, History = true, Logging = false, WildLeague = true }), "a config with the switch is rejected for an ordinary snapshot");
        Rejects<SerializationException>(() => Game.LoadSnapshot(bytes, new GameConfig { FormatType = FormatType.FT_WILD, History = true, Logging = false, PoolFormat = GenerationFormat.Wild }),
            "a config that only asks for the Wild format is rejected for a league snapshot");
        Rejects<ArgumentException>(() => NewGame(league: true, format: FormatType.FT_STANDARD), "a league game cannot be FT_STANDARD");
        Rejects<ArgumentException>(() => NewGame(league: true, format: FormatType.FT_CLASSIC), "a league game cannot be FT_CLASSIC");
    }

    private static void Rejects<T>(Action action, string message) where T : Exception
    {
        try { action(); Check(false, message); }
        catch (T) { Check(true, message); }
    }

    // 和 MatchRandomSamplerProof 的对局一样：固定种子、不洗牌、跳过换牌，10 点法力。联赛对局默认是 FT_WILD 加 WildLeague。
    private static Game NewGame(bool league, int seed = 1, FormatType format = FormatType.FT_WILD, GenerationFormat pool = GenerationFormat.Standard)
    {
        var game = new Game(new GameConfig {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false, History = true,
            FormatType = format, PoolFormat = pool, WildLeague = league, Player1HeroClass = CardClass.SHAMAN, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList() });
        game.StartGame();
        game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
        return game;
    }
}
