using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 潜行者卡牌行为回归，覆盖 .superpowers/survey/batch-11-rogue.tsv 中的 25 张卡。
// ULD_286 已有联赛行为，本组覆盖清单中的其余卡牌。
// SCH_305 的换回时机照实测规则写：施放的那回合结束就换回，不是卡面上说的「下个回合」。
// 每张写了行为的卡一段检查，按文本钉数值、目标和触发时机；末尾是冒烟局：双方的牌表由这一批能打出的牌加填充牌组成。
// 一段里有一条检查不成立，这一段就地停住，记下说明，其余各段照跑；最后一起报出来。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueRogueProof
{
    private const string Coin = "GAME_005";
    private const int RogueHero = 930;   // HERO_03

    // 写了行为的卡和它们带进场的衍生。
    private static readonly string[] Behaved = {
        "RLK_567", "TSC_916", "DED_004", "DEEP_014", "DMF_515", "RLK_573", "ETC_076", "ETC_076t", "TOY_510", "TOY_519",
        "DMF_519", "VAC_460", "TTN_922", "REV_939", "RLK_217", "SW_405", "WC_017", "SW_412", "SCH_305",
        "TTN_726", "TID_078", "BAR_317", "MAW_020", "VAC_330", "VAC_334", "WC_016" };
    private static readonly string[] Fillers = { "EX1_556", "EX1_096", "CS2_146", "CS2_179", "CS2_121" };

    private static readonly List<string> Failures = new();

    [GroupProof("league-rogue")]
    internal static void Run()
    {
        Scenario("registry", Registry);
        Scenario("RLK_567", ShadowOfDemise);
        Scenario("TSC_916", GoneFishin);
        Scenario("DED_004", BlackwaterCutlass);
        Scenario("DEEP_014", QuickPick);
        Scenario("DMF_515", Swindle);
        Scenario("RLK_573", GhostlyStrike);
        Scenario("ETC_076", Breakdance);
        Scenario("TOY_510", DigForTreasure);
        Scenario("TOY_519", EverythingMustGo);
        Scenario("DMF_519", PrizePlunderer);
        Scenario("VAC_460", OhManager);
        Scenario("TTN_922", GearShift);
        Scenario("REV_939", SerratedBoneSpike);
        Scenario("TTN_726", TarSlick);
        Scenario("TID_078", Shattershambler);
        Scenario("RLK_217", ScourgeIllusionist);
        Scenario("SW_405", SketchyInformation);
        Scenario("WC_017", SavoryDeviateDelight);
        Scenario("SW_412", SI7Extortion);
        Scenario("SCH_305", SecretPassage);
        Scenario("BAR_317", FieldContact);
        Scenario("MAW_020", ScribblingStenographer);
        Scenario("VAC_330", MetalDetector);
        Scenario("VAC_334", KnickknackShack);
        Scenario("WC_016", ShroudOfConcealment);
        Smoke();
        Proof.Check(Failures.Count == 0, string.Join(" || ", Failures));
        Console.WriteLine("PASS league rogue: 25 Rogue card scenarios, including Tar Slick's stacking damage multiplier"
            + " for both sides' minions until turn cleanup and Blackwater Cutlass discounting a hand spell after its trade;"
            + " Gone Fishin' dredges then draws on Combo,"
            + " the Combo spells replace their normal task, Quick Pick draws after the hero attacks, Breakdance summons a Dancer with"
            + " the returned stats, Everything Must Go and Scribbling Stenographer cost less per card drawn or played this turn,"
            + " Prize Plunderer deals 1 per other card played, Serrated Bone Spike makes the next card cost 2 less only when the minion dies,"
            + " Shattershambler's next Deathrattle minion costs 1 less and dies right after it is played,"
            + " Secret Passage hides the hand for the rest of the cast turn, gives four non-drawn deck cards and swaps back"
            + " at the turn's end keeping drawn extras, Field Contact draws after a Battlecry or Combo card,"
            + " Knickknack Shack reopens when the drawn card is played, Shroud of Concealment gives the played drawn minion Stealth"
            + " until the end of its controller's next turn; mirror and mixed smoke games finish with the invariants holding and every card played");
    }

    private static void Scenario(string name, Action body)
    {
        try { body(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // 断言抛的是裸 Exception；别的异常是跑出来的，带上出事的那几帧，好找。
            bool assertion = error.GetType() == typeof(Exception);
            Failures.Add(name + ": " + error.Message + (assertion ? "" : " @ " + Where(error)));
        }
    }

    private static string Where(Exception error) => string.Join(" <- ", (error.StackTrace ?? "").Split('\n')
        .Select(line => line.Trim()).Where(line => line.StartsWith("at ", StringComparison.Ordinal))
        .Select(line => line.Length > 120 ? line.Substring(0, 120) : line).Take(6));

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // ---------------------------------------------------------------- 帮助函数

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 双方 30 张 CS2_179 的牌表，开局发完一号玩家手里 4 张、牌库 26 张；手牌另行指定。
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Copies("CS2_179", 30), Copies("CS2_179", 30));

    // 牌库只剩给的那几张（自下往上，最后给的在最上面）：原来的牌挪到搁置区。
    private static void SetDeck(Controller player, params string[] idsBottomUp)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        foreach (var id in idsBottomUp)
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 把 ids 放到牌库最底下，自下往上是 ids[0]、ids[1]……（都插在下标 0 处，所以倒着插）。
    private static void PutAtBottom(Controller player, params string[] idsBottomUp)
    {
        for (int i = idsBottomUp.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsBottomUp[i]),
                new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone, zonePos: 0);
    }

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力和 LeagueCardsProof.Play 一样先顶满。
    private static void Play(Game game, Controller player, string id, int target = -1)
    {
        var source = player.HandZone.First(c => c.Card.Id == id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    // 激活一个地标，法力先顶满（激活有花费，照打出的做法）。
    private static void Activate(Controller player, BoardObject location)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        Check(player.Game.Process(new ActivateLocationTask(player, location)), "activating the location is accepted");
    }

    // 回答挂起的选择。挂起的决定有两种：一般选择（Options() 里的 ChooseTask，Process 就答得了）和挂起的法术决定
    // （探底的 DecisionSpellTask 这种：HasSuspendedEffect 时 Process 一律拒绝），后者照模拟器 Runner.Act 的做法
    // 用 GetPendingDecisions()/TryAnswer 答。
    private static void Answer(Controller player, IPlayable chosen)
    {
        if (player.Game.Resolution.HasSuspendedEffect)
        {
            var pending = player.Game.GetPendingDecisions().Single(d => d.ControllerId == player.Id);
            Check(player.Game.TryAnswer(new DecisionAnswer(pending.Id, player.Id, new[] { chosen.Id }), out var error),
                "answering the suspended decision through TryAnswer is accepted: " + error);
            return;
        }
        var task = player.Options().OfType<ChooseTask>().SingleOrDefault(t => t.Choices[0] == chosen.Id);
        Check(task != null, "the offered choice shows as a ChooseTask in Options()");
        Check(player.Game.Process(task), "answering through ChooseTask is accepted");
    }

    private static void EndTurn(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), player == game.Player1 ? "player 1 ends the turn" : "player 2 ends the turn");

    private static void HeroAttack(Game game, Controller player, ICharacter target) =>
        Check(game.Process(HeroAttackTask.Any(player, target)), "the hero attacks");

    private static bool PirateOrStealth(Card card) => card.Type == CardType.MINION
        && (card.IsRace(Race.PIRATE) || card[GameTag.STEALTH] == 1);

    // ---------------------------------------------------------------- 登记

    private static void Registry()
    {
        foreach (string id in Behaved)
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        // 带进场的衍生和纯附魔：有定义，行为也配上了。
        foreach (string id in new[] { "ETC_076t", "WC_016e", "WC_016e2", "REV_939e", "TID_078e", "TTN_726e" })
            Check(Cards.FromId(id) != null && Cards.FromId(id).Implemented, id + " has a definition and a behaviour");
    }

    // ---------------------------------------------------------------- 各张卡

    // 殒命暗影：打出随从不变；每施放一个法术就变成那个法术的复制（实体不变），复制可以施放，下一次施放照样再变；
    // 对手施放法术不触发。
    private static void ShadowOfDemise()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "RLK_567", "CS2_168", "CS2_029", "CS2_024");
        int demise = InHand(player, "RLK_567").Id;
        Play(game, player, "CS2_168");
        Check(HandIds(player).SequenceEqual(new[] { "RLK_567", "CS2_029", "CS2_024" }), "playing a minion leaves RLK_567 itself");
        Play(game, player, "CS2_029", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 24, $"the cast spell resolves first: CS2_029 deals 6, hero at {game.Player2.Hero.Health}");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_029", "CS2_024" }), "after you cast a spell RLK_567 is a copy of it");
        Check(player.HandZone[0].Id == demise && player.HandZone[0].Card.Id == "CS2_029", "the copy is the same entity with the spell's card");
        Play(game, player, "CS2_024", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 21, $"casting another spell resolves it: 24 - 3, hero at {game.Player2.Hero.Health}");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_024" }) && player.HandZone[0].Id == demise,
            "the copy turns into the last spell cast: CS2_024, the same entity");
        Play(game, player, "CS2_024", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 18 && player.HandZone.IsEmpty, "the copy is a castable CS2_024: 21 - 3, then the hand is empty");

        game = NewGame();
        player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.SetHand(game, player, "RLK_567");
        LeagueCardsProof.SetHand(game, opponent, "CS2_029");
        EndTurn(game, player);
        Play(game, opponent, "CS2_029", player.Hero.Id);
        Check(player.Hero.Health == 24 && HandIds(player).SequenceEqual(new[] { "RLK_567" }),
            "a spell the opponent casts does not change RLK_567 in your hand");
    }

    // 垂钓时光：探底看牌库底三张，选一张放到牌库顶，牌库张数不变；没连击不抽牌；连击时选完抽一张（就是放在顶上的那张）。
    private static void GoneFishin()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TSC_916");
        PutAtBottom(player, "CS2_168", "CS2_120", "CS2_121");
        var bottom = player.DeckZone.Take(3).ToArray();
        Check(bottom.Select(p => p.Card.Id).SequenceEqual(new[] { "CS2_168", "CS2_120", "CS2_121" }),
            "from the bottom up the deck ends with CS2_168, CS2_120, CS2_121");
        int deck = player.DeckZone.Count;
        Play(game, player, "TSC_916");
        var offered = Offers(game, player);
        Check(offered.Select(o => o.Id).SequenceEqual(bottom.Select(p => p.Id)),
            "Dredge offers the bottom three cards as they are: " + string.Join(",", offered.Select(o => o.Card.Id + "@" + o.Id)));
        Answer(player, offered[1]);
        Check(player.HandZone.IsEmpty, "without Combo no card is drawn");
        Check(player.DeckZone.Count == deck && player.DeckZone.TopCard.Id == bottom[1].Id, "the chosen card is put on top of the deck");
        Check(player.DeckZone[0].Id == bottom[0].Id && player.DeckZone[1].Id == bottom[2].Id, "the other two stay at the bottom in order");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Coin, "TSC_916");
        PutAtBottom(player, "CS2_168", "CS2_120", "CS2_121");
        bottom = player.DeckZone.Take(3).ToArray();
        deck = player.DeckZone.Count;
        Play(game, player, Coin);
        Play(game, player, "TSC_916");
        offered = Offers(game, player);
        Check(offered.Length == 3 && offered.Select(o => o.Id).SequenceEqual(bottom.Select(p => p.Id)),
            "with Combo active the Dredge still offers the bottom three cards as they are: "
            + string.Join(",", offered.Select(o => o.Card.Id + "@" + o.Id)) + " vs "
            + string.Join(",", bottom.Select(p => p.Card.Id + "@" + p.Id)));
        Answer(player, offered[2]);
        Check(player.HandZone.Count == 1 && player.HandZone[0].Id == bottom[2].Id,
            "Combo: after the Dredge a card is drawn, the chosen one from the top");
        Check(player.DeckZone.Count == deck - 1, $"the deck lost only the drawn card: {player.DeckZone.Count} left, was {deck}");

        // 牌库不到三张：有几张给几个选项。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TSC_916");
        SetDeck(player, "CS2_120", "CS2_168");
        Play(game, player, "TSC_916");
        offered = Offers(game, player);
        Check(offered.Select(o => o.Card.Id).SequenceEqual(new[] { "CS2_120", "CS2_168" }), "with two cards in the deck Dredge offers those two");
        Answer(player, offered[0]);
        Check(player.DeckZone.Count == 2 && player.DeckZone.TopCard.Card.Id == "CS2_120" && player.DeckZone[0].Card.Id == "CS2_168"
            && player.HandZone.IsEmpty, "the chosen one is put on top, the other stays at the bottom and nothing is drawn");
    }

    // 挂起的探底选择里的三个选项实体（照 LeagueViscidusProof 的做法，选项是选择用的实体，各自绑着牌库里对应位置的那张）。
    private static IPlayable[] Offers(Game game, Controller player)
    {
        Check(player.Choice != null, "a choice is pending");
        return player.Choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
    }

    // 黑水弯刀：1 费 2/2，可交易；交易后洗进牌库并抽一张，手牌里的一张法术减 1 费
    // （手里唯一的法术是火球术，抽上来的 CS2_179 是 Frozen Wind Fang 随从，减费落不到它头上）。
    private static void BlackwaterCutlass()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DED_004", "CS2_029");
        var cutlass = InHand(player, "DED_004");
        Check(cutlass.Card[GameTag.TRADEABLE] == 1 && cutlass.Cost == 1 && cutlass.Card.ATK == 2 && cutlass.Card.Health == 2,
            "DED_004 is a tradeable 1-cost 2/2 weapon");
        int deck = player.DeckZone.Count;
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var trade = player.Options().OfType<TradeCardTask>().SingleOrDefault(t => t.Source.Id == cutlass.Id);
        Check(trade != null, "trading DED_004 is a legal action");
        Check(game.Process(trade), "trading DED_004 is accepted");
        Check(cutlass.Zone.Type == Zone.DECK && player.DeckZone.Count == deck, "the traded weapon is shuffled into the deck and a card is drawn");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_029", "CS2_179" }), $"trading leaves the other card and the drawn one: [{string.Join(",", HandIds(player))}]");
        Check(player.UsedMana == 1, $"trading costs 1 mana: {player.UsedMana} used");
        Check(InHand(player, "CS2_029").Cost == 3 && InHand(player, "CS2_179").Cost == 4,
            $"the after-trade discount took 1 off the only hand spell (it printed 4) and left the minion at 4: "
            + $"{InHand(player, "CS2_029").Cost} and {InHand(player, "CS2_179").Cost}");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DED_004");
        Play(game, player, "DED_004");
        Check(player.Hero.Weapon?.Card.Id == "DED_004" && player.Hero.Weapon.AttackDamage == 2 && player.Hero.Weapon.Durability == 2,
            "played, DED_004 is an equipped 2/2 weapon");
    }

    // 疾速矿锄：装备后英雄每次攻击之后抽一张（换过回合也一样）；武器被换掉之后英雄攻击不再抽。
    private static void QuickPick()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DEEP_014");
        int deck = player.DeckZone.Count;
        Play(game, player, "DEEP_014");
        var pick = player.Hero.Weapon;
        Check(pick?.Card.Id == "DEEP_014" && pick.AttackDamage == 1 && pick.Durability == 2, "DEEP_014 is an equipped 1/2 weapon");
        HeroAttack(game, player, game.Player2.Hero);
        Check(game.Player2.Hero.Health == 29 && pick.Durability == 1, $"the hero hits for 1 and the weapon loses a durability: hero at {game.Player2.Hero.Health}");
        Check(player.HandZone.Count == 1 && player.DeckZone.Count == deck - 1, "after your hero attacks, draw a card");
        EndTurn(game, player);
        EndTurn(game, game.Player2);
        Check(player.HandZone.Count == 2, "the next turn of its controller starts with a draw");
        HeroAttack(game, player, game.Player2.Hero);
        Check(game.Player2.Hero.Health == 28 && player.Hero.Weapon == null, $"the last charge is spent and the weapon breaks: hero at {game.Player2.Hero.Health}");
        Check(player.HandZone.Count == 3 && player.DeckZone.Count == deck - 3, "after your hero attacks, draw a card, again");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DEEP_014", "DED_004");
        Play(game, player, "DEEP_014");
        Play(game, player, "DED_004");
        Check(player.Hero.Weapon.Card.Id == "DED_004", "the second weapon replaces DEEP_014");
        HeroAttack(game, player, game.Player2.Hero);
        Check(player.HandZone.IsEmpty, "once DEEP_014 is replaced, a hero attack draws nothing");
    }

    // 行骗：抽一张法术；连击再抽一张随从。牌库里没有那一类牌就什么都不抽，也不吃疲劳。
    private static void Swindle()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DMF_515");
        SetDeck(player, "CS2_168", "CS2_029", "CS2_168", "CS2_168");
        Play(game, player, "DMF_515");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_029" }) && player.DeckZone.Count == 3,
            $"without Combo Swindle draws the one spell of the deck: [{string.Join(",", HandIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Coin, "DMF_515");
        SetDeck(player, "CS2_168", "CS2_029", "CS2_168", "CS2_168");
        Play(game, player, Coin);
        Play(game, player, "DMF_515");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_029", "CS2_168" }) && player.DeckZone.Count == 2,
            $"Combo: Swindle draws the spell, then a minion: [{string.Join(",", HandIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DMF_515");
        SetDeck(player, "CS2_168", "CS2_168");
        Play(game, player, "DMF_515");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Health == 30,
            "no spell in the deck: nothing is drawn and fatigue is not dealt");
    }

    // 鬼魅攻击：造成 1 点（吃法术强度）；没连击不抽牌；连击再抽一张。
    private static void GhostlyStrike()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = LeagueCardsProof.Summon(game.Player2, "CS2_179");      // 3/5
        LeagueCardsProof.SetHand(game, player, "RLK_573");
        int deck = player.DeckZone.Count;
        Play(game, player, "RLK_573", enemy.Id);
        Check(enemy.Health == 4 && player.HandZone.IsEmpty && player.DeckZone.Count == deck,
            $"without Combo RLK_573 deals 1 and draws nothing: minion at {enemy.Health} health");

        game = NewGame();
        player = game.Player1;
        enemy = LeagueCardsProof.Summon(game.Player2, "CS2_179");
        LeagueCardsProof.SetHand(game, player, Coin, "RLK_573");
        deck = player.DeckZone.Count;
        Play(game, player, Coin);
        Play(game, player, "RLK_573", enemy.Id);
        Check(enemy.Health == 4 && player.HandZone.Count == 1 && player.DeckZone.Count == deck - 1,
            $"Combo: RLK_573 still deals 1 and then draws a card: minion at {enemy.Health} health");

        game = NewGame();
        player = game.Player1;
        enemy = LeagueCardsProof.Summon(game.Player2, "CS2_179");
        LeagueCardsProof.Summon(game, "CS2_142");                           // 法术伤害 +1
        LeagueCardsProof.SetHand(game, player, "RLK_573");
        Play(game, player, "RLK_573", enemy.Id);
        Check(enemy.Health == 3, $"the $1 damage takes Spell Damage: 1 + 1, minion at {enemy.Health} health");
    }

    // 街舞起跳：只能对友方随从用；它回到手牌（同一个实体），召唤的舞者是 3/5、带突袭。
    private static void Breakdance()
    {
        var game = NewGame();
        var player = game.Player1;
        var mine = LeagueCardsProof.Summon(game, "CS2_179");               // 3/5
        var theirs = LeagueCardsProof.Summon(game.Player2, "CS2_179");
        LeagueCardsProof.SetHand(game, player, "ETC_076");
        var spell = InHand(player, "ETC_076");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id && t.Target?.Id == theirs.Id),
            "an enemy minion is not a legal target");
        Play(game, player, "ETC_076", mine.Id);
        Check(mine.Zone.Type == Zone.HAND && HandIds(player).SequenceEqual(new[] { "CS2_179" }) && player.HandZone[0].Id == mine.Id,
            "the friendly minion returns to the hand as the same entity");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == "ETC_076t", "one Dancer is summoned");
        var dancer = player.BoardZone[0];
        Check(dancer.AttackDamage == 3 && dancer.Health == 5 && dancer.IsRush, $"the Dancer has the returned minion's stats and Rush: {dancer.AttackDamage}/{dancer.Health}");
    }

    // 挖掘宝藏：抽一张随从；是海盗就给一张幸运币，不是就不给；牌库里没有随从时什么都不发生。
    private static void DigForTreasure()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_510");
        SetDeck(player, "CS2_146", "CS2_146", "CS2_146");                   // 南海船工，海盗
        Play(game, player, "TOY_510");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_146", Coin }) && player.DeckZone.Count == 2,
            $"drawing a Pirate gets a Coin: [{string.Join(",", HandIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_510");
        SetDeck(player, "CS2_168", "CS2_168", "CS2_168");
        Play(game, player, "TOY_510");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_168" }), "drawing a minion that is not a Pirate gets no Coin");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_510");
        SetDeck(player, "CS2_029", "CS2_029");
        Play(game, player, "TOY_510");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Health == 30,
            "no minion in the deck: nothing is drawn and fatigue is not dealt");
    }

    // 一件不留：本回合每抽一张牌费用减 1（回合开始的抽牌也算），打出去付的是减过的费用；召唤两个 4 费随从；下个回合重新算。
    private static void EverythingMustGo()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_519", "CS2_023");       // CS2_023：抽两张牌
        var card = InHand(player, "TOY_519");
        Check(card.Card.Cost == 8 && player.NumCardsDrawnThisTurn == 1, "TOY_519 is printed at 8 and one card was drawn this turn");
        Check(card.Cost == 7, $"after the turn's first draw it costs 7: {card.Cost}");
        Play(game, player, "CS2_023");
        Check(player.NumCardsDrawnThisTurn == 3 && card.Cost == 5, $"after three draws this turn it costs 8 - 3: {card.Cost}");
        int board = player.BoardZone.Count;
        Play(game, player, "TOY_519");
        Check(player.UsedMana == 5, $"the reduced cost is what is paid: {player.UsedMana} mana");
        var summoned = player.BoardZone.ToArray();
        Check(summoned.Length == board + 2 && summoned.All(m => m.Card.Cost == 4),
            $"two minions are summoned and both cost 4: [{string.Join(",", summoned.Select(m => m.Card.Id + "(" + m.Card.Cost + ")"))}]");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_179", "CS2_179" }), "the hand holds the two cards that were drawn");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TOY_519", "CS2_023");
        card = InHand(player, "TOY_519");
        Play(game, player, "CS2_023");
        Check(card.Cost == 5, $"three draws this turn: it costs 5, {card.Cost}");
        EndTurn(game, player);
        EndTurn(game, game.Player2);
        Check(card.Cost == 7 && player.NumCardsDrawnThisTurn == 1, $"a new turn counts its own draws only: 8 - 1, {card.Cost}");
    }

    // 奖品掠夺者：没连击时不用目标，就是普通随从；连击时本回合每用过一张其他牌就打 1 点；目标死了就停。
    private static void PrizePlunderer()
    {
        var game = NewGame();
        var player = game.Player1;
        var enemy = LeagueCardsProof.Summon(game.Player2, "CS2_179");      // 3/5
        LeagueCardsProof.SetHand(game, player, "DMF_519");
        var plunderer = InHand(player, "DMF_519");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == plunderer.Id && t.Target != null),
            "without Combo no target is asked for");
        Play(game, player, "DMF_519");
        Check(player.BoardZone.Any(m => m.Id == plunderer.Id) && enemy.Health == 5, "without Combo it is a plain minion and deals no damage");

        game = NewGame();
        player = game.Player1;
        enemy = LeagueCardsProof.Summon(game.Player2, "CS2_179");
        LeagueCardsProof.SetHand(game, player, Coin, Coin, "DMF_519");
        Play(game, player, Coin);
        Play(game, player, Coin);
        Play(game, player, "DMF_519", enemy.Id);
        Check(enemy.Health == 3, $"Combo with two other cards played: 1 damage each, minion at {enemy.Health} of 5 health");

        game = NewGame();
        player = game.Player1;
        var frail = LeagueCardsProof.Summon(game.Player2, "CS2_168");      // 2/1
        LeagueCardsProof.SetHand(game, player, Coin, Coin, Coin, "DMF_519");
        Play(game, player, Coin);
        Play(game, player, Coin);
        Play(game, player, Coin);
        Play(game, player, "DMF_519", frail.Id);
        Check(frail.Zone.Type == Zone.GRAVEYARD && game.State == State.RUNNING, "Combo with three other cards played kills a 2/1 minion outright");
    }

    // 把经理叫来！：造成 2 点；连击再给一张幸运币。
    private static void OhManager()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_460");
        Play(game, player, "VAC_460", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 28 && player.HandZone.IsEmpty, "without Combo VAC_460 deals 2 and gives nothing");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Coin, "VAC_460");
        Play(game, player, Coin);
        Play(game, player, "VAC_460", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 28, "Combo: VAC_460 still deals 2");
        Check(HandIds(player).SequenceEqual(new[] { Coin }), $"Combo: VAC_460 gives a Coin: [{string.Join(",", HandIds(player))}]");
    }

    // 换挡漂移：手里最左边的两张洗回牌库，然后抽三张。洗进去的两张落在随机位置，抽三张时可能又抽回手里，
    // 所以断言的是：第三张还在手里、手牌四张、牌库净少一张、那两张不是在牌库里就是回到了手里，一张不多一张不少。
    private static void GearShift()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_120", "CS2_121", "CS2_168", "TTN_922");
        int deck = player.DeckZone.Count;
        var left = player.HandZone[0];
        var next = player.HandZone[1];
        var kept = player.HandZone[2];
        Play(game, player, "TTN_922");
        string where = $"left {left.Card.Id}@{left.Zone?.Type}, next {next.Card.Id}@{next.Zone?.Type}, hand [{string.Join(",", HandIds(player))}]";
        Check(new[] { left, next }.All(p => p.Zone?.Type == Zone.DECK || p.Zone?.Type == Zone.HAND) && kept.Zone.Type == Zone.HAND,
            "the two left-most cards leave the hand for the deck and the third one stays: " + where);
        Check(player.DeckZone.Count == deck + 2 - 3, $"two cards join the deck and three leave it: {player.DeckZone.Count}, was {deck}");
        Check(player.HandZone.Count == 4 && player.HandZone[0].Id == kept.Id, "the hand holds the third card and three drawn ones: " + where);
        foreach (var moved in new[] { left, next })
            Check(player.HandZone.Count(c => c.Id == moved.Id) + player.DeckZone.Count(c => c.Id == moved.Id) == 1,
                $"{moved.Card.Id} is exactly once in hand or deck: " + where);
        Check(player.HandZone.Where(c => c.Id != kept.Id).All(c => new[] { left.Id, next.Id }.Contains(c.Id) || c.Card.Id == "CS2_179"),
            "the three drawn cards come from the deck: " + where);

        // 手里不到两张：有的都洗回去，照样抽三张。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "CS2_120", "TTN_922");
        deck = player.DeckZone.Count;
        var only = player.HandZone[0];
        Play(game, player, "TTN_922");
        Check(player.HandZone.Count == 3 && player.DeckZone.Count == deck + 1 - 3
            && player.HandZone.Count(c => c.Id == only.Id) + player.DeckZone.Count(c => c.Id == only.Id) == 1,
            $"with one other card in hand it is shuffled in and three are drawn: [{string.Join(",", HandIds(player))}]");
    }

    // 锯齿骨刺：对一个随从造成 3 点；随从因此死亡时本回合下一张牌减（2）（最低 0），打出下一张牌之后其余的牌恢复原价；
    // 目标没死（还站着，或者圣盾挡住了）就不减；这个回合没用掉，下个回合失效。
    private static void SerratedBoneSpike()
    {
        var game = NewGame();
        var player = game.Player1;
        var frail = LeagueCardsProof.Summon(game.Player2, "CS2_168");      // 2/1
        var hero = game.Player2.Hero;
        LeagueCardsProof.SetHand(game, player, "REV_939", "CS2_029", "CS2_024");   // 4 费的火球术、2 费的寒冰箭
        var fireball = InHand(player, "CS2_029");
        var frostbolt = InHand(player, "CS2_024");
        var spell = InHand(player, "REV_939");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == spell.Id && t.Target?.Id == hero.Id),
            "a hero is not a legal target");
        Check(fireball.Cost == 4 && frostbolt.Cost == 2, "before the kill the hand is at its printed costs: Fireball 4, Frostbolt 2");
        Play(game, player, "REV_939", frail.Id);
        Check(frail.Zone.Type == Zone.GRAVEYARD, "3 damage kills a 2/1 minion");
        Check(fireball.Cost == 2 && frostbolt.Cost == 0,
            $"the minion died: this turn's next card costs 2 less, never below 0: Fireball {fireball.Cost}, Frostbolt {frostbolt.Cost}");
        Play(game, player, "CS2_029", hero.Id);
        Check(player.UsedMana == 2 && game.Player2.Hero.Health == 24, "the next card is played for 2 less: Fireball for 2 mana, 30 - 6 health");
        Check(frostbolt.Cost == 2, $"after it the rest of the hand is back to normal: Frostbolt {frostbolt.Cost}");
        Play(game, player, "CS2_024", hero.Id);
        Check(player.UsedMana == 2, "the card after that is paid in full: Frostbolt for 2 mana");

        // 目标没死：不减。
        game = NewGame();
        player = game.Player1;
        var sturdy = LeagueCardsProof.Summon(game.Player2, "CS2_179");     // 3/5
        LeagueCardsProof.SetHand(game, player, "REV_939", "CS2_029");
        fireball = InHand(player, "CS2_029");
        Play(game, player, "REV_939", sturdy.Id);
        Check(sturdy.Health == 2 && sturdy.Zone.Type == Zone.PLAY && fireball.Cost == 4,
            $"3 damage leaves a 3/5 minion alive at {sturdy.Health} health, so nothing costs less: Fireball {fireball.Cost}");

        // 圣盾挡住了：没死，不减。
        game = NewGame();
        player = game.Player1;
        var shielded = LeagueCardsProof.Summon(game.Player2, "CS2_168");
        shielded.HasDivineShield = true;
        LeagueCardsProof.SetHand(game, player, "REV_939", "CS2_029");
        fireball = InHand(player, "CS2_029");
        Play(game, player, "REV_939", shielded.Id);
        Check(shielded.Zone.Type == Zone.PLAY && shielded.Health == 1 && !shielded.HasDivineShield && fireball.Cost == 4,
            $"Divine Shield stops the damage, the minion lives and nothing costs less: minion at {shielded.Health}, Fireball {fireball.Cost}");

        // 这个回合没用掉：下个回合失效。
        game = NewGame();
        player = game.Player1;
        frail = LeagueCardsProof.Summon(game.Player2, "CS2_168");
        LeagueCardsProof.SetHand(game, player, "REV_939", "CS2_029");
        fireball = InHand(player, "CS2_029");
        Play(game, player, "REV_939", frail.Id);
        Check(fireball.Cost == 2, "the discount is on: Fireball 4 - 2");
        EndTurn(game, player);
        EndTurn(game, game.Player2);
        Check(fireball.Cost == 4, $"unused, it ends with the turn: Fireball {fireball.Cost}");
    }

    // 焦油飞溅：每次施放都叠加本回合的随从受伤倍率，双方的法术和战斗伤害均受影响，英雄伤害照常。
    // 单卡 proof 另验同回合新入场随从、沉默和克隆隔离。
    private static void TarSlick()
    {
        var game = NewGame();
        var player = game.Player1;
        var wounded = LeagueCardsProof.Summon(game.Player2, "CS2_179");    // 3/5
        var foe = LeagueCardsProof.Summon(game.Player2, "CS2_179");        // 3/5
        var mine = LeagueCardsProof.Summon(game, "CS2_179");               // 3/5
        LeagueCardsProof.SetHand(game, player, "TTN_726", "TTN_726", "RLK_573", "CS2_024", "CS2_024");
        EndTurn(game, player);
        EndTurn(game, game.Player2);                                       // 过到自己的下个回合：mine 不再有召唤失调，能攻击
        Play(game, player, "TTN_726", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 29, "against a hero the spell deals its 1: heroes are not doubled");
        Play(game, player, "TTN_726", wounded.Id);
        Check(wounded.Health == 1 && wounded.Damage == 4,
            $"both casts double the second spell's own hit: 1 -> 4, minion at {wounded.Health} of 5");
        Play(game, player, "RLK_573", foe.Id);
        Check(foe.Health == 1 && foe.Zone.Type == Zone.PLAY, $"another spell's 1 damage doubles once per cast: minion at {foe.Health} of 5");
        Play(game, player, "CS2_024", wounded.Id);
        Check(wounded.Zone.Type == Zone.GRAVEYARD, "two casts multiply 3 damage to 12: the minion with 1 health left dies");
        Check(game.Process(MinionAttackTask.Any(player, mine, foe)), "the 3/5 attacks the minion that has 1 health left");
        Check(mine.Zone.Type == Zone.GRAVEYARD && foe.Zone.Type == Zone.GRAVEYARD,
            $"combat counts too, on both sides: both minions die ({mine.Health} and {foe.Health} left)");
        Check(game.Player2.Hero.Health == 29, "the hero lost nothing else");

        EndTurn(game, player);
        EndTurn(game, game.Player2);
        var fresh = LeagueCardsProof.Summon(game.Player2, "CS2_179");
        Play(game, player, "CS2_024", fresh.Id);
        Check(fresh.Health == 2 && fresh.Zone.Type == Zone.PLAY,
            $"next turn damage is back to normal: 3 damage leaves the 3/5 minion at {fresh.Health}");
    }

    // 碎冰蹒跚者：战吼之后手里带亡语的随从各减（1），不带亡语的不减；下一个打出的亡语随从付减过的费用，战吼之后立即死亡（亡语触发），
    // 之后手里的亡语随从恢复原价、再打出的不死；对手打出的亡语随从不算；没用掉就留到下个回合。
    private static void Shattershambler()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TID_078", "EX1_096", "EX1_556", "CS2_168");
        var hoarder = InHand(player, "EX1_096");      // 亡语抽一张牌
        var crusader = InHand(player, "EX1_556");     // 圣盾，亡语召唤一个 2/1
        var plain = InHand(player, "CS2_168");        // 没有亡语
        Check(hoarder.Cost == hoarder.Card.Cost && crusader.Cost == crusader.Card.Cost,
            "before the Battlecry both Deathrattle minions are at their printed costs");
        Play(game, player, "TID_078");
        Check(player.BoardZone.Any(m => m.Card.Id == "TID_078"), "TID_078 is on the board");
        Check(hoarder.Cost == hoarder.Card.Cost - 1 && crusader.Cost == crusader.Card.Cost - 1 && plain.Cost == plain.Card.Cost,
            $"Deathrattle minions in hand cost 1 less, a minion without Deathrattle does not: {hoarder.Cost}, {crusader.Cost}, {plain.Cost}");
        int deck = player.DeckZone.Count;
        Play(game, player, "EX1_096");
        Check(player.UsedMana == hoarder.Card.Cost - 1, "the next Deathrattle minion is played for 1 less");
        Check(hoarder.Zone.Type == Zone.GRAVEYARD && player.BoardZone.All(m => m.Id != hoarder.Id), "it dies right after it is played");
        Check(player.DeckZone.Count == deck - 1 && player.HandZone.Count == 3
            && player.HandZone.Count(c => c.Id == crusader.Id || c.Id == plain.Id) == 2,
            "dying there triggers its Deathrattle: one card is drawn, the other two stay");
        Check(crusader.Cost == crusader.Card.Cost && plain.Cost == plain.Card.Cost,
            $"after it the rest of the hand is back to normal: {crusader.Cost}, {plain.Cost}");
        Play(game, player, "EX1_556");
        Check(player.UsedMana == crusader.Card.Cost && player.BoardZone.Any(m => m.Id == crusader.Id),
            "a Deathrattle minion played afterwards is paid in full and stays on the board");

        // 对手打出的亡语随从不算；没用掉就留到下个回合。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "TID_078", "EX1_096");
        hoarder = InHand(player, "EX1_096");
        Play(game, player, "TID_078");
        EndTurn(game, player);
        LeagueCardsProof.SetHand(game, game.Player2, "EX1_096");
        var theirs = InHand(game.Player2, "EX1_096");
        Play(game, game.Player2, "EX1_096");
        Check(game.Player2.BoardZone.Any(m => m.Id == theirs.Id) && hoarder.Cost == hoarder.Card.Cost - 1,
            "a Deathrattle minion the opponent plays neither dies nor uses the effect up");
        EndTurn(game, game.Player2);
        Check(hoarder.Cost == hoarder.Card.Cost - 1, "unused, the effect is still there on your next turn");
        Play(game, player, "EX1_096");
        Check(hoarder.Zone.Type == Zone.GRAVEYARD && player.UsedMana == hoarder.Card.Cost - 1,
            "the Deathrattle minion played next turn costs 1 less and dies");
    }

    // 天灾幻术师：亡语把牌库里另一张亡语随从的复制放进手牌，4/4、费用减 4；牌库里那张不动；没有别的亡语随从就什么都不给。
    private static void ScourgeIllusionist()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "RLK_217");
        SetDeck(player, "EX1_016", "RLK_217", "CS2_168");                  // 只有 EX1_016 是别的亡语随从，6 费
        var donor = player.DeckZone.First(c => c.Card.Id == "EX1_016");
        Play(game, player, "RLK_217");
        var illusionist = player.BoardZone.Single(m => m.Card.Id == "RLK_217");
        illusionist.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(illusionist.Zone.Type == Zone.GRAVEYARD, "the Illusionist dies");
        Check(HandIds(player).SequenceEqual(new[] { "EX1_016" }) && player.HandZone[0].Id != donor.Id,
            "its Deathrattle adds a copy of the other Deathrattle minion of the deck");
        Check(player.HandZone[0].Cost == 2 && player.HandZone[0].Card.Cost == 6,
            $"the copy costs 4 less: {player.HandZone[0].Cost}, printed {player.HandZone[0].Card.Cost}");
        Check(player.DeckZone.Count == 3 && player.DeckZone.Contains(donor), "the minion in the deck stays there");
        Play(game, player, "EX1_016");
        var copy = player.BoardZone.Single(m => m.Card.Id == "EX1_016");
        Check(copy.AttackDamage == 4 && copy.Health == 4, $"the copy is a 4/4: {copy.AttackDamage}/{copy.Health}");

        // 真局形态（1225-01 第 24 步）：供体是 6 费的化装狂欢者 REV_015，亡语复制 2 费进手；
        // 减费是持久的（不是 one-turn），下一回合打出去只付 2 费。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "RLK_217");
        SetDeck(player, "REV_015", "RLK_217", "CS2_168");
        Play(game, player, "RLK_217");
        player.BoardZone.Single(m => m.Card.Id == "RLK_217").Destroy();
        game.DeathProcessingAndAuraUpdate();
        var reveler = player.HandZone.Single(c => c.Card.Id == "REV_015");
        Check(reveler.Cost == 2 && reveler.Card.Cost == 6,
            $"the Masked Reveler copy costs 4 off its printed 6 (the record's mana 5 -> 3): {reveler.Cost}");
        EndTurn(game, player);
        EndTurn(game, game.Player2);
        Check(reveler.Cost == 2, "the reduction is not one-turn only: still 2 on the next turn");
        Play(game, player, "REV_015");
        Check(player.UsedMana == 2 && player.BoardZone.Any(m => m.Card.Id == "REV_015"),
            $"playing the copy pays 2, not the printed 6: {player.UsedMana} used");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "RLK_217");
        SetDeck(player, "RLK_217", "CS2_168");                             // 另一张天灾幻术师不算“另一个亡语随从”
        Play(game, player, "RLK_217");
        player.BoardZone.Single(m => m.Card.Id == "RLK_217").Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2, "no other Deathrattle minion in the deck: the Deathrattle gives nothing");
    }

    // 简略情报：抽一张 4 费及以下的亡语牌（5 费的不算），在手里触发它的亡语；没有符合条件的牌就什么都不做。
    private static void SketchyInformation()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "SW_405");
        SetDeck(player, "CS2_168", "FP1_012", "EX1_096");                  // EX1_096：2 费，亡语抽一张牌；FP1_012：5 费
        Play(game, player, "SW_405");
        var hoarder = player.HandZone.FirstOrDefault(c => c.Card.Id == "EX1_096");
        Check(hoarder != null && player.HandZone.Count == 2 && player.HandZone[0].Id == hoarder.Id,
            $"SW_405 draws the cheap Deathrattle card and its Deathrattle draws another: [{string.Join(",", HandIds(player))}]");
        Check(player.DeckZone.Count == 1 && hoarder.Zone.Type == Zone.HAND, "the drawn card stays in hand and the deck lost two cards");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "SW_405");
        SetDeck(player, "FP1_012", "FP1_012");
        Play(game, player, "SW_405");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 2 && player.Hero.Health == 30,
            "only a 5-cost Deathrattle card in the deck: nothing is drawn and fatigue is not dealt");
    }

    // 美味变异鱼：双方手里各随机一张随从变成海盗或潜行随从（实体不变），法术不动；没有随从的那一边不动。
    private static void SavoryDeviateDelight()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.SetHand(game, player, "CS2_168", "WC_017", "CS2_029");
        LeagueCardsProof.SetHand(game, opponent, "CS2_120", "CS2_029");
        var theirMinion = InHand(opponent, "CS2_120");
        var theirSpell = InHand(opponent, "CS2_029");
        var mySpell = InHand(player, "CS2_029");
        Play(game, player, "WC_017");
        Check(player.HandZone.Count == 2 && player.HandZone.Count(c => c.Card.Type == CardType.MINION) == 1
            && player.HandZone.Any(c => c.Id == mySpell.Id && c.Card.Id == "CS2_029"),
            $"your minion in hand is still one minion and your spell is untouched: [{string.Join(",", HandIds(player))}]");
        Check(player.HandZone.Where(c => c.Card.Type == CardType.MINION).All(c => PirateOrStealth(c.Card) && c.Card.Id != "CS2_168"),
            $"your minion became a Pirate or Stealth minion: [{string.Join(",", player.HandZone.Select(c => c.Card.Id))}]");
        Check(theirMinion.Zone.Type == Zone.HAND && PirateOrStealth(theirMinion.Card) && theirMinion.Card.Id != "CS2_120",
            $"the opponent's minion became a Pirate or Stealth minion as the same entity: {theirMinion.Card.Id}");
        Check(theirSpell.Card.Id == "CS2_029" && theirSpell.Zone.Type == Zone.HAND, "the opponent's spell is untouched");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WC_017", "CS2_029");
        LeagueCardsProof.SetHand(game, game.Player2, "CS2_029");
        var spellOnly = InHand(player, "CS2_029");
        var theirSpellOnly = InHand(game.Player2, "CS2_029");
        Play(game, player, "WC_017");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_029" }) && player.HandZone[0].Id == spellOnly.Id, "a hand without minions is left alone");
        Check(HandIds(game.Player2).SequenceEqual(new[] { "CS2_029" }) && theirSpellOnly.Zone.Type == Zone.HAND,
            "the opponent's hand without minions is left alone too");
    }

    // 军情七处的要挟：可交易；只能指定未受伤的角色；造成 3 点。
    private static void SI7Extortion()
    {
        var game = NewGame();
        var player = game.Player1;
        var hurt = LeagueCardsProof.Summon(game.Player2, "CS2_179");
        hurt.Damage = 1;
        var fresh = LeagueCardsProof.Summon(game.Player2, "CS2_168");
        LeagueCardsProof.SetHand(game, player, "SW_412");
        var card = InHand(player, "SW_412");
        Check(card.Card[GameTag.TRADEABLE] == 1 && card.Cost == 1, "SW_412 is a tradeable 1-cost spell");
        var targets = player.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id)
            .Select(t => t.Target?.Id).ToArray();
        Check(!targets.Contains(hurt.Id), "a damaged minion is not a legal target");
        Check(targets.Contains(fresh.Id) && targets.Contains(game.Player2.Hero.Id) && targets.Contains(player.Hero.Id),
            "an undamaged minion and both undamaged heroes are legal targets");
        Play(game, player, "SW_412", fresh.Id);
        Check(fresh.Zone.Type == Zone.GRAVEYARD, "3 damage kills a 2/1 minion");
    }

    // 秘密通道：打出后原手牌收起（搁置区），手里变成牌库里随机 4 张——不是抽，不算抽过的牌、不吃疲劳；
    // 这回合结束（普通的回合结束触发）临时手牌里没打掉的洗回牌库，原手牌同一个实体放回来；
    // 这回合里新到的牌留在手上，排在原手牌左边；牌库不足 4 张就取现有的几张。
    private static void SecretPassage()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "SCH_305", "CS2_120");
        SetDeck(player, "VAC_460", "CS2_168", "CS2_168", "CS2_168");
        var mine = InHand(player, "CS2_120");
        Play(game, player, "SCH_305");
        Check(player.HandZone.Count == 4 && player.HandZone.All(c => c.Card.Id == "VAC_460" || c.Card.Id == "CS2_168")
            && player.DeckZone.IsEmpty, $"the hand holds the four deck cards: [{string.Join(",", HandIds(player))}]");
        Check(player.NumCardsDrawnThisTurn == 1 && game.Player2.Hero.Health == 30,
            "the four are not drawn: no draw counted, no fatigue");
        Check(mine.Zone.Type == Zone.SETASIDE && player.SetasideZone.Contains(mine),
            "the original hand is set aside, not shuffled into the deck");
        Play(game, player, "VAC_460", game.Player2.Hero.Id);
        Check(game.Player2.Hero.Health == 28 && HandIds(player).Count(c => c == Coin) == 1
            && player.HandZone.Count == 4,
            "a temp card played is gone; its Combo Coin joins the hand");
        EndTurn(game, player);
        Check(HandIds(player).SequenceEqual(new[] { Coin, "CS2_120" }) && player.HandZone[1].Id == mine.Id,
            "at the end of the cast turn the temp cards shuffle back and the original hand returns, extra cards to its left");
        Check(player.DeckZone.Count == 3 && player.DeckZone.All(c => c.Card.Id == "CS2_168") && !player.SetasideZone.Contains(mine),
            "the three unplayed temp cards are back in the deck and the stored hand has left the set-aside");

        // 触发只烧一次：对面回合结束、我的下个回合开始（回合开始的抽牌算上）之后，手里是放回的原手牌、幸运币和抽的那张。
        EndTurn(game, game.Player2);
        Check(HandIds(player).SequenceEqual(new[] { Coin, "CS2_120", "CS2_168" }) && player.DeckZone.Count == 2,
            "the swap-back is a one-shot end-of-turn trigger; the next turn only adds its own opening draw");

        // 牌库不足 4 张：有几张拿几张，换回照常。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "SCH_305", "CS2_120", "CS2_168");
        SetDeck(player, "CS2_179");
        var other = InHand(player, "CS2_168");
        Play(game, player, "SCH_305");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_179" }) && player.DeckZone.IsEmpty,
            "with one card in the deck the hand becomes that one card");
        EndTurn(game, player);
        Check(HandIds(player).SequenceEqual(new[] { "CS2_120", "CS2_168" }) && player.HandZone[1].Id == other.Id
            && player.DeckZone.Count == 1,
            "the short swap-back restores the original hand in order");
    }

    // 原野联络人：打出带战吼或连击的牌之后抽一张；不带的不抽；对手打出的不算。
    private static void FieldContact()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(game, "BAR_317");
        LeagueCardsProof.SetHand(game, player, "CS2_189", "CS2_168", "VAC_460");
        int deck = player.DeckZone.Count;
        Play(game, player, "CS2_189", game.Player2.Hero.Id);                // 战吼（有目标就得选一个）
        Check(player.HandZone.Count == 3 && player.DeckZone.Count == deck - 1, "after a Battlecry card is played, draw a card");
        int afterBattlecry = player.DeckZone.Count;
        Play(game, player, "CS2_168");                                     // 没有战吼也没有连击
        Check(player.HandZone.Count == 2 && player.DeckZone.Count == afterBattlecry, "a card without Battlecry or Combo draws nothing");
        Play(game, player, "VAC_460", game.Player2.Hero.Id);               // 连击牌：它自己的连击效果是给一张幸运币，不抽牌
        Check(player.HandZone.Count(c => c.Card.Id == Coin) == 1 && player.HandZone.Count == 3 && player.DeckZone.Count == afterBattlecry - 1,
            $"after a Combo card is played, draw a card: one Coin from VAC_460 itself and one drawn by BAR_317: [{string.Join(",", HandIds(player))}]");
        Check(game.Player2.Hero.Health == 27, "VAC_460 still deals its 2 damage: 30 - 1 - 2");

        EndTurn(game, player);
        LeagueCardsProof.SetHand(game, game.Player2, "CS2_189");
        int mine = player.HandZone.Count;
        Play(game, game.Player2, "CS2_189", player.Hero.Id);
        Check(player.HandZone.Count == mine, "a Battlecry card the opponent plays draws nothing");
    }

    // 潦草的书记员：突袭；本回合每打出一张牌费用减 1，付的是减过的费用。
    private static void ScribblingStenographer()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "MAW_020", Coin, Coin);
        var stenographer = InHand(player, "MAW_020");
        Check(stenographer.Card.Rush && stenographer.Card.Cost == 6 && stenographer.Cost == 6, "MAW_020 is a 6-cost Rush minion");
        Play(game, player, Coin);
        Check(stenographer.Cost == 5, $"after one card played it costs 5: {stenographer.Cost}");
        Play(game, player, Coin);
        Check(stenographer.Cost == 4, $"after two cards played it costs 4: {stenographer.Cost}");
        Play(game, player, "MAW_020");
        Check(player.UsedMana == 4, $"the reduced cost is what is paid: {player.UsedMana} mana");
        Check(player.BoardZone.Any(m => m.Id == stenographer.Id && m.IsRush), "it is on the board with Rush");
    }

    // 金属探测器：被换掉或耐久用完时，亡语给一张幸运币。
    private static void MetalDetector()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_330", "DED_004");
        Play(game, player, "VAC_330");
        Check(player.Hero.Weapon?.Card.Id == "VAC_330" && player.Hero.Weapon.AttackDamage == 3 && player.Hero.Weapon.Durability == 2,
            "VAC_330 is an equipped 3/2 weapon");
        Play(game, player, "DED_004");
        Check(player.Hero.Weapon.Card.Id == "DED_004" && HandIds(player).SequenceEqual(new[] { Coin }),
            $"replacing it triggers the Deathrattle: a Coin in hand [{string.Join(",", HandIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "VAC_330");
        int deck = player.DeckZone.Count;
        Play(game, player, "VAC_330");
        HeroAttack(game, player, game.Player2.Hero);
        Check(game.Player2.Hero.Health == 27 && player.HandZone.IsEmpty, "the first attack deals 3 and the weapon survives");
        EndTurn(game, player);
        EndTurn(game, game.Player2);
        HeroAttack(game, player, game.Player2.Hero);
        Check(game.Player2.Hero.Health == 24 && player.Hero.Weapon == null, $"the last charge is spent and the weapon breaks: hero at {game.Player2.Hero.Health}");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_179", Coin }) && player.DeckZone.Count == deck - 1,
            $"the Deathrattle gives a Coin after the turn's draw: [{string.Join(",", HandIds(player))}]");
    }

    // 小玩物小屋：激活抽一张，之后进入冷却；本回合打出抽到的那张，地标重新开启（耐久不还），可以再激活；
    // 打出别的牌不重开。
    private static void KnickknackShack()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_120");
        LeagueCardsProof.SetHand(game, player, "VAC_334");
        Play(game, player, "VAC_334");
        var shack = player.BoardZone.GetLocations().Single();
        Check(shack.Durability == 4 && LocationRules.CanActivate(player, shack, null), "the location starts at durability 4 and can be used at once");
        Activate(player, shack);
        Check(HandIds(player).SequenceEqual(new[] { "CS2_120" }) && shack.Durability == 3, $"activating draws a card and spends a charge: [{string.Join(",", HandIds(player))}]");
        Check(!LocationRules.CanActivate(player, shack, null), "the location is then on cooldown");
        Play(game, player, "CS2_120");
        Check(LocationRules.CanActivate(player, shack, null) && shack.Durability == 3,
            "playing the drawn card this turn reopens the location without giving the charge back");
        Activate(player, shack);
        Check(HandIds(player).SequenceEqual(new[] { "CS2_179" }) && shack.Durability == 2 && !LocationRules.CanActivate(player, shack, null),
            $"the reopened location draws again and goes back on cooldown: [{string.Join(",", HandIds(player))}]");

        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_120");
        LeagueCardsProof.SetHand(game, player, "VAC_334", Coin);
        Play(game, player, "VAC_334");
        shack = player.BoardZone.GetLocations().Single();
        Activate(player, shack);
        Play(game, player, Coin);
        Check(!LocationRules.CanActivate(player, shack, null), "playing another card does not reopen the location");
    }

    // 潜伏帷幕：抽两张随从；本回合打出其中一张，它获得潜行，对手回合里、你的下个回合里都还在，你的下个回合结束时消失；
    // 留在手里的那张什么都得不到。
    private static void ShroudOfConcealment()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WC_016");
        int deck = player.DeckZone.Count;
        Play(game, player, "WC_016");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_179", "CS2_179" }) && player.DeckZone.Count == deck - 2,
            $"WC_016 draws two minions: [{string.Join(",", HandIds(player))}]");
        var played = player.HandZone[0];
        var held = player.HandZone[1];
        Play(game, player, "CS2_179");
        var onBoard = player.BoardZone.Single(m => m.Id == played.Id);
        Check(onBoard.HasStealth, "a drawn minion played this turn has Stealth");
        Check(!(held.AppliedEnchantments?.Any(e => e.Card.Id == "WC_016e2") ?? false),
            "the other drawn minion, still in hand, has nothing");
        EndTurn(game, player);
        Check(onBoard.HasStealth && onBoard.Zone.Type == Zone.PLAY, "it keeps Stealth through the opponent's turn");
        EndTurn(game, game.Player2);
        Check(onBoard.HasStealth, "it keeps Stealth at the start of its controller's next turn");
        EndTurn(game, player);
        Check(!onBoard.HasStealth && onBoard.Zone.Type == Zone.PLAY, "Stealth ends with the end of its controller's next turn");

        // 不是这张法术抽到的随从，这个回合打出去没有潜行。
        game = NewGame();
        player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "WC_016", "CS2_120");
        var own = InHand(player, "CS2_120");
        Play(game, player, "WC_016");
        Play(game, player, "CS2_120");
        Check(player.BoardZone.Any(m => m.Id == own.Id && !m.HasStealth), "a minion WC_016 did not draw gets no Stealth");
    }

    // ---------------------------------------------------------------- 冒烟局

    // 两副牌表：这一批能打出的 25 张卡（各一到两张）加填充牌（亡语随从、海盗随从、嘲讽随从）凑满 30 张。
    private static DeckList SmokeDeck(string id, params string[] cards)
    {
        var deck = new Deck { HeroDbfId = RogueHero, Format = FormatType.FT_WILD };
        foreach (string cardId in cards)
            deck.CardDbfIds[Cards.FromId(cardId).AssetId] = deck.CardDbfIds.TryGetValue(Cards.FromId(cardId).AssetId, out int count) ? count + 1 : 1;
        return DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }

    private static void Smoke()
    {
        var first = new List<string>();
        foreach (string id in new[] { "RLK_567", "TSC_916", "DED_004", "DEEP_014", "DMF_515", "RLK_573", "ETC_076", "TOY_510", "TOY_519", "DMF_519", "VAC_460", "TTN_922", "SCH_305" })
            first.AddRange(id == "TOY_519" ? new[] { id } : new[] { id, id });
        first.AddRange(new[] { "EX1_556", "EX1_556", "CS2_146", "CS2_146", "CS2_179" });
        var second = new List<string>();
        foreach (string id in new[] { "REV_939", "TTN_726", "TID_078", "RLK_217", "SW_405", "WC_017", "SW_412", "BAR_317", "MAW_020", "VAC_330", "VAC_334", "WC_016" })
            second.AddRange(new[] { id, id });
        second.AddRange(new[] { "EX1_556", "EX1_096", "CS2_146", "CS2_179", "CS2_121", "CS2_179" });
        var deck1 = SmokeDeck("rogue-smoke-1", first.ToArray());
        var deck2 = SmokeDeck("rogue-smoke-2", second.ToArray());
        Check(deck1.Cards.Count == 30 && deck2.Cards.Count == 30 && deck1.Hero.Id == "HERO_03" && deck2.Hero.Id == "HERO_03",
            $"the two smoke decks hold 30 cards each under the Rogue hero: {deck1.Cards.Count}/{deck2.Cards.Count}");
        Check(deck1.Cards.Concat(deck2.Cards).All(card => card.Implemented && (Behaved.Contains(card.Id) || Fillers.Contains(card.Id))),
            "every card of the smoke decks has a behaviour and is either from this batch or a filler");

        var played = new Dictionary<string, int>();
        int games = 0;
        foreach (var (mine, theirs) in new[] { (deck1, deck2), (deck2, deck1), (deck1, deck1), (deck2, deck2) })
            for (int seed = 1; seed <= 10; seed++)
            {
                var spec = new GameSpec(mine, theirs, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
                var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                    (game, task, step) =>
                    {
                        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    },
                    check: true);
                games++;
                Check(result.Finished, $"smoke game {mine.Id} vs {theirs.Id}, seed {seed} did not finish: {result.Error}");
                Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                    $"smoke game {mine.Id} vs {theirs.Id}, seed {seed} finished without a result: {result.Error}");
            }
        var never = Behaved.Where(id => id != "ETC_076t" && !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  {games} smoke games, every card of the batch played; the least played one was played {Behaved.Where(id => played.ContainsKey(id)).Min(id => played[id])} times");
    }
}
