// 麦迪文的胜利（CATA_308，登记在 CATACLYSM/MedivhsTriumph.cs 套件模块——不挂单卡文件，本 proof 只锚定行为）：
// 5 费牧师法术「对所有随从造成 4 点伤害；如果你控制着传说牌，本牌的法力值消耗为（1）点」。
// 取证结论（重核探针局 26 次施放后）：「恒定 1 费」的控告不成立——「场面全空仍 1 费」的样本全是英雄装着
// 传说武器 SCH_259（ControlsLegendary 的武器分支）或流光之赐的圣盾保住了传说随从；AdaptiveCostEffect 是
// Variable 型，每次 AuraUpdate 都重估条件、没有锁存。下面「传说死掉费用回 5」一段就是控告情形的回归闸。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class CATA_308Proof
{
    private const string Id = "CATA_308";
    private const string Sphere = "SCH_259";

    [GroupProof("card-CATA_308")]
    internal static void Run()
    {
        // 套件模块登记的卡不走 LeagueVersions（那是 [LeagueCard] 的账）：查 Implemented 和 ByDbfId（BE_721 先例）。
        Check(Cards.FromId(Id).Implemented, "CATA_308 has its behaviour on its one definition");
        Check(EffectModules.ByDbfId.TryGetValue(123570, out var module) && module == Id,
            "CATA_308 is registered exactly once, by dbfId from the Cataclysm set module");
        Numbers();
        FullPriceOnAnEmptyBoard();
        LegendOnBoardCostsOneAndItsDeathReturnsFive();
        LegendaryWeaponCostsOne();
        DealsFourToAllMinions();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Class == CardClass.PRIEST && card.Cost == 5,
            $"Medivh's Triumph is a 5 mana priest spell: {card.Cost} mana, {card.Class}");
    }

    private static void FullPriceOnAnEmptyBoard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Id).Cost == 5,
            $"no legend anywhere: the spell stays at its printed 5 (got {MechanicProof.InHand(player, Id).Cost})");
    }

    // 控告情形的回归闸：传说随从上场 1 费、被杀掉（死亡结算+光环重估后）回 5 费——锁存了的实现会在这一段红。
    private static void LegendOnBoardCostsOneAndItsDeathReturnsFive()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        Minion legend = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        legend[GameTag.ELITE] = 1;
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Id).Cost == 1,
            $"an ELITE minion on the board sets the cost to 1 (got {MechanicProof.InHand(player, Id).Cost})");
        MechanicProof.Damage(game, legend, 100);
        Check(legend.Zone == player.GraveyardZone && MechanicProof.InHand(player, Id).Cost == 5,
            $"the legend dying returns the cost to 5: graveyard {legend.Zone == player.GraveyardZone}, cost {MechanicProof.InHand(player, Id).Cost}");
    }

    // 探针局里「场面全空仍 1 费」的真实解释：英雄装着传说武器（SCH_259）也算「控制着传说牌」。
    private static void LegendaryWeaponCostsOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Sphere);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.InHand(player, Id).Cost == 5, "the spell reads 5 before the weapon is equipped");
        MechanicProof.Play(player, MechanicProof.InHand(player, Sphere));
        Check(player.Hero.Weapon?.Card.Id == Sphere && MechanicProof.InHand(player, Id).Cost == 1,
            $"a legendary weapon in play sets the cost to 1 (weapon {player.Hero.Weapon?.Card.Id}, cost {MechanicProof.InHand(player, Id).Cost})");
    }

    private static void DealsFourToAllMinions()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        var ours = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        var theirs = LeagueCardsProof.Summon(foe, MechanicProof.Ogre);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);                     // 场上无传说=5 费原价，T1 的 1 个水晶不够打
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(ours.Damage == 4 && theirs.Damage == 4 && wisp.Damage == 4 && wisp.Zone == player.GraveyardZone,
            $"the cast deals 4 to every minion on both sides (ours {ours.Damage}, theirs {theirs.Damage}, wisp {wisp.Damage})");
        Check(player.Hero.Damage == 0 && foe.Hero.Damage == 0, "the heroes are untouched");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
