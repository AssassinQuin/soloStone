using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 狂野联赛卡的行为（docs/WILD_LEAGUE_TRACKER.md 的 T2）。登记入口在 Sets/League/LeagueCards.cs，
// 经 EffectModules.ApplyLeague 进来（Loader/CardContainer 在 LeagueFacts.Bind 之后调用）：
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
        RitualOfDoom();
        HandOfGuldan();
        WingWelding();
        FurnaceFuel();
        Cataclysm();
        Soularium();
        Console.WriteLine("PASS league cards: Dark Pact heals 4 or 8, Ritual of Doom, Hand of Gul'dan, Wing Welding, Furnace Fuel, Cataclysm, The Soularium");
    }

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    // 手牌里的第一张 id。
    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 和 LeagueFactsProof 的对局一样：固定种子、不洗牌、狂野格式；两张 30 张的牌表用 hand 的第一张凑。
    internal static Game NewGame(bool league, params string[] hand)
    {
        var deck = Enumerable.Repeat(Cards.FromId(hand[0]), 30).ToList();
        return NewGame(league, deck, deck, hand);
    }

    // 开一局，到一号玩家第一回合的行动阶段。StartGame 之后状态机自己会往下走（GameEventManager），
    // 不要再调 MainBegin：那是把回合开始重跑一遍，会多抽一张牌、重发一次回合开始的触发。
    // 开局照常发牌：一号玩家发 3 张，二号玩家发 4 张加硬币，回合开始再各抽一张，所以开局后手牌里已经有发到的牌、
    // 牌库顶也少了几张。牌表从牌库顶往下读：deck[0] 最先被发走，最后一张在牌库底。
    // hand1、hand2 是另外直接放进手牌的牌，不占牌表。要完全指定手牌，开局后用 SetHand。
    internal static Game NewGame(bool league, IEnumerable<Card> deck1, IEnumerable<Card> deck2,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = league,
            Player1StartingHand = hand1?.ToList(), Player1Deck = deck1.ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = deck2.ToList() });
        game.StartGame();
        return game;
    }

    // 把 player 的手牌换成 ids（从左到右）。原来手里的牌（开局发到的）挪到牌库底，牌库顶的顺序不变。
    internal static void SetHand(Game game, Controller player, params string[] ids)
    {
        foreach (var card in player.HandZone.ToArray())
            player.DeckZone.Add(player.HandZone.Remove(card), 0);
        foreach (var id in ids)
            Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));
    }

    // 往 player 的牌库顶上依次放 ids：先放的在下面，最后放的在最上面（下一次抽牌抽到它）。
    internal static void PutOnTop(Controller player, params string[] idsBottomUp)
    {
        foreach (var id in idsBottomUp)
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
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

    // 末日仪式（Story_09_RitualofDoom）：消灭一个友方随从；消灭前有 5 个或更多随从时，召唤一个 5/5 恶魔（CS3_002t）。
    // 满 7 个也要召唤：先结死再召唤，不然被销毁的随从占着格子，引擎 SummonTask 的 IsFull 会把恶魔吞掉
    // （记录 game-2026_12_16_19_43_12-26 第 45 步，7 个随从的场面消灭主菜后恶魔照出）；恶魔坐被消灭那只的格子。
    private static void RitualOfDoom()
    {
        foreach (int before in new[] { 5, 4 })
        {
            var game = NewGame(true, "Story_09_RitualofDoom");
            var minions = Enumerable.Range(0, before).Select(_ => Summon(game, "CS2_168")).ToArray();
            Play(game, "Story_09_RitualofDoom", minions[0].Id);
            Check(minions[0].Zone.Type == Zone.GRAVEYARD, "target destroyed");
            int left = before - 1 + (before >= 5 ? 1 : 0);
            Check(game.Player1.BoardZone.Count == left, $"board holds {left} minions after Ritual of Doom with {before}: {game.Player1.BoardZone.Count}");
            var demon = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS3_002t");
            Check(before >= 5 ? demon != null : demon == null, before >= 5 ? "5 or more minions summon the demon" : "4 minions summon nothing");
            if (demon != null) Check(demon.AttackDamage == 5 && demon.Health == 5, "the demon is a 5/5");
        }

        {
            var game = NewGame(true, "Story_09_RitualofDoom");
            var minions = Enumerable.Range(0, 7).Select(_ => Summon(game, "CS2_168")).ToArray();
            Play(game, "Story_09_RitualofDoom", minions[0].Id);
            Check(minions[0].Zone.Type == Zone.GRAVEYARD, "full board: target destroyed");
            Check(game.Player1.BoardZone.Count == 7, $"full board still holds 7 minions after the Ritual: {game.Player1.BoardZone.Count}");
            var demon = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS3_002t");
            Check(demon != null, "full board: the demon is still summoned");
            Check(demon != null && demon.ZonePosition == 0, $"the demon takes the destroyed minion's slot: {demon?.ZonePosition.ToString() ?? "-"}");
            Check(game.Player1.BoardZone[1] == minions[1], "the minions behind the destroyed one keep their order");
        }
    }

    // 古尔丹之手（BT_300）：打出或弃掉时抽 3 张。手牌里只有它、牌库 10 张：两种情况都是手牌 3 张、牌库 7 张。
    private static void HandOfGuldan()
    {
        var game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "BT_300");
        Check(game.Player1.HandZone.Count == 1 && game.Player1.DeckZone.Count == 10,
            $"start: hand {game.Player1.HandZone.Count}, deck {game.Player1.DeckZone.Count}");
        Play(game, "BT_300");
        Check(game.Player1.HandZone.Count == 3, $"playing Hand of Gul'dan draws 3 cards: hand {game.Player1.HandZone.Count} = [{string.Join(',', HandIds(game.Player1))}]");
        Check(game.Player1.DeckZone.Count == 7, $"playing Hand of Gul'dan leaves 7 cards in the deck: {game.Player1.DeckZone.Count}");

        game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "BT_300");
        var guldan = InHand(game.Player1, "BT_300");
        Generic.DiscardBlock(game.Player1, guldan);
        Check(guldan.Zone.Type == Zone.GRAVEYARD, "Hand of Gul'dan is discarded");
        Check(game.Player1.HandZone.Count == 3 && game.Player1.DeckZone.Count == 7,
            $"discarding Hand of Gul'dan draws 3 cards: hand {game.Player1.HandZone.Count}, deck {game.Player1.DeckZone.Count}");
    }

    // 飞翼焊装（TTN_463）：弃掉费用最高的牌，对所有随从造成等同其费用的伤害。弃掉的锅炉燃料（3 费）先抽 2，再结算伤害；
    // 手里另一张是 1 费的 CS2_168。
    private static void WingWelding()
    {
        foreach (bool withFuel in new[] { true, false })
        {
            var game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, withFuel ? new[] { "TTN_463", "WW_441", "CS2_168" } : new[] { "TTN_463" });
            var mine = Summon(game, "CS2_179");                 // CS2_179 Sen'jin Shieldmasta，3/5
            var theirs = Summon(game.Player2, "CS2_179");
            Play(game, "TTN_463");
            if (withFuel)
            {
                Check(game.Player1.GraveyardZone.Any(c => c.Card.Id == "WW_441"), $"Wing Welding discards Furnace Fuel, the highest Cost card: hand [{string.Join(',', HandIds(game.Player1))}], graveyard [{string.Join(',', game.Player1.GraveyardZone.Select(c => c.Card.Id))}]");
                Check(game.Player1.HandZone.Count == 3, $"Furnace Fuel drew 2 cards when discarded: hand [{string.Join(',', HandIds(game.Player1))}]");
                Check(mine.Health == 2 && theirs.Health == 2, $"Wing Welding deals 3, Furnace Fuel's Cost, to all minions: {mine.Health} and {theirs.Health} health left");
            }
            else
            {
                Check(mine.Health == 5 && theirs.Health == 5, "Wing Welding with no other card in hand deals no damage");
            }
        }
    }

    // 锅炉燃料（WW_441）：打出、弃掉、被销毁时都抽 2。销毁只有一种来源：抽到它时手牌已满（上限 10 张）。
    private static void FurnaceFuel()
    {
        var game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "WW_441");
        Play(game, "WW_441");
        Check(HandIds(game.Player1).SequenceEqual(new[] { "CS2_168", "CS2_168" }), $"playing Furnace Fuel draws 2 cards: [{string.Join(',', HandIds(game.Player1))}]");

        game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "WW_441");
        var fuel = InHand(game.Player1, "WW_441");
        Generic.DiscardBlock(game.Player1, fuel);
        Check(fuel.Zone.Type == Zone.GRAVEYARD && game.Player1.HandZone.Count == 2, "discarding Furnace Fuel draws 2 cards");

        // 手牌 10 张，牌库顶依次是锅炉燃料和两张别的牌：三张都烧掉，手牌仍是 10 张。
        game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1, Enumerable.Repeat("CS2_168", 10).ToArray());
        PutOnTop(game.Player1, "CS2_120", "CS2_121", "WW_441");
        int deck = game.Player1.DeckZone.Count, burnt = game.Player1.GraveyardZone.Count;
        Generic.Draw(game.Player1);
        Check(game.Player1.HandZone.Count == 10, $"a hand of 10 stays 10 when Furnace Fuel is burnt: {game.Player1.HandZone.Count}");
        Check(game.Player1.DeckZone.Count == deck - 3, $"burnt Furnace Fuel drew 2 cards, which burnt too: deck {game.Player1.DeckZone.Count}, was {deck}");
        Check(game.Player1.GraveyardZone.Count == burnt + 3, $"three cards were burnt: graveyard {game.Player1.GraveyardZone.Count}, was {burnt}");

        // 被别的效果销毁（液压压裂没选中的牌走 Generic.DestroyCardBlock）：同样抽 2。
        game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1);
        PutOnTop(game.Player1, "CS2_168", "CS2_120", "WW_441");
        var inDeck = game.Player1.DeckZone.TopCard;
        Generic.DestroyCardBlock(game.Player1, inDeck);
        Check(inDeck.Zone.Type == Zone.GRAVEYARD && HandIds(game.Player1).SequenceEqual(new[] { "CS2_120", "CS2_168" }),
            $"destroying Furnace Fuel in the deck draws 2 cards: hand [{string.Join(',', HandIds(game.Player1))}]");
    }

    // 大灾变（LOOT_417）：联赛里是消灭所有随从、随机弃 2 张；普通对局仍是自带的弃掉整手牌。
    private static void Cataclysm()
    {
        foreach (bool league in new[] { true, false })
        {
            var game = NewGame(league, Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "LOOT_417", "CS2_029", "CS2_029", "CS2_029", "CS2_029");
            Summon(game, "CS2_179"); Summon(game, "CS2_179"); Summon(game.Player2, "CS2_179"); Summon(game.Player2, "CS2_179");
            Play(game, "LOOT_417");
            Check(game.Player1.BoardZone.IsEmpty && game.Player2.BoardZone.IsEmpty, "Cataclysm destroys all minions");
            Check(game.Player1.HandZone.Count == (league ? 2 : 0),
                league ? $"league Cataclysm discards 2 cards: {game.Player1.HandZone.Count} left" : $"ordinary Cataclysm discards the hand: {game.Player1.HandZone.Count} left");
        }
    }

    // 莫瑞甘的灵界（BOT_568）：抽 3 张，它们是临时的，回合结束时弃掉。上游脚本已是对的，这里只验证。
    private static void Soularium()
    {
        var game = NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        SetHand(game, game.Player1, "BOT_568");
        Play(game, "BOT_568");
        Check(HandIds(game.Player1).SequenceEqual(new[] { "CS2_168", "CS2_168", "CS2_168" }), $"The Soularium draws 3 cards: [{string.Join(',', HandIds(game.Player1))}]");
        Check(game.Process(EndTurnTask.Any(game.Player1)), "end turn is accepted");
        Check(game.Player1.HandZone.IsEmpty, $"The Soularium's cards are discarded at the end of the turn: {game.Player1.HandZone.Count} left");
    }
}
