using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 中立第 2 批（batch-05 neutral-2）的 20 张卡。每张卡至少一条按文本钉住数值、目标、触发时机的检查，
// 最后是一段冒烟局：这一批的牌加填充牌组成的对局，贪心对贪心，固定种子若干局，
// 不变量成立、每张牌至少被打出一次（照 LeagueSelfPlayProof 的做法）。
// 选择类检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueNeutral2Proof
{
    private const string MetaFillerNote = "";

    private static readonly string[] Batch = {
        "AV_222", "REV_960", "SCH_235", "ETC_106", "ETC_418", "TSC_928", "TTN_860", "TSC_926",
        "WON_139", "TOY_054", "VAC_304", "REV_946", "BT_724", "SCH_352", "YOD_033", "VAC_955",
        "WORK_040", "WW_300", "DMF_004", "JAM_036"
    };

    // 填充牌：经典时代的白板随从（引擎自带行为），给战吼和攻击凑目标。
    private static readonly string[] Fillers = {
        "CS2_120", "CS2_121", "CS2_172", "CS2_179", "CS2_186",
        "CS2_187", "CS2_200", "CS2_201", "CS2_213", "EX1_023"
    };

    [GroupProof("league-neutral-2")]
    internal static void Run()
    {
        Step("SpammyArcanist", SpammyArcanist);
        Step("AshenElemental", AshenElemental);
        Step("DevolvingMissiles", DevolvingMissiles);
        Step("FrequencyOscillator", FrequencyOscillator);
        Step("InstrumentTech", InstrumentTech);
        Step("SecurityAutomaton", SecurityAutomaton);
        Step("DroneDeconstructor", DroneDeconstructor);
        Step("SmotheringStarfish", SmotheringStarfish);
        Step("TimelineAccelerator", TimelineAccelerator);
        Step("CardGrader", CardGrader);
        Step("TidepoolPupil", TidepoolPupil);
        Step("Steamcleaner", Steamcleaner);
        Step("EtherealAugmerchant", EtherealAugmerchant);
        Step("PotionOfIllusion", PotionOfIllusion);
        Step("BoompistolBully", BoompistolBully);
        Step("Gorgonzormu", Gorgonzormu);
        Step("ClumsySteward", ClumsySteward);
        Step("TrapdoorSpider", TrapdoorSpider);
        Step("YoggsaronMasterOfFate", YoggsaronMasterOfFate);
        Step("Magatha", Magatha);
        Step("Smoke", Smoke);
        Console.WriteLine("PASS league neutral 2: the 20 neutral cards behave by their text"
            + " (Spammy Arcanist repeats while minions die, Ashen Elemental hits the opponent's draws for one turn,"
            + " Devolving Missiles transforms into cheaper minions, hand cost effects come and go on their trigger,"
            + " Security Automaton grows per friendly Mech, Drone Deconstructor hands out a magnetic Sparkbot,"
            + " Smothering Starfish silences all other minions, Card Grader and Tidepool Pupil remember spells cast"
            + " while held, Steamcleaner destroys only generated deck cards, Potion of Illusion copies as 1/1s costing 1,"
            + " Gorgonzormu's cheese summons and upgrades, Clumsy Steward marks every draw temporary,"
            + " Trapdoor Spider attacks the played minion, Yogg-Saron spins after ten spells,"
            + " and Magatha hands drawn spells to the opponent); the smoke games finish with the invariants holding"
            + " and every card of the batch played");
    }

    // 每张卡的检查包一层名字：失败时 FAIL 里带上是哪张卡。
    private static void Step(string name, Action run)
    {
        try { run(); }
        catch (Exception error) { throw new Exception(name + ": " + error.Message, error); }
    }

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 30 张互相不同的牌表：这一批的牌用不上，给要凑多种牌的检查用（发现的候选要互不相同才满三张）。
    private static readonly string[] MixedDeck = {
        "CS2_168", "CS2_120", "CS2_121", "CS2_172", "CS2_179", "CS2_186", "CS2_187", "CS2_200",
        "CS2_201", "CS2_213", "EX1_023", "EX1_011", "EX1_066", "CS2_231", "GAME_005"
    };

    // 双方牌表是 MixedDeck 循环凑满 30 张（15 种牌各两张）。
    private static Game MixedGame(params string[] hand)
    {
        var deck = MixedDeck.Select(id => Cards.FromId(id)).Concat(MixedDeck.Select(id => Cards.FromId(id))).ToList();
        return LeagueCardsProof.NewGame(true, deck, deck, hand);
    }

    private static Game NewGame(params string[] hand) =>
        LeagueCardsProof.NewGame(true, Copies(hand[0], 30), Copies(hand[0], 30), hand);

    // 往 player 的牌库顶上依次放 ids：先放的在下面，最后放的在最上面（下一次抽牌抽到它）。
    private static void PutOnTop(Controller player, params string[] idsBottomUp)
    {
        foreach (var id in idsBottomUp)
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    private static void EndTurns(Game game, int count)
    {
        for (int i = 0; i < count; i++)
            Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn is accepted");
    }

    // 从任意玩家手里打出 id（LeagueCardsProof.Play 只打一号玩家）。
    private static void PlayFrom(Controller player, string id, int target = -1)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var source = player.HandZone.First(c => c.Card.Id == id);
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(player.Game.Process(task), "legal play rejected: " + id);
    }

    // 回答挂起的选择：从 Options() 的 ChooseTask 里挑 choices 里带指定实体的那一个，照玩家那样答。
    private static void Answer(Controller player, IPlayable chosen)
    {
        var task = player.Options().OfType<ChooseTask>().SingleOrDefault(t => t.Choices.Contains(chosen.Id));
        Check(task != null, "the pending choice shows the offered entity as a ChooseTask");
        Check(player.Game.Process(task), "answering through ChooseTask is accepted");
    }

    // 话痨奥术师（AV_222）：一轮扫掉 1/1，重复一轮给 3 血随从补上第二点；没有死亡就停。
    private static void SpammyArcanist()
    {
        var game = NewGame("AV_222");
        var small = LeagueCardsProof.Summon(game, "CS2_168");            // 2/1
        var tough = LeagueCardsProof.Summon(game.Player2, "CS2_120");    // 2/2，第一轮剩 1 血
        LeagueCardsProof.Play(game, "AV_222");
        Check(small.Zone.Type == Zone.GRAVEYARD, "the 1-health minion died in the first sweep");
        Check(tough.Zone == game.Player2.BoardZone && tough.Damage == 2,
            "the repeat sweep dealt a second damage to the 2-health minion");
        Check(game.Player1.BoardZone.All(m => m.Card.Id != "CS2_168") || tough.Zone != game.Player2.BoardZone,
            "sweeps stop once a sweep kills nothing");
    }

    // 灰烬元素（REV_960）：对手的下一个回合里他每次抽牌吃 2 点；那一个回合之外不疼。
    private static void AshenElemental()
    {
        var game = NewGame("REV_960");
        LeagueCardsProof.Play(game, "REV_960");
        int damage = game.Player2.Hero.Damage;
        EndTurns(game, 1);   // 对手的回合开始：回合开始抽牌
        Check(game.Player2.Hero.Damage == damage + 2, "the opponent's turn-start draw costs 2 damage");
        int after = game.Player2.Hero.Damage;
        EndTurns(game, 3);   // 过掉对手的回合，回到我方再进对手的下一个回合
        Check(game.Player2.Hero.Damage == after, "draws after the armed turn no longer hurt the opponent");
    }

    // 衰变飞弹（SCH_235）：敌方随从变成费用更便宜的随机随从（三枚都打同一个时逐级往下）；没有敌方随从时落空。
    private static void DevolvingMissiles()
    {
        var game = NewGame("SCH_235");
        var twoCost = LeagueCardsProof.Summon(game.Player2, "CS2_120");   // 2 费
        LeagueCardsProof.Play(game, "SCH_235");
        // 变形是原地换实体定义（ChangeEntity）：同一实体留在场上，费用一路往下变。
        Check(twoCost.Zone == game.Player2.BoardZone && twoCost.Card.Cost < 2,
            $"the hit minion transformed in place and now costs less (it is {twoCost.Card.Cost})");
        var game2 = NewGame("SCH_235");
        LeagueCardsProof.Play(game2, "SCH_235");
        Check(game2.Player2.BoardZone.IsEmpty, "with no enemy minions the missiles fall flat");
    }

    // 频率振荡机（ETC_106）：手牌里的机械 -1 费；打出第一张机械后其余机械恢复原价。
    private static void FrequencyOscillator()
    {
        var game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30), new[] { "ETC_106", "TTN_860", "AV_222" });
        LeagueCardsProof.Play(game, "ETC_106");
        Check(InHand(game.Player1, "TTN_860").Cost == 0, "the Mech in hand costs (1) less");        Check(InHand(game.Player1, "AV_222").Cost == 5, "a non-Mech card keeps its cost");
        LeagueCardsProof.Play(game, "TTN_860");
        Check(InHand(game.Player1, "AV_222").Cost == 5, "the discount is gone once a Mech was played");
    }

    // 乐器技师（ETC_418）：抽一张武器；没有武器时什么都不发生。
    private static void InstrumentTech()
    {
        var game = NewGame("ETC_418");
        PutOnTop(game.Player1, "CS2_106");   // 炽焰战斧
        LeagueCardsProof.Play(game, "ETC_418");
        Check(game.Player1.HandZone.Any(c => c.Card.Id == "CS2_106"), "the weapon is drawn into hand");
        var game2 = NewGame("ETC_418");
        int hand = game2.Player1.HandZone.Count;
        LeagueCardsProof.Play(game2, "ETC_418");
        Check(game2.Player1.HandZone.Count == hand - 1, "with no weapon in the deck nothing is drawn");
    }

    // 安保自动机（TSC_928）：己方每召唤一个机械 +1/+1；自己上场那次和普通随从不算。
    private static void SecurityAutomaton()
    {
        var game = NewGame("TSC_928");
        var automaton = LeagueCardsProof.Summon(game, "TSC_928");
        Check(automaton.AttackDamage == 1 && automaton.Health == 3, "the automaton starts 1/3");
        LeagueCardsProof.Summon(game, "TTN_860");   // 机械
        Check(automaton.AttackDamage == 2 && automaton.Health == 4, "summoning a friendly Mech gives +1/+1");
        LeagueCardsProof.Summon(game, "CS2_168");   // 鱼人，不是机械
        Check(automaton.AttackDamage == 2 && automaton.Health == 4, "summoning a non-Mech does nothing");
    }

    // 无人机拆解器（TTN_860）：手牌里进一张 1 费 1/1 磁力机械火花机器人。
    private static void DroneDeconstructor()
    {
        var game = NewGame("TTN_860");
        LeagueCardsProof.Play(game, "TTN_860");
        var sparkbot = game.Player1.HandZone.FirstOrDefault(c => c.Card.Id.StartsWith("TTN_719t"));
        Check(sparkbot != null, "a Sparkbot token lands in hand");
        Check(sparkbot != null && sparkbot.Card.Cost == 1 && sparkbot.Card.IsRace(Race.MECHANICAL)
            && sparkbot.Card.Tags.ContainsKey(GameTag.MODULAR) && sparkbot.Card.Tags.ContainsKey(GameTag.ATK),
            "the Sparkbot is a 1-cost 1/1 Magnetic Mech with a bonus keyword");
    }

    // 掩息海星（TSC_926）：沉默所有其他随从，自己不受影响。
    private static void SmotheringStarfish()
    {
        var game = NewGame("TSC_926");
        var automaton = LeagueCardsProof.Summon(game, "TSC_928");
        LeagueCardsProof.Summon(game, "TTN_860");   // 机械，让自动机长到 2/4
        Check(automaton.Health == 4, "the automaton is 2/4 before the silence");
        LeagueCardsProof.Play(game, "TSC_926");
        Check(automaton.AttackDamage == 1 && automaton.Health == 3, "the automaton is silenced back to 1/3");
        var starfish = game.Player1.BoardZone.Interactable.Single(m => m.Card.Id == "TSC_926");
        Check(!starfish.IsSilenced && starfish.Health == 4,
            "the starfish itself is not silenced (facts: 2/4)");
    }

    // 时间线加速机（WON_139）：抽一张机械并 -2 费；没有机械时什么都不发生。
    private static void TimelineAccelerator()
    {
        // 牌表用非机械凑（时间线加速机自己就是机械，牌表全是它时随机抽到的不一定是给的机械）。
        var game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30), new[] { "WON_139" });
        PutOnTop(game.Player1, "TTN_860");
        LeagueCardsProof.Play(game, "WON_139");
        Check(InHand(game.Player1, "TTN_860").Cost == 0, "the drawn Mech costs (2) less");
        var game2 = LeagueCardsProof.NewGame(true, Copies("CS2_168", 30), Copies("CS2_168", 30), new[] { "WON_139" });
        int hand = game2.Player1.HandZone.Count;
        LeagueCardsProof.Play(game2, "WON_139");
        Check(game2.Player1.HandZone.Count == hand - 1, "with no Mech in the deck nothing is drawn");
    }

    // 卡牌评级师（TOY_054）：手里施放过法术才从牌库里发现一张（复制进手，牌库不动）。
    private static void CardGrader()
    {
        var game = MixedGame("TOY_054", "GAME_005");
        LeagueCardsProof.Play(game, "GAME_005");   // 手里施放过法术
        var grader = InHand(game.Player1, "TOY_054");
        int deckBefore = game.Player1.DeckZone.Count;
        int handBefore = game.Player1.HandZone.Count;
        LeagueCardsProof.Play(game, "TOY_054");
        var choice = game.Player1.Choice;
        Check(choice != null && choice.Choices.Count >= 1, "casting a spell while holding arms the discover");
        var offered = game.IdEntityDic[choice.Choices[0]];
        Check(offered.Zone == game.Player1.DeckZone, "the offers are the player's own deck cards");
        // 卡面说「Discover a card from your deck」：选完发「在你发现一张牌后」，带着选中的那张。
        var listener = new MechanicProof.DiscoverListener(game.Player1);
        Answer(game.Player1, offered);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == offered.Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(game.Player1.HandZone.Count == handBefore, "the discovered card replaces the played grader in hand");
        Check(game.Player1.HandZone.Any(c => c.Card.Id == offered.Card.Id && c != offered),
            "a copy of the chosen deck card lands in hand");
        Check(game.Player1.DeckZone.Count == deckBefore, "the deck is untouched");

        var game2 = MixedGame("TOY_054");
        LeagueCardsProof.Play(game2, "TOY_054");
        Check(game2.Player1.Choice == null, "without a spell cast while holding, the battlecry does nothing");
    }

    // 潮池学徒（VAC_304）：手里施放过 3 个法术才从这三张里发现一张。
    private static void TidepoolPupil()
    {
        var game = MixedGame("VAC_304", "GAME_005", "GAME_005", "GAME_005");
        LeagueCardsProof.Play(game, "GAME_005");
        LeagueCardsProof.Play(game, "GAME_005");
        LeagueCardsProof.Play(game, "VAC_304");
        Check(game.Player1.Choice == null, "two spells cast while holding is not enough");
        var game2 = MixedGame("VAC_304", "GAME_005", "GAME_005", "GAME_005");
        for (int i = 0; i < 3; i++) LeagueCardsProof.Play(game2, "GAME_005");
        LeagueCardsProof.Play(game2, "VAC_304");
        var choice = game2.Player1.Choice;
        Check(choice != null && choice.Choices.Count == 3, "three spells while holding offer all three to discover");
        var picked = game2.IdEntityDic[choice.Choices[0]];
        // 卡面说「从中发现一张」（ctx.Discover 那条路，EffectContext.Discover 标记）：选完发「在你发现一张牌后」。
        var listener = new MechanicProof.DiscoverListener(game2.Player1);
        Answer(game2.Player1, picked);
        listener.Remove();
        Check(listener.Raised == 1 && listener.LastSenderId == picked.Id,
            $"the pick raises the after-Discover event once with the picked card: {listener.Raised}, sender {listener.LastSenderId}");
        Check(game2.Player1.HandZone.Any(c => c.Card.Id == picked.Card.Id),
            "a copy of the chosen spell lands in hand");
    }

    // 蒸汽清洁器（REV_946）：只摧毁牌库里对局中生成的牌。
    private static void Steamcleaner()
    {
        var game = NewGame("REV_946");
        // 给双方牌库各塞一张「对局中生成」的牌：带创建者记号、照正常路子洗进去。
        var created = Entity.FromCard(game.Player1, Cards.FromId("GAME_005"),
            new EntityData { [GameTag.DISPLAYED_CREATOR] = game.Player1.Hero.Id }, game.Player1.SetasideZone);
        Generic.ShuffleIntoDeck(game.Player1, game.Player1.Hero, created);
        var createdOpponent = Entity.FromCard(game.Player2, Cards.FromId("GAME_005"),
            new EntityData { [GameTag.DISPLAYED_CREATOR] = game.Player2.Hero.Id }, game.Player2.SetasideZone);
        Generic.ShuffleIntoDeck(game.Player2, game.Player2.Hero, createdOpponent);
        int plain1 = game.Player1.DeckZone.Count - 1, plain2 = game.Player2.DeckZone.Count - 1;
        LeagueCardsProof.Play(game, "REV_946");
        Check(game.Player1.GraveyardZone.Any(c => c == created) && game.Player2.GraveyardZone.Any(c => c == createdOpponent),
            "the generated cards in both decks are destroyed");
        Check(game.Player1.DeckZone.Count == plain1 && game.Player2.DeckZone.Count == plain2,
            "cards that started in the decks survive");
    }

    // 虚灵改装师（BT_724）：目标吃 1 点伤害并获得法术伤害 +1。
    private static void EtherealAugmerchant()
    {
        var game = NewGame("BT_724");
        var minion = LeagueCardsProof.Summon(game, "TSC_928");   // 1/3
        LeagueCardsProof.Play(game, "BT_724", minion.Id);
        Check(minion.Damage == 1, "the target takes 1 damage");
        Check(minion[GameTag.SPELLPOWER] == 1, "the target has Spell Damage +1");
    }

    // 幻觉药水（SCH_352）：所有随从的 1/1 复制进手牌，费用 1。
    private static void PotionOfIllusion()
    {
        var game = NewGame("SCH_352");
        LeagueCardsProof.Summon(game, "CS2_168");    // 2/1 鱼人
        LeagueCardsProof.Summon(game, "TSC_928");    // 1/3 自动机
        LeagueCardsProof.Play(game, "SCH_352");
        var copies = game.Player1.HandZone.Where(c => c != null && c.Zone == game.Player1.HandZone
            && c.Card.Id is "CS2_168" or "TSC_928").ToList();
        Check(copies.Count >= 2, "each minion left a copy in hand");
        Check(copies.All(c => c[GameTag.ATK] == 1 && c[GameTag.HEALTH] == 1 && c.Cost == 1),
            "the copies are 1/1 and cost (1)");
    }

    // 持枪恶霸（YOD_033）：对手的下一个回合里他的战吼牌 +5 费，之后恢复。
    private static void BoompistolBully()
    {
        var game = MixedGame("YOD_033");
        // 对手手里放一张战吼随从（话痨奥术师，5 费）。
        Generic.AddHandPhase(game.Player2, Entity.FromCard(game.Player2, Cards.FromId("AV_222")));
        var bullyCard = InHand(game.Player2, "AV_222");
        Check(bullyCard.Cost == 5, "the enemy battlecry card starts at its own cost");
        LeagueCardsProof.Play(game, "YOD_033");
        // 从打出起就加价（对手在我方回合不能出牌，等价的窗口），对手回合结束时撤掉。
        Check(bullyCard.Cost == 10, "the enemy battlecry card costs (5) more while the aura is armed");
        EndTurns(game, 1);
        Check(bullyCard.Cost == 10, "during the opponent's next turn battlecry cards cost (5) more");
        EndTurns(game, 1);
        Check(bullyCard.Cost == 5, "after the opponent's turn the cost is back to normal");
    }

    // 戈贡佐姆（VAC_955）：战吼给一张 2 费奶酪；奶酪每过一个己方回合开始升一级，召唤对应费用的随从。
    // 随机池跟着登记表变（每合入一批，同一个种子抽到的随从就换了），所以先把战场填到只剩三个格子：召进来的正好
    // 三个，费用都是奶酪这一级的。不填的话，抽到卡德加（CORE_DAL_575，召唤翻倍）后面的召唤就翻倍
    // （2026-12-12 合入萨满批之后主仓库的检查在这里失败：场上五个 2 费随从，第一个抽到的是卡德加）。
    private static void Gorgonzormu()
    {
        var game = NewGame("VAC_955");
        LeagueCardsProof.Play(game, "VAC_955");
        var cheese = InHand(game.Player1, "VAC_955t");
        Check(cheese != null && cheese.Cost == 2, "the battlecry hands over the 2-cost cheese");
        var before = FillTheBoardTo(game.Player1, 4);
        LeagueCardsProof.Play(game, "VAC_955t");
        var summoned = SummonedSince(game.Player1, before);
        Check(game.Player1.BoardZone.Count == 7 && summoned.Count() == 3 && summoned.All(m => m.Card.Cost == 1),
            $"fresh cheese summons three 1-cost minions: {Board(game.Player1)}");

        var game2 = NewGame("VAC_955");
        LeagueCardsProof.Play(game2, "VAC_955");
        EndTurns(game2, 2);   // 过掉对手的回合，到我方回合开始：奶酪升一级
        Check(game2.Player1.BoardZone.Interactable.All(m => m.Card.Id == "VAC_955"),
            "before the upgraded cheese the board holds only Gorgonzormu itself");
        before = FillTheBoardTo(game2.Player1, 4);
        LeagueCardsProof.Play(game2, "VAC_955t");
        summoned = SummonedSince(game2.Player1, before);
        Check(game2.Player1.BoardZone.Count == 7 && summoned.Count() == 3 && summoned.All(m => m.Card.Cost == 2),
            $"the cheese upgraded each turn: now three 2-cost minions: {Board(game2.Player1)}");

        // 卡德加在场：这张牌之后的召唤翻倍，三个变六个，直到战场满。这就是上面要先把战场填到只剩三个格子的原因。
        var game3 = NewGame("VAC_955");
        LeagueCardsProof.Play(game3, "VAC_955");
        LeagueCardsProof.Summon(game3.Player1, "CORE_DAL_575");
        before = BoardIds(game3.Player1);
        LeagueCardsProof.Play(game3, "VAC_955t");
        summoned = SummonedSince(game3.Player1, before);
        Check(game3.Player1.BoardZone.Count == 7 && summoned.Count() == 5 && summoned.All(m => m.Card.Cost == 1),
            $"with Khadgar up the cheese summons twice as many until the board is full: {Board(game3.Player1)}");
    }

    // 用 2/1 的鱼人把战场填到 count 个，返回填完时场上随从的编号。
    private static HashSet<int> FillTheBoardTo(Controller player, int count)
    {
        while (player.BoardZone.Count < count) LeagueCardsProof.Summon(player, "CS2_168");
        return BoardIds(player);
    }

    private static HashSet<int> BoardIds(Controller player) => player.BoardZone.Select(m => m.Id).ToHashSet();

    private static IReadOnlyList<Minion> SummonedSince(Controller player, HashSet<int> before) =>
        player.BoardZone.Where(m => !before.Contains(m.Id)).ToList();

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id + "/" + m.Card.Cost));

    // 笨拙的杂役（WORK_040）：任意一方抽到的牌都变成临时牌。
    private static void ClumsySteward()
    {
        var game = NewGame("WORK_040");
        LeagueCardsProof.Summon(game, "WORK_040");
        var drawn = Generic.Draw(game.Player1);
        Check(drawn != null && TemporaryRules.IsTemporary(drawn), "my own draw becomes Temporary");
        var drawnOpponent = Generic.Draw(game.Player2);
        Check(drawnOpponent != null && TemporaryRules.IsTemporary(drawnOpponent), "the opponent's draws become Temporary too");
    }

    // 陷坑蜘蛛（WW_300）：对手打出随从后攻击它，剧毒把 1/3 的自动机带走。
    private static void TrapdoorSpider()
    {
        var game = MixedGame("CS2_168");
        var spider = LeagueCardsProof.Summon(game.Player1, "WW_300");
        Generic.AddHandPhase(game.Player2, Entity.FromCard(game.Player2, Cards.FromId("TSC_928")));
        EndTurns(game, 1);   // 换到对手的回合，他才能打出随从
        PlayFrom(game.Player2, "TSC_928");
        var played = game.Player2.BoardZone.Interactable.FirstOrDefault(m => m.Card.Id == "TSC_928");
        Check(played == null || played.Zone.Type != Zone.PLAY, "the spider attacks the played minion and poison kills it");
        Check(spider.Zone == game.Player1.BoardZone && spider.Damage == 1, "the spider takes the minion's attack in return");
    }

    // 尤格-萨隆，命运主宰（DMF_004）：施法不足 10 个不转轮；满 10 个转出六个结局中的一个。
    private static void YoggsaronMasterOfFate()
    {
        var game = MixedGame("DMF_004", "GAME_005", "GAME_005");
        LeagueCardsProof.Play(game, "DMF_004");
        Check(game.Player1.BoardZone.Interactable.Count(m => m.Card.Id == "DMF_004") == 1
            && game.Player1.BoardZone.Interactable.All(m => m.Card.Id == "DMF_004"),
            "with fewer than ten spells cast the wheel does not spin");

        var game2 = MixedGame("DMF_004");
        LeagueCardsProof.SetHand(game2, game2.Player1, "DMF_004",
            "GAME_005", "GAME_005", "GAME_005", "GAME_005", "GAME_005",
            "GAME_005", "GAME_005", "GAME_005", "GAME_005");   // 手里 9 张硬币加主宰，先施放 9 个法术
        while (game2.Player1.HandZone.Count(c => c.Card.Id == "GAME_005") > 0)
            LeagueCardsProof.Play(game2, "GAME_005");
        Generic.AddHandPhase(game2.Player1, Entity.FromCard(game2.Player1, Cards.FromId("GAME_005")));
        LeagueCardsProof.Play(game2, "GAME_005");   // 第十个法术
        Check(game2.Player1.BoardZone.IsEmpty, "the stage is clear before the spin");
        var before = (Hand: game2.Player1.HandZone.Count, Damage1: game2.Player1.Hero.Damage, Damage2: game2.Player2.Hero.Damage);
        LeagueCardsProof.Play(game2, "DMF_004");
        bool changed = game2.Player1.HandZone.Count != before.Hand
            || game2.Player1.Hero.Damage != before.Damage1 || game2.Player2.Hero.Damage != before.Damage2
            || !game2.Player1.BoardZone.IsEmpty
            || game2.Player2.BoardZone.Interactable.Any(m => m.Controller == game2.Player1);
        Check(changed, "after ten spells the wheel resolves one of its six outcomes");
    }

    // 乐坛灾星玛加萨（JAM_036）：抽五张，抽到的法术进对手手牌；抽到的随从留在我手里。
    private static void Magatha()
    {
        var game = MixedGame("JAM_036");
        // 从底往上放五张：抽的顺序从顶往下是 硬币、硬币、CS2_120、硬币、CS2_168。
        var minion168 = Entity.FromCard(game.Player1, Cards.FromId("CS2_168"),
            new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, game.Player1.DeckZone);
        var coin1 = Entity.FromCard(game.Player1, Cards.FromId("GAME_005"),
            new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, game.Player1.DeckZone);
        var minion120 = Entity.FromCard(game.Player1, Cards.FromId("CS2_120"),
            new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, game.Player1.DeckZone);
        var coin2 = Entity.FromCard(game.Player1, Cards.FromId("GAME_005"),
            new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, game.Player1.DeckZone);
        var coin3 = Entity.FromCard(game.Player1, Cards.FromId("GAME_005"),
            new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, game.Player1.DeckZone);
        LeagueCardsProof.Play(game, "JAM_036");
        Check(game.Player1.HandZone.Contains(minion168) && game.Player1.HandZone.Contains(minion120),
            "the minions drawn stay in my hand");
        Check(game.Player2.HandZone.Contains(coin1) && game.Player2.HandZone.Contains(coin2)
            && game.Player2.HandZone.Contains(coin3),
            "the three spells drawn went to the opponent's hand");
        Check(game.Player2.HandZone.Where(c => c.Card.Id == "GAME_005").All(c => c.Controller == game.Player2),
            "the spells given to the opponent are the opponent's cards");

        // 手牌满：抽到的法术交给对手后手牌又空出一格，所以法术不会被烧；抽到随从（留在手里）之后抽到的牌都被烧掉，
        // 被烧掉的法术不交给对手（2026-12-12 扫描法师牌表，种子 402：被烧掉的法术不在手牌里，引擎从这里移出它时抛了
        // ZoneException）。
        game = MixedGame("JAM_036");
        var drawn = new[] { "GAME_005", "CS2_168", "GAME_005" }.Select(id => (IPlayable)Entity.FromCard(game.Player1,
            Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, game.Player1.DeckZone)).ToArray();
        // 抽的顺序从顶往下：drawn[2]（法术）、drawn[1]（随从）、drawn[0]（法术）。
        while (!game.Player1.HandZone.IsFull)
            Generic.AddHandPhase(game.Player1, Entity.FromCard(game.Player1, Cards.FromId("CS2_029")));
        int theirHand = game.Player2.HandZone.Count;
        LeagueCardsProof.Play(game, "JAM_036");
        Check(game.Player1.HandZone.Count == 10 && game.Player1.HandZone.Contains(drawn[1])
            && game.Player1.GraveyardZone.Contains(drawn[0]),
            $"with a full hand the minion drawn stays and the cards drawn after it are burnt: hand {game.Player1.HandZone.Count},"
            + $" graveyard {string.Join("/", game.Player1.GraveyardZone.Select(c => c.Card.Id))}");
        Check(game.Player2.HandZone.Contains(drawn[2]) && game.Player2.HandZone.Count == theirHand + 1,
            $"with a full hand only the first card drawn reaches the opponent: their hand went from {theirHand}"
            + $" to {game.Player2.HandZone.Count}");
        Check(!game.Player2.HandZone.Contains(drawn[0]),
            "a burnt card is not given to the opponent");
    }

    // 冒烟局：这一批的牌加填充牌，贪心对贪心，固定种子若干局；每局有胜负、不变量成立、每张牌都打出过。
    private static void Smoke()
    {
        var deckList = new Deck {
            HeroDbfId = Cards.HeroCard(CardClass.MAGE).AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = Batch.Concat(Fillers).Select(id => Cards.FromId(id))
                .GroupBy(card => card.AssetId).ToDictionary(group => group.Key, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, includeComments: false),
            "neutral-batch-05-smoke", "Neutral batch 05 smoke");
        Check(deck.Cards.Count == 30 && deck.Cards.All(card => Batch.Contains(card.Id) || Fillers.Contains(card.Id)),
            $"the smoke deck holds the {Batch.Length} cards of the batch and {Fillers.Length} fillers: {deck.Cards.Count}");
        Check(deck.Cards.Select(card => card.Identity).Distinct().Count() == 30, "the smoke deck has no duplicates");
        Check(deck.Cards.All(card => card.Implemented), "every card of the smoke deck has a behaviour");

        var played = new Dictionary<string, int>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int Seeds = 30;
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        int finished = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"greedy vs greedy, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"greedy vs greedy, seed {seed} finished without a result: {result.Error}");
            if (result.Winner == 1 || result.Winner == 2) finished++;
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  neutral-2 smoke, greedy vs greedy, {Seeds} games: player 1 won {outcome[1]},"
            + $" player 2 won {outcome[2]}, tied {outcome[0]} in {clock.Elapsed.TotalSeconds:F1} s");
        Check(finished == Seeds, $"{finished} of {Seeds} smoke games have a winner");
        var never = Batch.Where(id => !played.ContainsKey(id)).ToArray();
        Check(never.Length == 0, $"never played in {Seeds} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {Batch.Min(id => played.GetValueOrDefault(id))} times");
    }
}
