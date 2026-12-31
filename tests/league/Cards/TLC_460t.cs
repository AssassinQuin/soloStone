// 源生之石（TLC_460t，dbf 118191，引擎文件 Sets/League/TLC_460t.cs）：3 费 0/8 武器，
// 任务 禁忌序列（TLC_460，dbf 118183，1 费，发现 8 张牌）的奖励。一组断言：登记一次、卡表数值、
// 八次发现完成任务发奖励进手、装备 0/8、每次发现恰好把其余选项打出并失去 1 点耐久、
// 最后一次耐久归 0 即毁、毁后不再打出。发现供选的牌每场摆成固定的三张，池子不参与。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

internal static class OriginStoneProof
{
    private const string Id = "TLC_460t";
    private const string Quest = "TLC_460";

    [GroupProof("card-TLC_460t")]
    internal static void Run()
    {
        Registered();
        Numbers();
        QuestRewardReachesTheHand();
        EachDiscoverPlaysTheOtherOptionsAndSpendsOneDurability();
        TheLastChargeDestroysTheStone();
        WithoutTheStoneNothingIsPlayed();
    }

    private static void Registered()
    {
        MechanicProof.Registered(Id);
        Check(QuestDefinition.TryGet(118183, out var definition) && definition.RewardCardId == Id
            && definition.RewardKind == QuestRewardKind.CardToHand,
            "the quest TLC_460 declares this stone as its CardToHand reward");
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 3
            && card[GameTag.ATK] == 0 && card[GameTag.DURABILITY] == 8,
            $"the Origin Stone is a 3 mana 0/8 weapon: cost {card.Cost}, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
        Check(!card.Collectible, "the reward weapon is not collectible");
        string text = Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text == "After you <b>Discover</b> a card, this plays the other options. Lose 1 Durability.",
            "its text: " + text);
    }

    // 八次发现完成任务：前七次只推进不发奖，第八次禁忌序列进墓地、源生之石进手。
    private static void QuestRewardReachesTheHand()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Quest);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Quest));
        Check(player.SecretZone.ModernQuests.Any(q => q.Card.Id == Quest),
            "the quest installs into the quest slot");

        for (int i = 1; i <= 8; i++)
        {
            LeagueCardsProof.SetHand(game, player);
            OpenDiscover(game, player, player.Hero, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt);
            MechanicProof.Answer(game, player);
            if (i < 8)
                Check(!player.HandZone.Any(c => c.Card.Id == Id) && player.SecretZone.ModernQuests.Any(),
                    $"discover {i} advances the quest without paying out");
        }

        Check(!player.SecretZone.ModernQuests.Any() && player.GraveyardZone.Any(c => c.Card.Id == Quest),
            "the eighth discover finishes the quest");
        Check(MechanicProof.InHand(player, Id) != null, "the reward stone reaches the hand");
    }

    // 每次发现：选中的一张进手，其余两张由源生之石用效果打出（上场），恰好失去 1 点耐久。
    private static void EachDiscoverPlaysTheOtherOptionsAndSpendsOneDurability()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Weapon weapon = Equip(game, player);

        OpenDiscover(game, player, player.Hero, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Boar);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Boar }),
            "only the pick lands in the hand: [" + string.Join(", ", MechanicProof.Hand(player)) + "]");
        Check(Sorted(Shown(player)).SequenceEqual(new[] { MechanicProof.Raptor, MechanicProof.Taunt }),
            "the two rejected options were played onto the board: [" + string.Join(", ", Shown(player)) + "]");
        Check(weapon.Durability == 7, $"one charge per discover: durability {weapon.Durability}");

        OpenDiscover(game, player, player.Hero, MechanicProof.Wisp, MechanicProof.Ogre, MechanicProof.Golem);
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Wisp);
        Check(Sorted(Shown(player)).SequenceEqual(Sorted(
                new[] { MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Ogre, MechanicProof.Golem })),
            "the next discover plays its rejected options too: [" + string.Join(", ", Shown(player)) + "]");
        Check(weapon.Durability == 6, $"the charge repeats per discover: durability {weapon.Durability}");
    }

    // 最后一格耐久：这次发现的其余选项照打，打完武器进墓地、英雄空手。
    private static void TheLastChargeDestroysTheStone()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        Weapon weapon = Equip(game, player);
        weapon.Damage = 7;   // 只剩最后一格耐久
        Check(weapon.Durability == 1 && !weapon.ToBeDestroyed, "the stone is one charge from breaking: " + weapon.Durability);

        OpenDiscover(game, player, player.Hero, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Boar);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Boar }),
            "the pick is delivered as usual: [" + string.Join(", ", MechanicProof.Hand(player)) + "]");
        Check(Sorted(Shown(player)).SequenceEqual(new[] { MechanicProof.Raptor, MechanicProof.Taunt }),
            "the last discover still plays both rejected options: [" + string.Join(", ", Shown(player)) + "]");
        Check(player.Hero.Weapon == null && player.GraveyardZone.Any(c => c.Card.Id == Id),
            "the spent stone is destroyed: hero weapon " + (player.Hero.Weapon?.Card.Id ?? "none"));
    }

    // 没有源生之石：发现只交付选中的一张，其余选项不打出。
    private static void WithoutTheStoneNothingIsPlayed()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player);

        OpenDiscover(game, player, player.Hero, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt);
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Boar);
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { MechanicProof.Boar }) && !player.BoardZone.Any(),
            "without the stone a discover delivers only the pick: board [" + string.Join(", ", Shown(player)) + "]");
    }

    private static Weapon Equip(Game game, Controller player)
    {
        LeagueCardsProof.SetHand(game, player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == Id && weapon.AttackDamage == 0 && weapon.Durability == 8,
            $"the stone equips as a 0/8 weapon: {weapon?.AttackDamage}/{weapon?.Durability}");
        return weapon;
    }

    // 开一个发现：供选的三张摆成固定的（CreateChoiceCards 就是 DiscoverTask 开选择走的引擎路径），选完按发现记。
    private static void OpenDiscover(Game game, Controller player, IEntity source, params string[] offers)
    {
        Check(Generic.CreateChoiceCards.Invoke(player, source, null, ChoiceType.GENERAL, ChoiceAction.HAND,
                offers.Select(Cards.FromId).ToArray(), null),
            "the discover opened with " + string.Join(", ", offers));
        game.Facts.MarkDiscover(player);
    }

    private static string[] Shown(Controller player) => player.BoardZone.Select(m => m.Card.Id).ToArray();
    private static string[] Sorted(string[] ids) => ids.OrderBy(id => id, StringComparer.Ordinal).ToArray();
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
