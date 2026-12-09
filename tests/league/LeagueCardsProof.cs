using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 狂野联赛卡的行为（docs/WILD_LEAGUE_TRACKER.md 的 T2）。登记入口在 Sets/League/LeagueCards.cs，
// 经 EffectModules.ApplyLeague 进来（Loader.CardContainer 在 LeagueFacts.Bind 之后调用）：
// 校正卡的行为只配在联赛对局用的校正版上，普通对局仍是自带的那份。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueCardsProof
{
    // 下面几个帮助函数各张卡的 proof 文件共用，只加不改签名。
    internal static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("league-cards")]
    internal static void Run()
    {
        DarkPact();
        Console.WriteLine("PASS league cards: ordinary Dark Pact heals 4, league Dark Pact heals 8");
    }

    // 和 LeagueFactsProof 的对局一样：固定种子、不洗牌；两张 30 张的牌表用 hand 的第一张凑，
    // hand 里的卡开局后进一号玩家手里（GameConfig 的 StartingHand，MainBegin 时落进手牌），到一号玩家的第一回合。
    internal static Game NewGame(bool league, params string[] hand)
    {
        var deck = Enumerable.Repeat(Cards.FromId(hand[0]), 30).ToList();
        return NewGame(league, deck, deck, hand);
    }

    // 牌表和起手都由调用方给。牌表从牌库顶往下读：deck[0] 最先抽到，最后一张在牌库底（Shuffle = false 时
    // Game 把列表倒过来放进牌库）。起手里的卡不占牌表：它们开局时另算，直接落进手牌。
    internal static Game NewGame(bool league, IEnumerable<Card> deck1, IEnumerable<Card> deck2,
        IEnumerable<string> hand1, IEnumerable<string> hand2 = null)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = league,
            Player1StartingHand = hand1.ToList(), Player1Deck = deck1.ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = deck2.ToList() });
        game.StartGame();
        game.MainBegin();
        return game;
    }

    // 直接放进一号玩家的战场，写法抄 Core2026Proof.Summon。
    internal static Minion Summon(Game game, string id) => Summon(game.Player1, id);

    internal static Minion Summon(Controller owner, string id)
    {
        var game = owner.Game;
        var minion = (Minion)Entity.FromCard(owner, Cards.FromId(id));
        Generic.SummonBlock(game, minion, -1, null);
        game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    // 从一号玩家手里打出 id；target 是目标实体的编号，-1 表示无目标。法力照 Core2026Proof.PlayEntity 顶满。
    internal static void Play(Game game, string id, int target = -1)
    {
        var player = game.Player1;
        var source = player.HandZone.First(c => c.Card.Id == id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    // 黑暗契约（LOOT_017）：联赛里消灭友方随从后给英雄恢复 8 点（自带是 4 点）。
    private static void DarkPact()
    {
        foreach (bool league in new[] { true, false })
        {
            var game = NewGame(league, "LOOT_017");
            var minion = Summon(game, "CS2_168");            // CS2_168 Murloc Raider，生命 1
            game.Player1.Hero.Damage = 14;                   // 起始 30，受过 14 点伤，打出前是 16
            int health = league ? 24 : 20;                   // 16 + 8（联赛）/ 16 + 4（普通）
            Play(game, "LOOT_017", minion.Id);
            Check(minion.Zone.Type == Zone.GRAVEYARD, "target destroyed");
            Check(game.Player1.Hero.Health == health, league ? "league Dark Pact heals 8" : "ordinary Dark Pact heals 4");
        }
    }
}
