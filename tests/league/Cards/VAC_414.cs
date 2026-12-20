using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 炽热火炭（VAC_414，引擎文件 Sets/League/VAC_414.cs）：3 费火焰法术（牧师），「对所有敌人造成$2点伤害。
// 如果你的英雄在本回合受到过伤害，再造成$1点。」一组断言：卡表数值与卡面文本、没受伤打 2（随从+敌方英雄都吃）、
// 本回合英雄受过伤打 3（甲吸掉的那份也算）、计数跨回合清零、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class HotCoalsProof
{
    private const string Id = "VAC_414";

    [GroupProof("card-VAC_414")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NoHeroDamageDealsTwo();
        HeroDamagedThisTurnDealsThree();
        ArmorAbsorbedDamageStillCounts();
        TheCounterResetsNextTurn();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.PRIEST
            && card.Rarity == Rarity.COMMON && card[GameTag.SPELL_SCHOOL] == 2,
            $"Hot Coals is a 3 mana Priest Fire spell: {card.Cost} mana, class {card.Class}, school {card[GameTag.SPELL_SCHOOL]}");
        Check(Text(card).Contains("Deal 2 damage to all enemies.")
            && Text(card).Contains("If your hero took damage this turn, deal 1 more."),
            $"its text: {Text(card)}");
    }

    // 没受过伤：场上小精灵死、嘲讽 3/5 剩 2 血（3-2=3 剩），敌方英雄 2 点。
    private static void NoHeroDamageDealsTwo()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);   // 3/2：正好死于 2 点
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(taunt.Damage == 2 && taunt.Zone.Type == Zone.PLAY,
            $"the 3/5 Taunt took exactly 2: {taunt.Damage} damage");
        Check(game.Player2.BoardZone.Count == 1, "the 3/2 Raptor died to the 2 damage");
        Check(foe.Hero.Damage == 2, $"the enemy hero took 2 as well: {foe.Hero.Damage}");
        Check(player.Hero.Damage == 0, "my hero took nothing: enemies only");
    }

    // 本回合我的英雄受过 1 点伤：所有敌人吃 3（猛禽又死、嘲讽剩 2 血、敌方英雄 3 点）。
    private static void HeroDamagedThisTurnDealsThree()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        MechanicProof.SetHand(player, Id, Id);
        MechanicProof.Damage(game, player.Hero, 1);
        Check(player.Hero.DamageTakenThisTurn == 1, "the setup wounded my hero this turn");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Id));
        game.DeathProcessingAndAuraUpdate();
        Check(taunt.Damage == 3 && taunt.Zone.Type == Zone.PLAY,
            $"with the hero wounded the Taunt took 3: {taunt.Damage} damage");
        Check(game.Player2.BoardZone.Count == 1 && foe.Hero.Damage == 3,
            $"the Raptor died and the enemy hero took 3: {foe.Hero.Damage}");
    }

    // 被护甲吸掉的那份也算「受到过伤害」（TakeDamage 记的是伤害总量）：3 点甲全被吸走，仍然打 3。
    private static void ArmorAbsorbedDamageStillCounts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Armor(player, 10);
        MechanicProof.Damage(game, player.Hero, 3);
        Check(player.Hero.Damage == 0 && player.Hero.Armor == 7,
            $"the 3 damage went into armor: {player.Hero.Damage} Health damage, {player.Hero.Armor} armor left");
        Check(player.Hero.DamageTakenThisTurn == 3, "the armor-absorbed hit still counts as damage taken");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        Check(taunt.Damage == 3, $"Hot Coals dealt the extra point: {taunt.Damage} damage on the Taunt");
    }

    // 跨回合清零：这回合受过的伤，下个回合就不算（双方的计数在回合结束时都清，GDB_125 同一条引擎规则）。
    private static void TheCounterResetsNextTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var taunt = LeagueCardsProof.Summon(foe, MechanicProof.Taunt);
        MechanicProof.SetHand(player, Id, Id);
        MechanicProof.Damage(game, player.Hero, 1);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.Hero.DamageTakenThisTurn == 0, "the counter cleared over the turn end");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Id));
        game.DeathProcessingAndAuraUpdate();
        Check(taunt.Damage == 2, $"on the new turn it is 2 again: {taunt.Damage} damage on the Taunt");
    }

    // 冒烟：一局正常对局里打出炽热火炭，随后对局照常走完几手。
    private static void Smoke()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id, MechanicProof.Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(foe.BoardZone.IsEmpty && foe.Hero.Damage == 2, "the smoke line: the wisp died, the hero took 2");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Ogre));
        Check(player.BoardZone.Any(m => m.Card.Id == MechanicProof.Ogre), "the game goes on after the spell");
    }

    private static string Text(Card card) => System.Text.RegularExpressions.Regex.Replace(
        card.Text.Replace("[x]", "").Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
