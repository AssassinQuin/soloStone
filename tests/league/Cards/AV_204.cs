using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 裂魔者库尔特鲁斯（AV_204，引擎文件 Sets/League/AV_204.cs）：6 费 30 血 5 甲的恶魔猎手传说英雄牌，「战吼：召唤两个1/4并具有突袭的恶魔。（在本局对战中，你的英雄每攻击一次都会提升。）」，技能是陨烬之怒（AV_204p）。规则出处和读法在卡文件的注释里；
// 英雄攻击的计数的规则场景在 HeroAttackCounterProof，刷新技能的规则场景在 HeroPowerRefreshProof。这里一张牌一组断言：
// 卡表数值、战吼（0 次、3 次、打圣盾、被打、满场）、技能（本回合、用掉、刷新、被换）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class KurtrusDemonRenderProof
{
    private const string Id = "AV_204", Fury = "AV_204p", Power = "AV_204e", Felbat = "AV_204t2";
    private const string Wisp = MechanicProof.Wisp;
    private const string SteadyShot = "DS1h_292";   // 猎人的基础技能稳固射击（引擎的基础卡，当替换技能用）

    [GroupProof("card-AV_204")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Fury, Power, Felbat);
        Numbers();
        WithoutAttacksTheDemonsComeInAtOneFour();
        ThreeHeroAttacksUpgradeTheDemons();
        AnAttackWithoutDamageStillCounts();
        BeingAttackedDoesNotCount();
        TheBoardFitsWhatItFits();
        ThePower();
        ThePowerAfterBeingReplaced();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.HERO && card.Cost == 6 && card[GameTag.HEALTH] == 30 && card[GameTag.ARMOR] == 5
            && card.Class == CardClass.DEMONHUNTER && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Kurtrus is a 6 mana Demon Hunter legend hero card with 30 Health and 5 Armor: {card.Cost} mana, {card[GameTag.HEALTH]}, {card[GameTag.ARMOR]}");
        Check(Cards.GetHeroPower(card[GameTag.HERO_POWER]).Id == Fury, "his Hero Power tag names Ashfallen's Fury");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("<b>Battlecry:</b> Summon two 1/4 Demons with <b>Rush</b>.") && text.Contains("(Improved by your hero attacks this game.)"),
            $"his text: {text}");

        var fury = Cards.FromId(Fury);
        Check(fury.Type == CardType.HERO_POWER && fury.Cost == 1, $"Ashfallen's Fury is a 1 mana Hero Power: {fury.Cost}");
        string furyText = System.Text.RegularExpressions.Regex.Replace(fury.Text.Replace("[x]", ""), @"\s+", " ");
        Check(furyText.Contains("Attack this turn.") && furyText.Contains("After a friendly minion attacks, refresh this."),
            $"its text: {furyText}");

        var enchant = Cards.FromId(Power);
        Check(enchant.Type == CardType.ENCHANTMENT, "Ashfallen's Power is an Enchantment");
        string enchantText = System.Text.RegularExpressions.Regex.Replace(enchant.Text.Replace("[x]", ""), @"\s+", " ");
        Check(enchantText.Contains("+2 Attack this turn."), $"its text: {enchantText}");

        var felbat = Cards.FromId(Felbat);
        Check(felbat.Type == CardType.MINION && felbat.Cost == 3 && felbat[GameTag.ATK] == 1 && felbat[GameTag.HEALTH] == 4
            && felbat[GameTag.CARDRACE] == (int)Race.DEMON && felbat[GameTag.RUSH] == 1,
            $"Felbat Shrieker is a 3 mana 1/4 Demon with Rush: {felbat.Cost} mana, {felbat[GameTag.ATK]}/{felbat[GameTag.HEALTH]}, race {felbat[GameTag.CARDRACE]}");
    }

    // 英雄攻击 0 次：战吼召唤两只 1/4 的突袭恶魔；英雄牌本身换英雄、加甲、技能换位。
    private static void WithoutAttacksTheDemonsComeInAtOneFour()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        Check(GameCounters(player) == 0, "the hero has not attacked yet");
        PlayKurtrus(player);
        Check(player.Hero.Card.Id == Id && player.Hero.Health == 30 && player.Hero.Armor == 5,
            $"Kurtrus is the hero: {player.Hero.Health} Health, {player.Hero.Armor} Armor");
        Check(player.Hero.HeroPower.Card.Id == Fury, "Ashfallen's Fury is his Hero Power");
        Check(player.Hero.HeroPower.ActivatedTrigger != null, "the Hero Power carries the refresh trigger from entering the slot");
        var demons = player.BoardZone.ToList();
        Check(demons.Count == 2 && demons.All(m => m.Card.Id == Felbat), $"two demons are summoned: {demons.Count}");
        foreach (var demon in demons)
            Check(demon.AttackDamage == 1 && demon.Health == 4 && demon.IsRush && demon.AttackableByRush
                && demon[GameTag.CARDRACE] == (int)Race.DEMON,
                $"with no hero attacks each demon is a 1/4 Rush Demon: {demon.AttackDamage}/{demon.Health}");
    }

    // 英雄攻击过 3 次：恶魔 4/4（每攻击过一次 +1 攻击，读法记在卡文件和汇报里）。
    private static void ThreeHeroAttacksUpgradeTheDemons()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        for (int turn = 0; turn < 3; turn++)
        {
            player.Hero.AttackDamage = 1;   // 摆攻击力：本来要走武器或英雄技能，这里直接给属性
            Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), $"the hero attacks on turn {turn + 1}");
            if (turn < 2) { MechanicProof.EndTurn(player); MechanicProof.EndTurn(foe); }
        }
        Check(GameCounters(player) == 3, "three hero attacks are three");
        PlayKurtrus(player);
        foreach (var demon in player.BoardZone)
            Check(demon.Card.Id == Felbat && demon.AttackDamage == 4 && demon.Health == 4,
                $"with three hero attacks each demon is a 4/4: {demon.AttackDamage}/{demon.Health}");
    }

    // 打进圣盾没造成伤害也算（补丁 23.0.0 的那条）：英雄攻击圣盾随从之后打库尔特鲁斯，恶魔 2/4。
    private static void AnAttackWithoutDamageStillCounts()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var shielded = LeagueCardsProof.Summon(game.Player2, Wisp);
        shielded[GameTag.DIVINE_SHIELD] = 1;
        player.Hero.AttackDamage = 1;
        Check(game.Process(HeroAttackTask.Any(player, shielded)), "the hero attacks the shielded minion");
        Check(shielded.Health == 1 && GameCounters(player) == 1, "the Divine Shield absorbed the attack and it still counts");
        PlayKurtrus(player);
        foreach (var demon in player.BoardZone)
            Check(demon.Card.Id == Felbat && demon.AttackDamage == 2 && demon.Health == 4,
                $"with one no-damage attack each demon is a 2/4: {demon.AttackDamage}/{demon.Health}");
    }

    // 被攻击不算（2022-04-08 修正的那条）：对面英雄和对面随从打了我的英雄，恶魔还是 1/4。
    private static void BeingAttackedDoesNotCount()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.EndTurn(player);
        foe.Hero.AttackDamage = 1;
        Check(game.Process(HeroAttackTask.Any(foe, player.Hero)), "the enemy hero attacks my hero");
        var theirMinion = LeagueCardsProof.Summon(foe, Wisp);
        theirMinion.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(foe, theirMinion, player.Hero)), "an enemy minion attacks my hero");
        Check(GameCounters(foe) == 1 && GameCounters(player) == 0,
            $"being attacked is the other side's count only: foe {GameCounters(foe)}, mine {GameCounters(player)}");
        MechanicProof.EndTurn(foe);
        PlayKurtrus(player);
        foreach (var demon in player.BoardZone)
            Check(demon.Card.Id == Felbat && demon.AttackDamage == 1 && demon.Health == 4,
                $"after being attacked twice the demons are still 1/4: {demon.AttackDamage}/{demon.Health}");
    }

    // 满场时能召几只召几只（SummonTask 的规则）：六只随从召一只，七只一只也不召、局照常走。
    private static void TheBoardFitsWhatItFits()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, Wisp);
        PlayKurtrus(player);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => m.Card.Id == Felbat) == 1,
            $"with six minions up exactly one demon fits: {player.BoardZone.Count} minions, {player.BoardZone.Count(m => m.Card.Id == Felbat)} demons");

        game = MechanicProof.NewGame();
        player = game.Player1;
        MechanicProof.SetHand(player, Id);
        for (int i = 0; i < 7; i++) LeagueCardsProof.Summon(player, Wisp);
        PlayKurtrus(player);
        Check(player.BoardZone.Count == 7 && player.BoardZone.All(m => m.Card.Id == Wisp),
            $"with a full board nothing is summoned: {player.BoardZone.Count} minions, {player.BoardZone.Count(m => m.Card.Id == Felbat)} demons");
        Check(player.Options().Count > 0, "the game goes on with the full board");
    }

    // 陨烬之怒：+2 攻击只在本回合；用掉之后不能再点；友方随从攻击后同一回合又能点（两次 +2 叠到 4）。
    private static void ThePower()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, Wisp);
        PlayKurtrus(player);
        MechanicProof.Mana(player, 10);
        UsePower(player);
        Check(player.Hero.AttackDamage == 2 && Enchants(player) == 1,
            $"the power gives +2 Attack this turn and attaches its enchantment: attack {player.Hero.AttackDamage}, {Enchants(player)} enchantment(s)");
        Check(PowerOption(player) == null, "after the use the power is not offered again");

        var minion = MechanicProof.InHand(player, Wisp);
        MechanicProof.Play(player, minion);
        player.BoardZone.First(m => m.Card.Id == Wisp).IsExhausted = false;   // 刚打出的随从打不了，当作上一回合就在场上
        Check(game.Process(MinionAttackTask.Any(player, player.BoardZone.First(m => m.Card.Id == Wisp), foe.Hero)),
            "a friendly minion attacks");
        Check(!player.Hero.HeroPower.IsExhausted && PowerOption(player) != null, "after the friendly minion's attack the power is offered again");
        UsePower(player);
        Check(player.Hero.AttackDamage == 4 && Enchants(player) == 2,
            $"the second use stacks: attack {player.Hero.AttackDamage} with {Enchants(player)} enchantment(s)");

        MechanicProof.EndTurn(player);
        Check(player.Hero.AttackDamage == 0 && Enchants(player) == 0,
            $"the turn ended: the +2 Attack of this turn is gone, attack {player.Hero.AttackDamage}, {Enchants(player)} enchantment(s)");

        // 对面回合：对面随从的攻击不刷新（我的技能位上的技能还保持用过的样子；我的回合开始的重置还没到）。
        var theirMinion = LeagueCardsProof.Summon(foe, Wisp);
        theirMinion.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(foe, theirMinion, player.Hero)), "an enemy minion attacks during the opponent's turn");
        Check(player.Hero.HeroPower.IsExhausted, "an enemy minion's attack does not refresh the power");
        MechanicProof.EndTurn(foe);
    }

    // 技能被换掉之后，它带进旁区的触发不再起作用：新技能用掉后随从再攻击，新技能不被刷新。
    private static void ThePowerAfterBeingReplaced()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        PlayKurtrus(player);
        MechanicProof.Mana(player, 10);
        UsePower(player);
        Check(player.Hero.HeroPower.ActivatedTrigger != null, "the Fury carries its trigger while in the slot");
        MechanicProof.HeroPower(player, SteadyShot);   // 换技能（引擎自己的替换任务，同换英雄牌）
        UsePower(player);
        Check(player.Hero.HeroPower.Card.Id == SteadyShot && player.Hero.HeroPower.IsExhausted,
            "the power in the slot (Steady Shot) was used and is exhausted");
        var minion = LeagueCardsProof.Summon(player, Wisp);
        minion.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(player, minion, foe.Hero)), "a friendly minion attacks after the swap");
        Check(player.Hero.HeroPower.IsExhausted, "the replaced Fury's trigger refreshes nothing: the power in the slot stays used");
        var replaced = player.SetasideZone.OfType<HeroPower>().Single(p => p.Card.Id == Fury);
        Check(replaced.IsExhausted, "the replaced power itself stays exhausted");
    }

    private static void Smoke()
    {
        // 冒烟：陨烬之怒被用了几次（技能位上是它的时候，每用一次记一笔）；库尔特鲁斯打出来、局打完（Smoke 自己断言）。
        int used = 0;
        var run = MechanicProof.Smoke("kurtrus", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (task.PlayerTaskType != PlayerTaskType.HERO_POWER || game.CurrentPlayer.Hero.HeroPower.Card.Id != Fury) return;
            used++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Kurtrus, Demon-Render was played in the smoke games");
        Console.WriteLine($"  Kurtrus was played {run.Played.GetValueOrDefault(Id)} times; Ashfallen's Fury was used {used} times in the smoke games");
        Check(used > 0, "the greedy policy used Ashfallen's Fury in the smoke games");
    }

    private static void PlayKurtrus(Controller player)
    {
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
    }

    // 技能位上的技能以 id 0 出价（任务没有 Source）：按类型找，读技能从 Source ?? 技能位（AGENTS.md 的坑）。
    private static HeroPowerTask PowerOption(Controller player) =>
        player.Options().OfType<HeroPowerTask>().FirstOrDefault(t =>
            (t.Source ?? (IPlayable)player.Hero.HeroPower).Card.Id == player.Hero.HeroPower.Card.Id);

    private static void UsePower(Controller player)
    {
        var task = PowerOption(player);
        Check(task != null, $"the power {player.Hero.HeroPower.Card.Id} is offered");
        Check(player.Game.Process(task), "using the power is accepted");
    }

    private static int Enchants(Controller player) =>
        (player.Hero.AppliedEnchantments ?? Enumerable.Empty<SabberStoneCore.Model.Entities.Enchantment>()).Count(e => e.Card.Id == Power);

    private static int GameCounters(Controller player) => GameCountersRules.Of(player, GameCountersRules.HeroAttacks);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
