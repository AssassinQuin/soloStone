using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 回合开始的序列会等一个待回答的选择（Actions/TurnStartChoiceRules）的规则场景。今天只有感知宝珠（Sets/League/SCH_259.cs）
// 在回合开始时出选择，样本就用它；卡牌自己的文本在 Cards/SCH_259.cs。目标牌的样本是天启四骑士的「饥荒」（BE_090t1，Kithix.cs）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TurnStartChoiceProof
{
    private const string Sphere = "SCH_259", NewFate = "SCH_259t", Famine = "BE_090t1";

    [GroupProof("turn-start-choice")]
    internal static void Run()
    {
        TheDrawWaitsForTheChoice();
        TheAnswerGoesOnWithTheDraw();
        TheObjectivesAndTheChoice();
        ResumedFromTheObjectivesStage();
        AnEmptyDeckIsNotAChoice();
    }

    // 回合开始时出了选择：序列停在抽牌之前。牌没抽，选项是「牌库顶那张」和「新的命运」，阶段记在触发那一段。
    private static void TheDrawWaitsForTheChoice()
    {
        var (game, player, _) = Equipped();
        MechanicProof.EndTurn(player);
        int hand = player.HandZone.Count, deck = player.DeckZone.Count;
        string top = player.DeckZone.TopCard.Card.Id;
        MechanicProof.EndTurn(game.Player2);
        Check(game.CurrentPlayer == player && game.Step == Step.MAIN_START_TRIGGERS, $"the turn stops before its draw: step {game.Step}");
        Check(player.HandZone.Count == hand && player.DeckZone.Count == deck, "no card is drawn while the choice is open");
        Check(game.TurnStartWaiting == TurnStartChoiceRules.Triggers, $"the sequence waits in the triggers, stage {game.TurnStartWaiting}");
        var offers = Offers(game, player);
        Check(offers.Length == 2 && offers[0] == top && offers[1] == NewFate, $"the choice offers the top card and A New Fate: {string.Join(", ", offers)}");
        Check(player.Hero.Weapon?.Durability == 4, "asking costs no Durability");
    }

    // 答完以后：抽牌跟上，阶段清掉，触发没有再跑一遍（没有第二个选择，新的命运只被摆出来过一次）。
    private static void TheAnswerGoesOnWithTheDraw()
    {
        var (game, player, _) = Equipped();
        MechanicProof.EndTurn(player);
        string top = player.DeckZone.TopCard.Card.Id;
        MechanicProof.EndTurn(game.Player2);
        Offers(game, player);
        MechanicProof.Answer(game, player, p => p.Card.Id == top);
        Check(game.Step == Step.MAIN_ACTION && game.TurnStartWaiting == 0,
            $"the turn goes on to its action step: step {game.Step}, stage {game.TurnStartWaiting}");
        Check(player.HandZone.Count == 1 && player.HandZone[0].Card.Id == top, "the turn's draw follows the answer");
        Check(MechanicProof.PendingOptions(game, player) == 0, "the triggers do not run a second time: no choice opens again");
        Check(Fates(game) == 1, $"A New Fate was offered exactly once: {Fates(game)} entities");
    }

    // 目标牌和出选择的触发在同一个回合开始里：目标牌先走一下，选择等着，答完抽牌，目标牌没有多走。
    private static void TheObjectivesAndTheChoice()
    {
        var (game, player, _) = Equipped();
        var famine = ObjectiveRules.Install((Spell)Entity.FromCard(player, Cards.FromId(Famine)));
        var foe = game.Player2;
        MechanicProof.EndTurn(player);
        string top = player.DeckZone.TopCard.Card.Id;
        MechanicProof.EndTurn(foe);
        Check(game.Step == Step.MAIN_START_TRIGGERS && famine[GameTag.QUEST_PROGRESS] == 1,
            $"the objective ticks once before the choice waits: progress {famine[GameTag.QUEST_PROGRESS]}, step {game.Step}");
        int hand = player.HandZone.Count;
        MechanicProof.Answer(game, player, p => p.Card.Id == top);
        Check(famine[GameTag.QUEST_PROGRESS] == 1 && game.Step == Step.MAIN_ACTION && player.HandZone.Count == hand + 1,
            $"after the answer the objective has not ticked again ({famine[GameTag.QUEST_PROGRESS]}) and the draw follows");
        // 答完以后目标牌那一段再被问一遍（从「目标牌」阶段接着走时就是这样）：走过的那张自己跳过。
        Check(ObjectiveRules.Start(player) && famine[GameTag.QUEST_PROGRESS] == 1,
            $"asked again, the objectives skip the one that already ticked: progress {famine[GameTag.QUEST_PROGRESS]}");
        // 下一个己方回合：饥荒走完第二下进墓地，宝珠再问一次，这时还没抽牌。
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(famine.Zone == player.GraveyardZone && Offers(game, player).Length == 2 && game.Step == Step.MAIN_START_TRIGGERS,
            $"the next turn: the objective finishes (zone {famine.Zone?.Type}) and the weapon asks again before the draw: step {game.Step}");
        int before = player.HandZone.Count;
        MechanicProof.Answer(game, player);
        Check(game.Step == Step.MAIN_ACTION && player.HandZone.Count == before + 1 && Fates(game) == 2, "one choice per turn start, one draw after each");
    }

    // 阶段记成「目标牌」时，答完以后序列从目标牌接着往下走：目标牌再问一遍（走过的那几张自己跳过），然后是触发。
    // 目标牌自己出选择的那种停顿今天没有卡能摆出来（登记的十张目标牌，走的时候都不出选择），这里把阶段人为改成「目标牌」：
    // 触发其实已经跑过了，所以接着走的时候宝珠会再问一次——阶段说「触发还没跑」，它就跑。
    private static void ResumedFromTheObjectivesStage()
    {
        var (game, player, _) = Equipped();
        MechanicProof.EndTurn(player);
        string top = player.DeckZone.TopCard.Card.Id;
        MechanicProof.EndTurn(game.Player2);
        Offers(game, player);
        game.TurnStartWaiting = TurnStartChoiceRules.Objectives;
        MechanicProof.Answer(game, player, p => p.Card.Id == top);
        Check(game.Step == Step.MAIN_START_TRIGGERS && game.TurnStartWaiting == TurnStartChoiceRules.Triggers
            && Offers(game, player).Length == 2 && Fates(game) == 2 && player.HandZone.Count == 0,
            $"from the objectives stage the answer goes on through the triggers, and the draw still waits: step {game.Step}, {Fates(game)} offers");
        MechanicProof.Answer(game, player);
        Check(game.Step == Step.MAIN_ACTION && game.TurnStartWaiting == 0 && player.HandZone.Count == 1,
            $"then the turn's start finishes: step {game.Step}, hand {player.HandZone.Count}");
    }

    private static void AnEmptyDeckIsNotAChoice()
    {
        var (game, player, _) = Equipped();
        while (player.DeckZone.Count > 0) player.DeckZone.Draw();
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(game.Step == Step.MAIN_ACTION && game.TurnStartWaiting == 0 && MechanicProof.PendingOptions(game, player) == 0,
            $"an empty deck poses no choice: step {game.Step}");
        Check(player.Hero.Damage == 1, $"the turn's draw is the usual fatigue instead: damage {player.Hero.Damage}");
        Check(player.Hero.Weapon?.Durability == 4, "the weapon keeps its Durability");
    }

    // 新开一局，给一号玩家装上感知宝珠（法力摆满，手牌只留它）。返回 (game, player, weapon)。牌库顶是哪张到现场再读：
    // 换手牌会把开局发到的牌挪到牌库底。
    private static (Game Game, Controller Player, Weapon Weapon) Equipped()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Raptor, MechanicProof.Ogre), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Sphere);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Sphere));
        var weapon = player.Hero.Weapon;
        Check(weapon?.Card.Id == Sphere, "Sphere of Sapience is equipped");
        return (game, player, weapon);
    }

    private static string[] Offers(Game game, Controller player)
    {
        var pending = game.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options);
        Check(pending != null, "a decision is pending for " + player.Name);
        return pending.Options.Select(o => game.IdEntityDic[o.EntityId].Card.Id).ToArray();
    }

    private static int Fates(Game game) => game.IdEntityDic.Values.OfType<Spell>().Count(p => p.Card.Id == NewFate);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
