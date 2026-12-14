using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 活体法力（UNG_111，基础卡表的法力水晶账）：拆掉 min(永久水晶数，场面空位) 颗水晶、召唤等量 2/2 树人；
// 水晶里花掉的部分跟着拆，UsedMana 的底是 0（2026-12-14 修的溢出：6 水晶本回合花 5、拆 6 颗时 UsedMana
// 记成 −1，0 水晶还剩 1 点法力可以出牌——奇迹德对局，追踪表问题清单）。wiki 的 Living Mana 页
// （2026-12-14 下载原页读过）：效果只动永久水晶，临时法力（幸运币、激活）剩下多少还是多少；
// 树人死亡（战斗杀掉，不是回合结束）才由亡语还一颗空水晶。检查信息用英文：有些 Windows 终端会把
// 中文输出显示成乱码。
internal static class LivingManaProof
{
    private const string Id = "UNG_111";
    private const string Treant = "UNG_111t1";

    [GroupProof("living-mana")]
    internal static void Run()
    {
        TheSpentPartDoesNotUnderflow();
        TemporaryManaSurvivesAndFullCrystalsAreLostWithTheTreants();
    }

    // 6 颗水晶本回合花 5，打出活体法力（5 费）：水晶清零、法力清零、场上 6 只树人；
    // 杀一只树人得一颗空水晶（还剩 0 点），下回合开始回成 1 点。
    private static void TheSpentPartDoesNotUnderflow()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BaseMana == 0 && player.RemainingMana == 0 && player.UsedMana == 0,
            $"no phantom mana after the crystals are gone: {player.RemainingMana} left of {player.BaseMana} crystals, used {player.UsedMana}");
        var treants = player.BoardZone.Where(m => m.Card.Id == Treant).ToList();
        Check(treants.Count == 6,
            $"min(permanent crystals, board space) treants are up: {treants.Count} of {player.BaseMana} crystals");
        MechanicProof.Damage(game, treants[0], 2);
        game.DeathProcessingAndAuraUpdate();
        Check(player.BaseMana == 1 && player.RemainingMana == 0,
            $"a dead treant's empty crystal is unusable this turn: {player.RemainingMana} left of {player.BaseMana} crystals");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(player.BaseMana == 2 && player.RemainingMana == 2,
            $"at the next turn start the empty crystal grows by the turn's own crystal: {player.RemainingMana} left of {player.BaseMana}");
    }

    // 10 颗水晶加幸运币（11 点）打出活体法力（5 费）：先花币上的 1 点临时法力再花 4 颗满水晶；
    // 场面只放得下 7 只树人，拆的是 7 颗水晶（花掉的 4 颗在内），剩下 3 颗满水晶；
    // 被拆掉的 2 颗满水晶的法力就是丢了，树人死亡才回得来。wiki（2026-12-14 原页）：效果只数永久水晶，
    // 临时法力不参与拆的算术——但法术自己的费用该花临时法力还是先花临时法力（真实游戏的付账顺序）。
    private static void TemporaryManaSurvivesAndFullCrystalsAreLostWithTheTreants()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, "GAME_005");   // 幸运币（引擎发给后手的就是这张，ReplayCapture.EngineCoinId）
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, "GAME_005"));
        Check(player.TemporaryMana == 1 && player.RemainingMana == 11, $"the coin gave 1 temporary mana: {player.RemainingMana}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var treants = player.BoardZone.Where(m => m.Card.Id == Treant).ToList();
        Check(treants.Count == 7, $"the board caps the treants at 7: {treants.Count}");
        Check(player.BaseMana == 3 && player.TemporaryMana == 0 && player.RemainingMana == 3 && player.UsedMana == 0,
            $"the coin paid the spell's cost first; 3 full crystals survive the transform: {player.RemainingMana} left of {player.BaseMana}, used {player.UsedMana}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
