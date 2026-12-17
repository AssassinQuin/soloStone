using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 凯丽娅·邪魂（AV_267，引擎文件 Sets/League/AV_267.cs）：6 费 6/6 恶魔猎手传说，
// 「战吼： 变形成为你牌库中一个恶魔的6/6复制。」
// 断言：卡表数值（没有种族标签：她自己不是恶魔）；牌库唯一恶魔（虚空行者）时变成它的 6/6 复制（嘲讽照抄、费用照它当时）；
// 牌库恶魔被减费后复制按减过费的；牌库里没有恶魔战吼空过；两只恶魔随机取其一、都是 6/6、烈焰小鬼的战吼不重跑（自己英雄不掉血）；冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class AV_267Proof
{
    private const string Id = "AV_267";
    private const string Voidwalker = "CS2_065";   // 1 费 1/3 嘲讽恶魔
    private const string FlameImp = "EX1_319";     // 1 费 3/2 恶魔，战吼给自己英雄 3 点

    [GroupProof("card-AV_267")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TransformsIntoSixSixCopy();
        CostFollowsTheDeckDemon();
        NoDemonLeavesCariaAlone();
        RandomDemonBecomesSixSix();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6
            && card[GameTag.HEALTH] == 6 && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.LEGENDARY
            && card[GameTag.BATTLECRY] == 1 && card[GameTag.CARDRACE] == 0,
            $"Caria Felsoul is a 6 mana 6/6 Demon Hunter legendary with a Battlecry and no minion type: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
    }

    private static void TransformsIntoSixSixCopy()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Voidwalker), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Minion body = player.BoardZone.Single();
        Check(body.Card.Id == Voidwalker && body.AttackDamage == 6 && body.BaseHealth == 6 && body.HasTaunt
            && body.Cost == 1,
            $"Caria became a 6/6 copy of the deck's Voidwalker with its Taunt, at its cost: {body.Card.Id} {body.AttackDamage}/{body.BaseHealth}, cost {body.Cost}");
    }

    private static void CostFollowsTheDeckDemon()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Voidwalker), MechanicProof.Deck());
        var player = game.Player1;
        // 先 SetHand：恶魔可能开局被发进起手手牌（牌库顶第一张），SetHand 把它送回牌库后再找。
        MechanicProof.SetHand(player, Id);
        var demon = (Playable)player.DeckZone.Single(p => p.Card.IsRace(Race.DEMON));
        CostRules.AddModifier(demon, EffectOperator.SUB, 1);
        game.DeathProcessingAndAuraUpdate();
        Check(demon.Cost == 0, $"the deck demon is cost-reduced before the transform: cost {demon.Cost}");
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Minion body = player.BoardZone.Single();
        Check(body.Card.Id == Voidwalker && body.Cost == 0,
            $"the copy carries the demon's current cost, not the printed one: {body.Card.Id} cost {body.Cost}");
    }

    private static void NoDemonLeavesCariaAlone()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Check(!player.DeckZone.Any(p => p.Card.IsRace(Race.DEMON)), "the deck holds no demon");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Minion body = player.BoardZone.Single();
        Check(body.Card.Id == Id && body.AttackDamage == 6 && body.BaseHealth == 6,
            $"with no demon in the deck the Battlecry does nothing: board is {body.Card.Id} {body.AttackDamage}/{body.BaseHealth}");
    }

    private static void RandomDemonBecomesSixSix()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(FlameImp, Voidwalker), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Minion body = player.BoardZone.Single();
        Check((body.Card.Id == FlameImp || body.Card.Id == Voidwalker)
            && body.Card.IsRace(Race.DEMON) && body.AttackDamage == 6 && body.BaseHealth == 6,
            $"a random deck demon becomes the 6/6 copy: {body.Card.Id} {body.AttackDamage}/{body.BaseHealth}");
        Check(player.Hero.Damage == 0, $"the copy does not re-run the demon's Battlecry (Flame Imp would deal 3): hero {player.Hero.Damage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke(Id, new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) >= 0, "Caria Felsoul games finish");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
