using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 天才米米尔隆（TTN_920，引擎文件 Sets/League/TTN_920.cs）的逐卡证明：卡表数值、卡面文本、
// 小工具与支持附魔不在注册表（运行时构造）、打机械给小工具（本体机械也触发、随从不给）、
// 六个小工具逐个的行为面（冷却液减费且只管下一张、隐形力场 +3 攻并潜行到下回合、交换互换属性、
// 喇叭给嘲讽圣盾、倒带器收回手牌、利刃随机敌人 3 点）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MimirontheMastermindProof
{
    private const string Id = "TTN_920";
    private const string Fireball = "CS2_029";    // 4 费法术
    private static readonly string[] Gadgets = {
        "TTN_920t5", "TTN_920t6", "TTN_920t7", "TTN_920t8", "TTN_920t9", "TTN_920t10"
    };

    [GroupProof("card-TTN_920")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        PlayingAMechGivesAGadget();
        CoolantDiscountsOnlyTheNextCard();
        CloakfieldStealthsUntilMyNextTurn();
        SwitchSwapsStats();
        HornAndRewinder();
        BladesDealsDamageToAnEnemy();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.LEGENDARY,
            $"Mimiron, the Mastermind is a 3 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} {card.Class} legendary: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("After you play a Mech, get a random one of Mimiron's Gadgets."), $"its text: {text}");
        Check(Gadgets.All(g => Cards.FromId(g) != null),
            "the six gadgets have league rows (facts definitions; their behaviours live in this card's runtime construction)");
        Check(new[] { "TTN_920e1", "TTN_920e2", "TTN_920t6e1", "TTN_920t7e" }.All(e => Cards.FromId(e) != null),
            "the gadget support enchantments have league rows too");
    }

    // 打机械（包括本体米米尔隆）给一张小工具（六选一）；打随从不给。
    private static void PlayingAMechGivesAGadget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(Gadgets.Count(g => MechanicProof.Hand(player).Contains(g)) == 1,
            $"playing Mimiron (a Mech) yields one random gadget: {string.Join(", ", MechanicProof.Hand(player))}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Wisp));
        Check(Gadgets.Count(g => MechanicProof.Hand(player).Contains(g)) == 1,
            "playing a non-Mech yields nothing");
    }

    // 冷却液：下一张牌减 2 费，打出后其余牌恢复原价。
    private static void CoolantDiscountsOnlyTheNextCard()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        string coolant = RollGadget(game, player, "TTN_920t5");
        Check(coolant != null, "the coolant gadget came up in a bounded number of rolls");
        var raptor = Entity.FromCard(player, Cards.FromId(MechanicProof.Raptor));   // 2 费
        var fireball = Entity.FromCard(player, Cards.FromId(Fireball));             // 4 费
        Generic.AddHandPhase(player, raptor);
        Generic.AddHandPhase(player, fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == coolant));
        Check(raptor.Cost == 0 && fireball.Cost == 2,
            $"the coolant discounts the whole hand while it waits: Raptor {raptor.Cost}, Fireball {fireball.Cost}");
        MechanicProof.Play(player, raptor);
        Check(fireball.Cost == 4,
            $"after the first play the discount is gone: Fireball back to {fireball.Cost}");
    }

    // 隐形力场：友方随从 +3 攻击、潜行；下个回合开始时潜行失效（+3 攻击仍在）。
    private static void CloakfieldStealthsUntilMyNextTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        string cloak = RollGadget(game, player, "TTN_920t6");
        Check(cloak != null, "the cloakfield gadget came up in a bounded number of rolls");
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == cloak), wisp);
        Check(wisp.AttackDamage == 4, $"the friendly minion gains +3 Attack: {wisp.AttackDamage}");
        Check(wisp.HasStealth, "it gains Stealth");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(!wisp.HasStealth, "the Stealth is gone at the start of my next turn");
        Check(wisp.AttackDamage == 4, "the +3 Attack stays");
    }

    // 交换：指定我的小精灵，另一个随从（对手的迅猛龙）随机配上：属性互换。
    private static void SwitchSwapsStats()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        string swap = RollGadget(game, player, "TTN_920t7");
        Check(swap != null, "the switch gadget came up in a bounded number of rolls");
        foreach (var body in player.BoardZone.Where(m => m.Card.Id == Id).ToArray())
        {
            body.Destroy();                     // 滚出来的本体留在场上会被随机配成交换对象，先清掉
            game.DeathProcessingAndAuraUpdate();
        }
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);          // 1/1
        var raptor = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);         // 3/2
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == swap), wisp);
        game.DeathProcessingAndAuraUpdate();
        Check(wisp.AttackDamage == 3 && wisp.Health == 2,
            $"my wisp now has the raptor's stats: {wisp.AttackDamage}/{wisp.Health}");
        Check(raptor.AttackDamage == 1 && raptor.Health == 1,
            $"the raptor now has the wisp's stats: {raptor.AttackDamage}/{raptor.Health}");
    }

    // 喇叭：一个随从获得嘲讽与圣盾。倒带器：一个随从移回拥有者的手牌。
    private static void HornAndRewinder()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        string horn = RollGadget(game, player, "TTN_920t8");
        Check(horn != null, "the horn gadget came up in a bounded number of rolls");
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == horn), wisp);
        Check(wisp.HasTaunt && wisp.HasDivineShield,
            "the horn gives Taunt and Divine Shield");

        string rewind = RollGadget(game, player, "TTN_920t9");
        Check(rewind != null, "the rewinder gadget came up in a bounded number of rolls");
        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == rewind), raptor);
        game.DeathProcessingAndAuraUpdate();
        Check(raptor.Zone.Type == Zone.HAND && raptor.Controller == player,
            "the rewinder returns the minion to its owner's hand");
        Check(player.BoardZone.All(m => m.Card.Id != MechanicProof.Raptor), "it left the board");
    }

    // 利刃：无目标 3 点伤害落在随机敌人身上（场上只有对手英雄时就是英雄）。
    private static void BladesDealsDamageToAnEnemy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        string blades = RollGadget(game, player, "TTN_920t10");
        Check(blades != null, "the blades gadget came up in a bounded number of rolls");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(p => p.Card.Id == blades));
        Check(foe.Hero.Damage == 3, $"with no enemy minion on the board the hero takes the 3: {foe.Hero.Damage}");
    }

    // 滚小工具：反复打本体米米尔隆（本体是机械，每次都给一张），直到等到要的那张；
    // 每轮把上场的本体清掉、手牌重置。返回那张小工具的 id。
    private static string RollGadget(Game game, Controller player, string wanted)
    {
        for (int i = 0; i < 80; i++)
        {
            if (player.HandZone.Any(p => p.Card.Id == wanted)) return wanted;
            foreach (var body in player.BoardZone.Where(m => m.Card.Id == Id).ToArray())
            {
                body.Destroy();
                game.DeathProcessingAndAuraUpdate();
            }
            MechanicProof.SetHand(player, Id);
            MechanicProof.Mana(player, 10);
            MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        }
        return null;
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("mimiron", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Mimiron, the Mastermind was played in the smoke games");
        Console.WriteLine($"  Mimiron, the Mastermind was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
