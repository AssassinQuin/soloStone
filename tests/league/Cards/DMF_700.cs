using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 异变轮转（DMF_700，引擎文件 Sets/League/DMF_700.cs）：1 费萨满法术，「随机将所有随从变形成为法力值
// 消耗相同的随从。」
// 一张牌一组断言：有行为、卡表数值、两边的板都变且新随从费用与原来相同、按「当前费用」变形
// （费用被减过的随从变出的是减费后的那一档）、场上人数不变、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RevolveProof
{
    private const string Id = "DMF_700";

    [GroupProof("card-DMF_700")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TransformsBothBoardsAtTheSameCost();
        TransformsByTheCurrentCost();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card.Class == CardClass.SHAMAN
            && card.Rarity == Rarity.COMMON,
            $"Revolve is a 1 mana Shaman common spell: {card.Cost} mana");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(text.Contains("Transform all minions into random ones with the same Cost."), $"its text: {text}");
    }

    // 两边的板都变：我的奥克（6 费）+ 小精灵（0 费）、对方迅猛龙（2 费），各自变出同费的随从。
    private static void TransformsBothBoardsAtTheSameCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        var raptor = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Damage(game, ogre, 1);
        MechanicProof.Damage(game, raptor, 1);
        Check(new[] { ogre.Cost, wisp.Cost, raptor.Cost }.SequenceEqual(new[] { 6, 0, 2 }),
            "the setup costs are 6, 0 and 2");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));

        var mine = player.BoardZone.ToArray();
        var theirs = foe.BoardZone.ToArray();
        Check(mine.Length == 2 && theirs.Length == 1, $"the boards kept their sizes: {mine.Length} and {theirs.Length}");
        Check(mine.Select(m => m.Cost).OrderBy(c => c).SequenceEqual(new[] { 0, 6 }),
            $"my minions came back at the same costs: {string.Join(", ", mine.Select(m => m.Cost))}");
        Check(theirs[0].Cost == 2, $"the enemy minion came back at the same cost: {theirs[0].Cost}");
        // 变形在引擎里是「就地换卡」（TransformTask 走 Generic.ChangeEntity，实体号保留）：
        // 「确实变了、不是没动过」看的是随身伤害被清掉（变形重置到新卡的裸数值，Minion.ResetAttributes）。
        Check(mine[0].Id == ogre.Id && mine[1].Id == wisp.Id && theirs[0].Id == raptor.Id,
            "the transform runs in place: each board slot keeps its entity id");
        Check(ogre.Damage == 0 && raptor.Damage == 0,
            "the minions were transformed, not left alone: the damage they carried was cleared");
    }

    // 按「当前费用」变形：奥克被减 5 费（6 → 1），变出的是 1 费那一档（PITFALLS 批 05 的裁定）。
    private static void TransformsByTheCurrentCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        game.DeathProcessingAndAuraUpdate();
        CostRules.AddModifier(ogre, EffectOperator.SUB, 5);
        game.DeathProcessingAndAuraUpdate();
        Check(ogre.Cost == 1, $"the cost reduction landed: the Ogre now costs {ogre.Cost}");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 1);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var replacement = player.BoardZone.Single();
        Check(replacement.Id == ogre.Id && replacement.Card.Cost == 1,
            $"the Ogre's slot was transformed in place to the cost-1 tier: {replacement.Card.Id} costs {replacement.Card.Cost}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("revolve", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Revolve was played in the smoke games");
        Console.WriteLine("  Revolve was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
