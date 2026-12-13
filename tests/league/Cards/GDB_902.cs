using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 潜入（GDB_902，引擎文件 Sets/League/GDB_902.cs）：3 费恶魔猎手普通法术，「选择一个随从。对所有其他随从造成$3点伤害。」
// 一张牌一组断言：卡表数值、要有随从当目标、选中的那个不掉血其余各掉 3、吃法强、不伤英雄、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class InfiltrateProof
{
    private const string Id = "GDB_902";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor, Taunt = MechanicProof.Taunt, Ogre = MechanicProof.Ogre;
    private const string Kobold = "CS2_142";       // 狗头人地卜师，2 费 2/2，法术强度 +1

    [GroupProof("card-GDB_902")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ItNeedsAMinion();
        EveryOtherMinionTakesThree();
        SpellDamageAddsToIt();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 3 && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.COMMON
            && card[GameTag.SPELL_SCHOOL] == 0 && card.Text.Contains("all other minions"),
            $"Infiltrate is a 3 mana Demon Hunter common spell with no school: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
    }

    private static void ItNeedsAMinion()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var infiltrate = MechanicProof.InHand(player, Id);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, infiltrate) == null, "no legal play with no minion on the board");
        var own = LeagueCardsProof.Summon(player, Boar);
        var enemy = LeagueCardsProof.Summon(game.Player2, Raptor);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, infiltrate, own) != null
            && MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, infiltrate, enemy) != null, "a friendly and an enemy minion are both legal targets");
    }

    // 选自己的 6/7：自己的 1/1 和对面的 3/2 死了，对面的 3/5 剩 3/2，选中的 6/7 不动，英雄不掉血。
    private static void EveryOtherMinionTakesThree()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var boar = LeagueCardsProof.Summon(player, Boar);
        var ogre = LeagueCardsProof.Summon(player, Ogre);
        var senjin = LeagueCardsProof.Summon(foe, Taunt);
        var raptor = LeagueCardsProof.Summon(foe, Raptor);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(player.RemainingMana == 7, "3 Mana Crystals paid: " + player.RemainingMana + " left");
        Check(boar.Zone == player.GraveyardZone && raptor.Zone == foe.GraveyardZone, "the 1/1 Boar and the 3/2 Raptor died");
        Check(senjin.Zone == foe.BoardZone && senjin.AttackDamage == 3 && senjin.Health == 2, $"the enemy Sen'jin took 3: {senjin.AttackDamage}/{senjin.Health}");
        Check(ogre.Zone == player.BoardZone && ogre.AttackDamage == 6 && ogre.Health == 7, $"the chosen Ogre is untouched: {ogre.AttackDamage}/{ogre.Health}");
        Check(player.Hero.Health == 30 && foe.Hero.Health == 30, $"no hero was hurt: {player.Hero.Health}/{foe.Hero.Health}");
    }

    // 法术强度 +1 在场：打的是 4。自己的狗头人（2/2）也挨打，死了。
    private static void SpellDamageAddsToIt()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var kobold = LeagueCardsProof.Summon(player, Kobold);
        var ogre = LeagueCardsProof.Summon(player, Ogre);
        var senjin = LeagueCardsProof.Summon(foe, Taunt);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(kobold.Zone == player.GraveyardZone && senjin.Health == 1,
            $"with Spell Damage +1 it deals 4: the 2/2 Kobold is in the graveyard ({kobold.Zone}), Sen'jin {senjin.AttackDamage}/{senjin.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("infiltrate", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Infiltrate was played in the smoke games");
        Console.WriteLine("  Infiltrate was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
