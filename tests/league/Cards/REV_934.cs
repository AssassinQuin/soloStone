using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 屠戮者奥格拉（REV_934，引擎文件 Sets/League/REV_934.cs）：6 费 3/7 的战士传说随从，
// 「战吼：每有一个受伤的随从，便获得+1/+1，然后攻击所有敌人。」
// 一组断言：卡表数值、两边场上的受伤随从都数（+2/+2 后才开打，5 攻正好打死 5 血的嘲讽）、
// 没有受伤随从也照打全部敌人、打到一半死了收住（英雄不再挨打）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DecimatorOlgraProof
{
    private const string Id = "REV_934", Enchant = "REV_934e";
    private const string Taunt = MechanicProof.Taunt;   // 4 费 3/5 嘲讽
    private const string Ogre = MechanicProof.Ogre;     // 6 费 6/7

    [GroupProof("card-REV_934")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Enchant);
        Numbers();
        CountsDamagedOnBothBoardsThenAttacks();
        NoDamagedMinionStillAttacksAll();
        DeathStopsTheSequence();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 6 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Decimator Olgra is a 6 mana 3/7 Warrior legend with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry:") && text.Contains("Gain +1/+1 for each damaged minion, then attack all enemies."),
            $"her text: {text}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT, "Bloodthirsty is the +1/+1 enchantment of the battlecry");
    }

    // 两边各一个受伤随从（各挨过 1 点）：+2/+2 变 5/9；先打受伤的迅猛龙（2/1，死），反击 3 点，
    // 再打英雄 5 点。5 攻是加了buff之后的：5 血的嘲讽会被打死（没加就是 2 血剩着）。
    private static void CountsDamagedOnBothBoardsThenAttacks()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.Damage(game, mine, 1);
        var theirs = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        MechanicProof.Damage(game, theirs, 1);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(body.AttackDamage == 5 && body.Damage == 3,
            $"two damaged minions gave +2/+2 (5/9), the damaged raptor's riposte cost 3: {body.AttackDamage}/{body.Health}");
        Check(theirs.Zone.Type == Zone.GRAVEYARD && foe.BoardZone.IsEmpty,
            "the damaged enemy raptor died to the buffed hit");
        Check(foe.Hero.Damage == 5, $"then she hit the enemy hero with the buffed attack: {foe.Hero.Damage} damage");
        Check(mine.Zone == player.BoardZone && mine.Damage == 1, "the friendly damaged raptor is untouched");
    }

    // 没有受伤随从：不加属性（3/7），照打全部敌人：小精灵死（反击 1 点），英雄挨 3 点。
    private static void NoDamagedMinionStillAttacksAll()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(body.AttackDamage == 3 && body.Damage == 1,
            $"no damaged minion, no buff, the wisp's riposte still lands: {body.AttackDamage}/{body.Health}");
        Check(prey.Zone.Type == Zone.GRAVEYARD, "the wisp died to the hit");
        Check(foe.Hero.Damage == 3, $"the enemy hero took the unbuffed hit: {foe.Hero.Damage} damage");
    }

    // 打到一半死了收住：嘲讽（3/5）挨 3 点没死、她挨 3 点；奥格（6/7）挨 3 点、她挨 6 点死了，
    // 英雄不再挨打，奥格身上留着她那 3 点。
    private static void DeathStopsTheSequence()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, Taunt);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.FirstOrDefault(m => m.Card.Id == Id);
        Check(body == null && player.GraveyardZone.Any(m => m.Card.Id == Id),
            "she died attacking the second enemy");
        Check(taunt.Damage == 3 && taunt.Zone == foe.BoardZone, "the taunt took her first hit and survived");
        Check(ogre.Damage == 3 && ogre.Zone == foe.BoardZone, "the ogre took her second hit and killed her");
        Check(foe.Hero.Damage == 0, "a dead Olgra does not finish the sequence: the hero is untouched");
    }

    // 冒烟：她在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("olgra", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Decimator Olgra was played in the smoke games");
        Console.WriteLine($"  Decimator Olgra was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
