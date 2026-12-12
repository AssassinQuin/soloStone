using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 快速射击（Actions/KeywordRules 的 Quickdraw）的规则，一条一个场景；规则出处写在 KeywordRules 的说明里，最后一段是冒烟局。
// 用热浪来袭（WW_377）看：快速射击时打所有敌人，不是的时候打一个敌方随从和它的相邻随从。换牌换进来的算先手第一回合，这一条没有场景
// （这里的对局都跳过换牌），写在 KeywordRules.OnHandEntry 的说明里。卡自己的数值在 tests/league/Cards/WW_377.cs。
internal static class QuickdrawProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private const string Heat = "WW_377";

    [GroupProof("quickdraw")]
    internal static void Run()
    {
        DrawnThisTurn();
        OpeningHandDoesNotCount();
        DrawnOnTurnOneCounts();
        HeldFromAnEarlierTurn();
        DrawnAgainCounts();
        CastByAnEffectDoesNotCount();
        NoEnemyMinion();
        Smoke();
    }

    private static Minion[] EnemyBoard(Controller enemy) => new[] {
        LeagueCardsProof.Summon(enemy, MechanicProof.Ogre), LeagueCardsProof.Summon(enemy, MechanicProof.Ogre), LeagueCardsProof.Summon(enemy, MechanicProof.Ogre)
    };

    // 这一回合抽到的：快速射击，对每个敌人各 2 点，不出目标。
    private static void DrawnThisTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var board = EnemyBoard(game.Player2);
        MechanicProof.SetHand(player);
        LeagueCardsProof.PutOnTop(player, Heat);
        Generic.Draw(player);
        var heat = MechanicProof.InHand(player, Heat);
        Check(KeywordRules.EnteredHandThisTurn(heat), "a card drawn this turn entered the hand this turn");
        MechanicProof.Mana(player, 10);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, heat);
        Check(options.Length == 1 && options[0].Target == null, $"Quickdraw: the card is offered once, without a target ({options.Length} options)");
        MechanicProof.Play(player, heat);
        Check(game.Player2.Hero.Health == 28 && board.All(m => m.Damage == 2),
            $"Quickdraw: 2 damage to every enemy: hero {game.Player2.Hero.Health}, minions {string.Join("/", board.Select(m => m.Damage))}");
    }

    // 开局发起来的手牌不算。
    private static void OpeningHandDoesNotCount()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Heat), MechanicProof.Deck());
        var player = game.Player1;
        var board = EnemyBoard(game.Player2);
        var heat = MechanicProof.InHand(player, Heat);
        Check(game.Turn == 1 && player.HandZone.Count == 4, $"set up: turn {game.Turn}, {player.HandZone.Count} cards in hand");
        Check(!KeywordRules.EnteredHandThisTurn(heat), "a card from the opening hand did not enter the hand this turn");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, heat, board[0]);
        Check(game.Player2.Hero.Health == 30 && board[0].Damage == 2 && board[1].Damage == 2 && board[2].Damage == 0,
            "on turn one the opening-hand card is not Quickdraw: it hits its target and the neighbours only");
    }

    // 第一回合的正常抽牌算。
    private static void DrawnOnTurnOneCounts()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Wisp, MechanicProof.Wisp, MechanicProof.Wisp, Heat), MechanicProof.Deck());
        var player = game.Player1;
        var board = EnemyBoard(game.Player2);
        var heat = MechanicProof.InHand(player, Heat);
        Check(KeywordRules.EnteredHandThisTurn(heat), "the card drawn on turn one entered the hand this turn");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, heat);
        Check(game.Player2.Hero.Health == 28 && board.All(m => m.Damage == 2), "the turn-one draw is Quickdraw: every enemy takes 2");
    }

    // 上回合就在手里的不算：必须选目标。
    private static void HeldFromAnEarlierTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var board = EnemyBoard(game.Player2);
        MechanicProof.SetHand(player, Heat);
        var heat = MechanicProof.InHand(player, Heat);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(game.Turn == 3 && !KeywordRules.EnteredHandThisTurn(heat), $"set up: turn {game.Turn}, the card is from an earlier turn");
        MechanicProof.Mana(player, 10);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, heat);
        Check(options.Length > 0 && options.All(t => t.Target != null), "not Quickdraw: every play of the card has a target");
        Check(!game.Process(PlayCardTask.Any(player, heat)), "not Quickdraw: a play without a target is rejected while an enemy minion is there");
        MechanicProof.Play(player, heat, board[0]);
        Check(game.Player2.Hero.Health == 30 && board[0].Damage == 2 && board[1].Damage == 2 && board[2].Damage == 0,
            $"not Quickdraw: 2 damage to the target and its neighbours: hero {game.Player2.Hero.Health}, minions {string.Join("/", board.Select(m => m.Damage))}");
    }

    // 离开手牌再回来（这里是洗回牌库再抽到），这一回合进了手牌就算。
    private static void DrawnAgainCounts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var board = EnemyBoard(game.Player2);
        MechanicProof.SetHand(player, Heat);
        var heat = MechanicProof.InHand(player, Heat);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Generic.ShuffleIntoDeck(player, null, heat);
        Generic.Draw(player, player.DeckZone.ToList().IndexOf(heat));
        Check(heat.Zone.Type == Zone.HAND && KeywordRules.EnteredHandThisTurn(heat), "drawn back this turn it entered the hand this turn");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, heat);
        Check(game.Player2.Hero.Health == 28 && board.All(m => m.Damage == 2), "it is Quickdraw again: every enemy takes 2");
    }

    // 由效果施放的不算：没有「从手里打出」。
    private static void CastByAnEffectDoesNotCount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var board = EnemyBoard(game.Player2);
        MechanicProof.SetHand(player);
        LeagueCardsProof.PutOnTop(player, Heat);
        Generic.Draw(player);
        var heat = MechanicProof.InHand(player, Heat);
        Check(KeywordRules.EnteredHandThisTurn(heat) && !KeywordRules.Quickdraw(heat), "it entered the hand this turn, and no hand play is in progress");
        Generic.CastSpell(player, game, (Spell)heat, board[0], 0);
        Check(game.Player2.Hero.Health == 30 && board[0].Damage == 2 && board[1].Damage == 2 && board[2].Damage == 0,
            "cast by an effect is not Quickdraw: only the target and its neighbours are hit");
    }

    // 不是快速射击、对面又没有随从：没有目标可选，照常能打出，什么都不伤害。
    private static void NoEnemyMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Heat);
        var heat = MechanicProof.InHand(player, Heat);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, heat);
        Check(heat.Zone.Type != Zone.HAND && game.Player2.Hero.Health == 30, "with no enemy minion the non-Quickdraw card is played without a target and does nothing");
    }

    // 冒烟：热浪来袭加经典牌，贪心策略打对镜子。局局打完，热浪被打出过。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("quickdraw", new[] { Heat }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Heat) > 0, "Heat Wave was played");
    }
}
