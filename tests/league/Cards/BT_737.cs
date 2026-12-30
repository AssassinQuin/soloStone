// 玛维·影歌（BT_737，引擎文件 Sets/League/BT_737.cs）的逐卡证明：卡表数值、卡面文本、出牌条件
// （要随从目标、目标敌我不限）、敌方目标当场休眠（剩 2 回合、不可触碰、她自己没事）、一整轮后剩 1、
// 第二整轮开始醒来、友方目标照睡、目标必须是随从、末尾冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class MaievShadowsongProof
{
    private const string Id = "BT_737";

    [GroupProof("card-BT_737")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        EnemyTargetSleepsTwoTurns();
        FriendlyTargetAlsoSleeps();
        TargetMustBeAMinion();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            $"Maiev Shadowsong is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} neutral legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY)
            && card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET)
            && !card.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET)
            && !card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET),
            "the battlecry needs a minion target, friendly or enemy alike");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Choose a minion. It goes Dormant for 2 turns."), $"its text: {text}");
    }

    // 敌方目标当场睡着（剩 2 回合、不可触碰）；玛维自己不睡、不掉血；一整轮后剩 1；
    // 第二整轮开始（目标控制方的回合开始各减 1）醒来，醒来后可被打。
    private static void EnemyTargetSleepsTwoTurns()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        var maiev = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(boar.IsDormant && DormantRules.TurnsRemaining(boar) == 2 && boar[GameTag.UNTOUCHABLE] == 1,
            $"the chosen enemy minion is dormant with 2 turns remaining: {DormantRules.TurnsRemaining(boar)}");
        Check(!maiev.IsDormant && maiev.Health == 3 && maiev.AttackDamage == 4,
            "Maiev herself stays awake as a 4/3");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(boar.IsDormant && DormantRules.TurnsRemaining(boar) == 1,
            $"one full round passed, 1 turn remaining: {DormantRules.TurnsRemaining(boar)}");

        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(!boar.IsDormant && boar[GameTag.UNTOUCHABLE] == 0,
            "the minion woke at the start of its controller's second next turn");
        Check(boar.Zone == foe.BoardZone && boar.AttackDamage == 1 && boar.Health == 1,
            $"it is back as a plain 1/1: {boar.AttackDamage}/{boar.Health}");
    }

    // 友方目标照睡：战吼不限敌我。
    private static void FriendlyTargetAlsoSleeps()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), raptor);
        Check(raptor.IsDormant && DormantRules.TurnsRemaining(raptor) == 2,
            $"the chosen friendly minion is dormant too: {DormantRules.TurnsRemaining(raptor)}");
    }

    // 目标必须是随从：出牌选项里没有空目标，也没有英雄目标。
    private static void TargetMustBeAMinion()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var options = MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id));
        Check(options.Length > 0 && options.All(t => t.Target is Minion),
            $"every play option targets a minion ({options.Length} options)");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("maiev-shadowsong", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Maiev Shadowsong was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
