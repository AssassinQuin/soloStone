using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 本回合作答过的、由场上实体引出的选择（Actions/AnsweredChoicesRules.cs，路线 A 0.2(a)）：每位玩家一个计数，
// 编码里单独一行。计的：激活恩佐斯（古神）、答它的技能选择和目标选择、场上随从的战吼引出的挂起选择（案卷书虫）。
// 不计的：攻击、打出手牌、英雄技能、手牌法术引出的发现（古尔丹的礼物，来源不在场上）。
// 计数是每位玩家自己的，回合结束双方清零。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
// 牌：BE_017 恩佐斯、GVG_076 自爆绵羊、CS2_200 石拳食人魔、GIFT_11 古尔丹的礼物、REV_511 案卷书虫。
internal static class AnsweredChoicesProof
{
    private const string Nzoth = "BE_017", Sheep = "GVG_076", Ogre = "CS2_200", Gift = "GIFT_11", Bibliomite = "REV_511";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static int Answered(Controller player) => player[AnsweredChoicesRules.AnsweredBoardChoices];

    [GroupProof("answered-choices")]
    internal static void Run()
    {
        BoardChoicesCount();
        HandAndAttackDoNot();
        TurnEndClears();
        Console.WriteLine("PASS answered choices: activating an Old God and answering its ability and target choices count once each,"
            + " a minion battlecry's held choice counts; an attack, a play from hand, the hero power and a hand spell's discover do not;"
            + " both players' counts clear at the end of the turn");
    }

    // 恩佐斯的激活、技能选择、目标选择：三次作答，三次计数；对方的计数不动。
    private static void BoardChoicesCount()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        Controller me = game.Player1, them = game.Player2;
        Minion nzoth = LeagueCardsProof.Summon(game, Nzoth);
        LeagueCardsProof.Summon(game, Sheep);
        Check(Answered(me) == 0 && Answered(them) == 0, "both counts start at zero");
        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating the Old God is accepted");
        Check(Answered(me) == 1, "the activation itself is one answered board choice");
        Check(Answered(them) == 0, "the other seat's count is untouched");
        IPlayable ability = MechanicProof.Answer(game, me, option => option.Card.Id == "BE_017t4");
        Check(ability != null, "Mastery of N'Zoth (BE_017t4) is among the abilities offered");
        Check(Answered(me) == 2, "answering the ability choice is the second");
        IPlayable target = MechanicProof.Answer(game, me);
        Check(target != null, "the Mastery's target choice is pending");
        Check(Answered(me) == 3, "answering the target choice is the third");
    }

    // 攻击、打出手牌、英雄技能都不计；手牌法术（古尔丹的礼物）引出的发现不计——来源不在场上；
    // 场上随从的战吼引出的挂起选择（案卷书虫）计一次。
    private static void HandAndAttackDoNot()
    {
        var game = LeagueCardsProof.NewGame(true, Sheep, Ogre);
        Controller me = game.Player1;
        Minion sheep = LeagueCardsProof.Summon(game, Sheep);
        Minion ogre = LeagueCardsProof.Summon(game.Player2, Ogre);
        sheep.IsExhausted = false;          // 刚召唤的随从还在沉睡，唤醒它才能攻击
        MechanicProof.Mana(me, 10);
        MechanicProof.SetHand(me, Gift, Bibliomite);
        PlayerTask attack = MechanicProof.Find(me, PlayerTaskType.MINION_ATTACK, sheep, ogre);
        Check(attack != null && game.Process(attack), "the attack is accepted");
        Check(Answered(me) == 0, "an attack is not a choice raised by a board entity");

        PlayerTask cast = MechanicProof.Find(me, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(me, Gift));
        Check(cast != null && game.Process(cast), "casting the hand spell is accepted");
        MechanicProof.Answer(game, me);
        Check(Answered(me) == 0, "a hand spell's discover is not counted (its source is not on the board)");

        // 技能位上的技能以 0 号 offered，任务的 Source 是空的：按类型找（见 AGENTS.md 的坑）。
        PlayerTask power = me.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(power != null && game.Process(power), "the hero power is accepted");
        Check(Answered(me) == 0, "the hero power is not counted");

        PlayerTask play = MechanicProof.Find(me, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(me, Bibliomite));
        Check(play != null && game.Process(play), "playing the minion is accepted");
        Check(Answered(me) == 0, "the play itself is not counted");
        IPlayable shuffled = MechanicProof.Answer(game, me);
        Check(shuffled != null, "the battlecry's held choice is pending");
        Check(Answered(me) == 1, "answering a board minion's battlecry choice is counted");
    }

    private static void TurnEndClears()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        Controller me = game.Player1, them = game.Player2;
        Minion nzoth = LeagueCardsProof.Summon(game, Nzoth);
        LeagueCardsProof.Summon(game, Sheep);    // 操纵要有带亡语的友方随从可指，先摆一只
        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating the Old God is accepted");
        Check(Answered(me) == 1, "the count holds during the turn");
        MechanicProof.Answer(game, me, option => option.Card.Id == "BE_017t4");   // 技能选择挂着的时候回合结束不了，先答掉
        Check(Answered(me) == 2, "the ability answer adds one more");
        MechanicProof.Answer(game, me);          // 操纵的目标选择也答掉
        Check(Answered(me) == 3, "the target answer adds one more");
        MechanicProof.EndTurn(me);
        Check(Answered(me) == 0 && Answered(them) == 0, "the turn's end clears both players' counts");
    }
}
