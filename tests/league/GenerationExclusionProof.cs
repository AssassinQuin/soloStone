using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.RandomPools;

// 生成排除（tracker G 节「当前队列」④，P2 池缺口）。官方把一批卡挡在所有生成之外：客户端数据按卡记在
// 定义行 tag 2936/4445 上（对局开始 / 构筑变形 / Fabled 的特殊卡与它们的衍生；JAIL_509 还是 patch 37.2.2 起
// 唯一的狂野禁卡），Hearthstone Wiki Generate 页「Excluded from card generation」（Wild format 版）另点了几张
// 没有这个标签的（花残骸的死骑卡、星空投影球）。LeaguePools.Extras 之前不看这两处，28 张已实现的可收集卡
// 全都站在联赛的随机和发现池里。修法：卡在自己的 Configure 里声明 ExcludedFromGeneration，池只问
// DeckbuildingRules.NeverGenerated，引擎不点名（卡文件注释里各写了根因）。这里钉三件事：声明在、
// 联赛清单不收、联赛对局的池不发。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GenerationExclusionProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    // 23 张客户端 tag 2936（行上带只读排除标签）+ 5 张 wiki Generate 页点名（行上没有标签）。
    private static readonly (string Id, bool ClientTag)[] Excluded =
    {
        ("JAIL_509", true), ("JAIL_384", true), ("JAIL_397", true), ("JAIL_430", true),
        ("JAIL_504", true), ("JAIL_800", true), ("JAIL_831", true), ("JAIL_860", true),
        ("CATA_EVENT_110", true), ("CS3_035", true), ("EDR_000", true), ("EDR_845", true),
        ("TIME_005", true), ("TIME_009", true), ("TIME_020", true), ("TIME_209", true), ("TIME_211", true),
        ("TIME_609", true), ("TIME_619", true), ("TIME_850", true), ("TIME_852", true), ("TIME_875", true), ("TIME_890", true),
        ("RLK_051", false), ("RLK_706", false), ("RLK_707", false), ("CORE_RLK_063", false), ("TOY_378", false)
    };

    [GroupProof("generation-exclusion")]
    internal static void Run()
    {
        Declarations();
        Manifests();
        LeaguePool();
        Console.WriteLine($"PASS generation-exclusion: {Excluded.Length} cards stay out of every league pool");
    }

    // 每张卡的声明与它的数据事实一致：已实现、可收集、卡文件声明了排除、谓词认账；带标签组的行上真有 tag 2936，
    // wiki 组的行上真没有（两份证据各管各的，混了就说明名单写歪了）。
    private static void Declarations()
    {
        foreach (var (id, clientTag) in Excluded)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible, "an excluded card is a collectible card with a behaviour: " + id);
            Check(card.ExcludedFromGeneration, "the card's own file declares the generation exclusion: " + id);
            Check(DeckbuildingRules.NeverGenerated(id), "NeverGenerated asks the declaration: " + id);
            bool tagged = card[(GameTag)2936] != 0 || card[(GameTag)4445] != 0;
            Check(tagged == clientTag, "the client exclusion tag matches the list: " + id);
        }
        // 没声明的照旧可生成：声明机制不许误伤。
        Check(!DeckbuildingRules.NeverGenerated("FP1_002") && !DeckbuildingRules.NeverGenerated("CS2_179"),
            "cards without the declaration stay generatable");
        Check(DeckbuildingRules.NeverGenerated("TOY_330"), "Zilliax stays in the generation ban pool: TOY_330");
    }

    // 两份清单都不收：已安装的钉死清单今天就没有它们（目录刷新把一张钉进来时这里先响），联赛清单的
    // Standard 和 Past 两个范围一张都不能出现。
    private static void Manifests()
    {
        var installed = OfflinePoolManifest.Installed;
        var league = OfflinePoolManifest.League;
        var excluded = Excluded.Select(e => e.Id).ToArray();
        Check(!installed.Standard.Concat(installed.Past).Select(m => m.CardId).Any(excluded.Contains),
            "the installed manifest pins none of the excluded cards");
        var memberIds = league.Standard.Concat(league.Past).Select(m => m.CardId).ToArray();
        Check(!memberIds.Any(excluded.Contains), "the league manifest holds none of the excluded cards");
    }

    // 联赛对局：随机池（新式脚本走同一个清单）与发现候选都不发这 28 张；没排除的照旧在。
    private static void LeaguePool()
    {
        var game = NewGame();
        var poolIds = Cards.RandomPool(game, PoolDestination.Hand).All.Select(c => c.Id).ToArray();
        var excluded = Excluded.Select(e => e.Id).ToArray();
        Check(!poolIds.Any(excluded.Contains), "the league random pool deals none of the excluded cards");
        var offered = OfflineCardPools.Candidates(game, CardClass.SHAMAN, OfflinePoolFilter.Discover(type: CardType.MINION), 0)
            .Select(c => c.Id).ToArray();
        Check(!offered.Any(excluded.Contains), "a league Discover offers none of the excluded minions");
        Check(offered.Contains("FP1_002"), "a league Discover still offers ordinary Wild cards: FP1_002");
    }

    // 和 LeaguePoolProof 的对局一样：固定种子、不洗牌、跳过换牌；联赛对局默认是 FT_WILD 加 WildLeague（池格式引擎自己归一成 Wild）。
    private static Game NewGame(int seed = 1)
    {
        var game = new Game(new GameConfig {
            RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false, History = true,
            FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Standard, WildLeague = true,
            Player1HeroClass = CardClass.SHAMAN, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList() });
        game.StartGame();
        return game;
    }
}
