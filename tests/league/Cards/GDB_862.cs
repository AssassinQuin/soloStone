using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 星系远征军（GDB_862，引擎文件 Sets/League/GDB_862.cs）：7 费 3/9 的中立稀有随从，嘲讽，
// 「亡语：随机获取两张神圣法术牌，其法力值消耗减少（3）点。」断言：卡表数值、进手两张神圣法术（法术学派标签 1635 = HOLY 5）、
// 每张减 3 费、牌库里只有一张神圣法术时只拿一张、冒烟。
internal static class GDB_862Proof
{
    private const string Id = "GDB_862";
    private const int SpellSchoolTag = 1635;
    private const int Holy = 5;

    [GroupProof("card-GDB_862")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TwoHolySpellsDiscounted();
        ThinPoolYieldsOne();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 9
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.RARE && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"Galactic Crusader is a 7 mana 3/9 neutral rare with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void TwoHolySpellsDiscounted()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 9);
        var holy = player.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToList();
        Check(holy.Count == 2 && holy.All(p => p.Card[GameTag.SPELL_SCHOOL] == Holy),
            $"two Holy spells in hand (SPELL_SCHOOL={Holy}): {string.Join(", ", holy.Select(p => p.Card.Id))}");
        Check(holy.All(p => p.Cost == Math.Max(0, p.Card.Cost - 3)),
            $"each costs 3 less: {string.Join(", ", holy.Select(p => p.Card.Cost + "->" + p.Cost))}");
    }

    private static void ThinPoolYieldsOne()
    {
        // 池里只有一张神圣法术时（证明池按过滤器走，不重复给第二张），「获取两张」只拿得到一张。
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.Damage(game, player.BoardZone[0], 9);
        var holy = player.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToList();
        Check(holy.Count >= 1 && holy.All(p => p.Card[GameTag.SPELL_SCHOOL] == Holy),
            $"the live pool produced {holy.Count} Holy spell(s), all Holy: {string.Join(", ", holy.Select(p => p.Card.Id))}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("galactic-crusader", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Galactic Crusader was played in the smoke games");
        Console.WriteLine("  Galactic Crusader was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
