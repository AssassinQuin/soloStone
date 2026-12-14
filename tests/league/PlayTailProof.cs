using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 普通战吼开出选择时，打出阶段的收尾（打出后触发、FinishCardPlay 的连击计数、腐化推进）等答案——
// Actions/PlayTailRules.cs（2026-12-14）：决策战吼和法术本来就有这道闸，惬意的沃金（VAC_957）这路
// 普通战吼没有，大任务线牧师的追寻指归（SW_433）进度配方在打出的触发里跟着跑，撞上还挂着的
// 沃金选择抛了 "Cannot start a suspendable effect over an existing choice"（六局，追踪表问题清单）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class PlayTailProof
{
    private const string Voljin = "VAC_957";
    private const string Quest = "SW_433";
    private const string TwoCost = MechanicProof.Raptor;   // CS2_172 血沼迅猛龙，2 费 3/2（查过卡表）
    private const string ThreeCost = "CS2_118";            // 岩浆暴怒者，3 费 5/1
    private const string FourCost = MechanicProof.Taunt;   // 石槌保卫者，4 费 3/5 嘲讽
    private const string Dummy = "CS2_120";                // 沼泽爬行者，2 费 2/3

    [GroupProof("play-tail-choice")]
    internal static void Run()
    {
        TheTailWaitsForTheBattlecryChoice();
        TheQuestlineRecipeRunsAfterTheTail();
    }

    // 打出惬意的沃金：它自己的选择挂着时收尾没跑（连击还没立、互换附魔还没挂、打出计数没涨）；
    // 答完选择，收尾一次跑完（互换生效、连击立起来、打出计数 1）。
    private static void TheTailWaitsForTheBattlecryChoice()
    {
        var game = NewGame();
        var player = game.Player1;
        var mine = Summon(player, TwoCost);            // 3/2
        var theirs = Summon(opponent(game), Dummy);    // 2/3
        MechanicProof.SetHand(player, Voljin);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Voljin), mine);
        Check(player.Choice != null && MechanicProof.PendingOptions(game, player) == 2,
            $"Vol'jin's own choice is open with two offers: {MechanicProof.PendingOptions(game, player)}");
        Check(!player.IsComboActive && player.NumOptionsPlayedThisTurn == 0,
            $"the play tail is held while the choice is open: combo {player.IsComboActive}, plays {player.NumOptionsPlayedThisTurn}");
        Check(mine.AppliedEnchantments?.Count != 1, "the swap is not applied yet");
        MechanicProof.Answer(game, player, p => p.Id == theirs.Id);
        Check(mine.AttackDamage == 2 && mine.Health == 3 && theirs.AttackDamage == 3 && theirs.Health == 2,
            $"the swap landed after the answer: mine {mine.AttackDamage}/{mine.Health}, theirs {theirs.AttackDamage}/{theirs.Health}");
        Check(player.IsComboActive && player.NumOptionsPlayedThisTurn == 2,
            $"the tail finished with the answer: combo {player.IsComboActive}, plays {player.NumOptionsPlayedThisTurn}"
            + " (the answer itself counts as an option played, then the held play counts its own)");
        Check(player.BoardZone.Any(m => m.Card.Id == Voljin), "Vol'jin is in play and the game moved on with no crash");
    }

    // 崩局的原样：任务线在任务位，沃金的战吼选择还挂着——进度配方（一个 SuspendableTask）不许在
    // 这时候跑。答完沃金的选择收尾才跑（进度数上沃金的 3 费），之后 4 费凑满一段：下一段装进任务位、
    // 当场开「从你的牌库中发现」。
    private static void TheQuestlineRecipeRunsAfterTheTail()
    {
        var game = NewGame();
        var player = game.Player1;
        var theirs = Summon(opponent(game), Dummy);
        MechanicProof.SetHand(player, Quest, TwoCost, ThreeCost, Voljin, FourCost);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Quest));
        var stage1 = player.SecretZone.Single(q => q.Card.Id == Quest);
        Check(stage1[GameTag.QUEST_PROGRESS] == 0, $"the questline is installed at 0/3: {stage1[GameTag.QUEST_PROGRESS]}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, TwoCost));
        Check(stage1[GameTag.QUEST_PROGRESS] == 1, $"the 2-cost card counts: progress {stage1[GameTag.QUEST_PROGRESS]}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Voljin), theirs);
        Check(player.Choice != null, "Vol'jin's choice is open");
        Check(stage1[GameTag.QUEST_PROGRESS] == 1,
            $"the stage recipe has not run over the open choice: progress {stage1[GameTag.QUEST_PROGRESS]} (Vol'jin's 3 cost uncounted)");
        MechanicProof.Answer(game, player, p => p.Id == TwoCostOwner(game, player, TwoCost));
        Check(stage1[GameTag.QUEST_PROGRESS] == 2,
            $"after the answer the tail counted Vol'jin's 3 cost: progress {stage1[GameTag.QUEST_PROGRESS]}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, FourCost));
        var stage2 = player.SecretZone.SingleOrDefault(q => q.Card.Id == "SW_433t");
        Check(stage1.Zone == player.GraveyardZone && stage2 != null && stage2[GameTag.QUEST_PROGRESS] == 0
            && stage2[GameTag.QUEST_PROGRESS_TOTAL] == 2,
            $"the 4-cost card completed the stage: the next one is installed at {stage2[GameTag.QUEST_PROGRESS]}/{stage2[GameTag.QUEST_PROGRESS_TOTAL]}");
        Check(MechanicProof.PendingOptions(game, player) == 1, $"the stage reward discovers from the deck: {MechanicProof.PendingOptions(game, player)} offer(s)");
        int hand = player.HandZone.Count;
        MechanicProof.Answer(game, player);
        Check(player.HandZone.Count == hand + 1, "the discovered deck card joined the hand");
    }

    private static int TwoCostOwner(Game game, Controller player, string id) =>
        player.BoardZone.First(m => m.Card.Id == id).Id;

    // 双方牧师（HERO_09），照 LeaguePriest2Proof 的开局。
    private static Game NewGame()
    {
        var deck = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.PRIEST,
            Player1Deck = deck.ToList(), Player2Deck = deck.ToList() });
        game.StartGame();
        return game;
    }

    private static Controller opponent(Game game) => game.Player2;

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
