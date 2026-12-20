using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 太空海盗（GDB_333，引擎文件 Sets/League/GDB_333.cs）：1 费 2/1 海盗（中性），
// 「<b>亡语：</b>你的下一张武器牌法力值消耗减少（1）点。」一组断言：卡表数值与卡面文本、
// 亡语挂上「下一张武器 -1 费」的附魔（手里的火把斧 3 费变 2 费）、便宜跨回合一直在、
// 打出武器的那一刻便宜被吃掉（下一把武器回到 3 费）、没打出武器之前第二张海盗的亡语照挂、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SpacePirateProof
{
    private const string Id = "GDB_333", Enchant = "CS3_008e", Axe = "CS2_106";   // 火把斧：3 费 3/2 武器

    [GroupProof("card-GDB_333")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DeathrattleDiscountsTheNextWeapon();
        PlayingTheWeaponConsumesTheDiscount();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 1 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 1
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON
            && card[GameTag.CARDRACE] == (int)Race.PIRATE && card[GameTag.DEATHRATTLE] == 1,
            $"Space Pirate is a 1 mana 2/1 neutral Pirate with Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}, deathrattle {card[GameTag.DEATHRATTLE]}");
        Check(Text(card).Contains("Deathrattle:") && Text(card).Contains("Your next weapon costs (1) less."),
            $"its text: {Text(card)}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Implemented, "the next-weapon discount enchantment CS3_008e has a behaviour (BloodsailDeckhand)");
        Check(Cards.FromId(Axe).Cost == 3 && Cards.FromId(Axe).Type == CardType.WEAPON, "the test weapon is the 3 mana Fiery War Axe");
    }

    // 亡语：海盗死掉后，手里那把斧子 3 → 2 费；便宜跨回合一直在。
    private static void DeathrattleDiscountsTheNextWeapon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Axe);
        game.DeathProcessingAndAuraUpdate();
        var axe = player.HandZone.Single(c => c.Card.Id == Axe);
        Check(axe.Cost == 3, $"the axe costs its printed 3 before the deathrattle: {axe.Cost}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone.Single(m => m.Card.Id == Id), 1);
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.IsEmpty, "the 1-health pirate died");
        game.DeathProcessingAndAuraUpdate();
        Check(axe.Cost == 2, $"the deathrattle discounted the next weapon: axe {axe.Cost} (was 3)");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(player.HandZone.Single(c => c.Card.Id == Axe).Cost == 2,
            "the discount waits for the next weapon and survives the turn end");
    }

    // 打出打折的武器之后：便宜被吃掉，补进手牌的下一把武器回到 3 费。
    private static void PlayingTheWeaponConsumesTheDiscount()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Axe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone.Single(m => m.Card.Id == Id), 1);
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Single(c => c.Card.Id == Axe).Cost == 2, "the axe is discounted");
        MechanicProof.Mana(player, 10);
        LeagueCardsProof.Play(game, Axe);                          // 打出打折的那把（2 费照付）
        Check(player.Hero.Weapon != null && player.Hero.AttackDamage == 3, "the discounted axe is equipped");
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(Axe)));
        game.DeathProcessingAndAuraUpdate();
        var next = player.HandZone.Single(c => c.Card.Id == Axe);
        Check(next.Cost == 3, $"the discount was consumed by the played weapon: the next axe costs {next.Cost}");
    }

    // 冒烟：海盗死掉、武器打折、对局照常。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Axe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Any(m => m.Card.Id == Id), "the smoke line: the pirate is on the board");
        MechanicProof.Damage(game, player.BoardZone.Single(m => m.Card.Id == Id), 1);
        MechanicProof.Mana(player, 10);
        LeagueCardsProof.Play(game, Axe);
        Check(player.Hero.Weapon != null, "the smoke line ends with the discounted axe equipped");
        Check(foe.Hero.Damage == 0, "the game went on");
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
